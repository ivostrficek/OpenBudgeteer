using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OpenBudgeteer.Core.Common;
using OpenBudgeteer.Core.Common.Extensions;
using OpenBudgeteer.Core.Data.Contracts.Services;
using OpenBudgeteer.Core.Data.Entities.Models;
using OpenBudgeteer.Core.Data.Services.Exceptions;
using TinyCsvParser;
using TinyCsvParser.Mapping;
using TinyCsvParser.Tokenizer.RFC4180;

namespace OpenBudgeteer.Core.Importing;

public class TransactionImportService : ITransactionImportService
{
    private readonly IServiceManager _serviceManager;
    private readonly ILogger _logger;

    public TransactionImportService(IServiceManager serviceManager)
    {
        _serviceManager = serviceManager;
        _logger = serviceManager.CreateLogger(typeof(TransactionImportService));
    }

    public async Task<ImportPreviewResult> PreviewAsync(
        Stream stream,
        Guid importProfileId,
        CancellationToken cancellationToken = default)
    {
        var importProfile = GetImportProfile(importProfileId);
        if (importProfile is null) return ImportPreviewResult.Failure("Unable to find ImportProfile with the given id.");
        return await PreviewAsync(stream, importProfile, cancellationToken);
    }

    public async Task<ImportPreviewResult> PreviewAsync(
        string fileText,
        Guid importProfileId,
        CancellationToken cancellationToken = default)
    {
        var importProfile = GetImportProfile(importProfileId);
        if (importProfile is null) return ImportPreviewResult.Failure("Unable to find ImportProfile with the given id.");
        return await PreviewAsync(fileText, importProfile, cancellationToken);
    }

    public async Task<ImportPreviewResult> PreviewAsync(
        Stream stream,
        ImportProfile importProfile,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var stringBuilder = new StringBuilder();
            using var lineReader = new StreamReader(stream, Encoding.GetEncoding("utf-8"));
            var line = await lineReader.ReadLineAsync(cancellationToken);
            while (line is not null)
            {
                stringBuilder.AppendLine(line);
                line = await lineReader.ReadLineAsync(cancellationToken);
            }

            return await PreviewAsync(stringBuilder.ToString(), importProfile, cancellationToken);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "An unexpected error occurred.");
            return ImportPreviewResult.Failure("An unexpected error occurred. Please check the logs for more details.");
        }
    }

    public async Task<ImportPreviewResult> PreviewAsync(
        string fileText,
        ImportProfile importProfile,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (importProfile.AccountId == Guid.Empty) return ImportPreviewResult.Failure("No target account selected");
            if (string.IsNullOrWhiteSpace(fileText)) return ImportPreviewResult.Failure("File content not loaded.");
            if (string.IsNullOrEmpty(importProfile.NumberFormat)) return ImportPreviewResult.Failure("Missing Number Format");
            if (string.IsNullOrEmpty(importProfile.DateFormat)) return ImportPreviewResult.Failure("Missing Date Format");
            if (string.IsNullOrEmpty(importProfile.TransactionDateColumnName))
                return ImportPreviewResult.Failure("Missing Mapping for Transaction Date");
            if (string.IsNullOrEmpty(importProfile.AmountColumnName))
                return ImportPreviewResult.Failure("Missing Mapping for Amount");

            var memoColumnNames = ImportProfileMemoColumnSerializer.Deserialize(importProfile.MemoColumnName);
            if (!memoColumnNames.Any()) return ImportPreviewResult.Failure("Missing Mapping for Memo");

            var fileLines = ReadLines(fileText);
            if (fileLines.Count == 0) return ImportPreviewResult.Failure("File content not loaded.");

            var identifiedColumnsResult = LoadHeaders(fileLines, importProfile);
            if (!identifiedColumnsResult.IsSuccessful)
                return ImportPreviewResult.Failure($"Unable to load Headers: {identifiedColumnsResult.Message}");

            var identifiedColumns = identifiedColumnsResult.IdentifiedColumns;
            var mappingValidationResult = ValidateMappedColumns(importProfile, identifiedColumns, memoColumnNames);
            if (!mappingValidationResult.IsSuccessful)
            {
                return ImportPreviewResult.Failure(mappingValidationResult.Message);
            }

            var options = new Options(importProfile.TextQualifier, '\\', importProfile.Delimiter);
            var tokenizer = new RFC4180Tokenizer(options);
            var csvParserOptions = new CsvParserOptions(true, tokenizer);
            var csvReaderOptions = new CsvReaderOptions([Environment.NewLine]);
            var csvMapper = new CsvBankTransactionMapping(importProfile, identifiedColumns);
            var csvParser = new CsvParser<ParsedBankTransaction>(csvParserOptions, csvMapper);

            var stringBuilder = new StringBuilder();
            for (int i = importProfile.HeaderRow - 1; i < fileLines.Count; i++)
            {
                stringBuilder.AppendLine(fileLines[i]);
            }

            var parsedResults = csvParser.ReadFromString(csvReaderOptions, stringBuilder.ToString()).ToList();
            ApplyMultiColumnMemoMapping(parsedResults, tokenizer, identifiedColumns, fileLines, importProfile, memoColumnNames);

            var duplicates = await DuplicateCheckOnParsedRecordsAsync(parsedResults, importProfile.AccountId, cancellationToken);
            return ImportPreviewResult.Success(identifiedColumns, parsedResults, duplicates);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "An unexpected error occurred.");
            return ImportPreviewResult.Failure(e.Message);
        }
    }

    public async Task<ImportExecutionResult> ImportAsync(
        ImportPreviewResult previewResult,
        Guid importProfileId,
        bool withoutDuplicates = true,
        CancellationToken cancellationToken = default)
    {
        var importProfile = GetImportProfile(importProfileId);
        if (importProfile is null) return ImportExecutionResult.Failure("Unable to find ImportProfile with the given id.");
        return await ImportAsync(previewResult, importProfile, withoutDuplicates, cancellationToken);
    }

    public async Task<ImportExecutionResult> ImportAsync(
        ImportPreviewResult previewResult,
        ImportProfile importProfile,
        bool withoutDuplicates = true,
        CancellationToken cancellationToken = default)
    {
        if (!previewResult.IsSuccessful)
            return ImportExecutionResult.Failure("Unable to Import Data as current settings are invalid.");
        if (previewResult.ValidRecords == 0)
            return ImportExecutionResult.Failure("No valid records available for import.");

        return await Task.Run(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                var recordsToImport = previewResult.ParsedRecords
                    .Where(i => i.IsValid)
                    .ToList();

                var skippedDuplicateRecords = 0;
                if (withoutDuplicates && previewResult.Duplicates.Any())
                {
                    var duplicateRecords = previewResult.Duplicates
                        .Select(i => i.ParsedBankTransaction)
                        .ToHashSet();
                    skippedDuplicateRecords = duplicateRecords.Count;
                    recordsToImport.RemoveAll(duplicateRecords.Contains);
                }

                var newRecords = new List<BankTransaction>();
                foreach (var newRecord in recordsToImport.Select(i => i.Result.AsBankTransaction()))
                {
                    newRecord.AccountId = importProfile.AccountId;
                    newRecords.Add(newRecord);
                }

                var result = _serviceManager.BankTransactionService
                    .ImportTransactions(newRecords)
                    .ToList();

                return ImportExecutionResult.Success(
                    $"Successfully imported {result.Count} records.",
                    result.Count,
                    previewResult.ValidRecords,
                    skippedDuplicateRecords);
            }
            catch (ServiceException e)
            {
                return ImportExecutionResult.Failure(e.Message);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "An unexpected error occurred.");
                return ImportExecutionResult.Failure("An unexpected error occurred. Please check the logs for more details.");
            }
        }, cancellationToken);
    }

    private ImportProfile? GetImportProfile(Guid importProfileId)
    {
        try
        {
            return _serviceManager.ImportProfileService.Get(importProfileId);
        }
        catch (ServiceException e)
        {
            _logger.LogWarning(e, "Import profile lookup failed for id {ImportProfileId}.", importProfileId);
            return null;
        }
    }

    private static List<string> ReadLines(string fileText)
    {
        var lines = new List<string>();
        using var reader = new StringReader(fileText);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lines.Add(line);
        }

        return lines;
    }

    private static (bool IsSuccessful, string Message, List<string> IdentifiedColumns) LoadHeaders(
        IReadOnlyList<string> fileLines,
        ImportProfile importProfile)
    {
        if (importProfile.HeaderRow < 1 || importProfile.HeaderRow > fileLines.Count)
            return (false, "Cannot read headers with given header row.", []);

        var headerLine = fileLines[importProfile.HeaderRow - 1];
        var columns = headerLine.Split(importProfile.Delimiter);
        var identifiedColumns = new List<string>();
        foreach (var column in columns)
        {
            var normalizedColumn = column
                .Trim()
                .Trim(importProfile.TextQualifier)
                .Trim();

            if (!string.IsNullOrEmpty(normalizedColumn))
                identifiedColumns.Add(normalizedColumn);
        }

        return identifiedColumns.Count == 0
            ? (false, "No headers found.", [])
            : (true, string.Empty, identifiedColumns);
    }

    private static (bool IsSuccessful, string Message) ValidateMappedColumns(
        ImportProfile importProfile,
        IReadOnlyCollection<string> identifiedColumns,
        IReadOnlyCollection<string> memoColumnNames)
    {
        if (!identifiedColumns.Contains(importProfile.TransactionDateColumnName!))
            return (false, "Mapped Transaction Date column was not found in the file headers.");
        if (!identifiedColumns.Contains(importProfile.AmountColumnName!))
            return (false, "Mapped Amount column was not found in the file headers.");
        if (memoColumnNames.Any(i => !identifiedColumns.Contains(i)))
            return (false, "One or more mapped Memo columns were not found in the file headers.");
        if (!string.IsNullOrWhiteSpace(importProfile.PayeeColumnName) &&
            !identifiedColumns.Contains(importProfile.PayeeColumnName))
            return (false, "Mapped Payee column was not found in the file headers.");
        if (!string.IsNullOrWhiteSpace(importProfile.CreditColumnName) &&
            !identifiedColumns.Contains(importProfile.CreditColumnName))
            return (false, "Mapped Credit column was not found in the file headers.");
        if (!string.IsNullOrWhiteSpace(importProfile.CreditColumnIdentifierColumnName) &&
            !identifiedColumns.Contains(importProfile.CreditColumnIdentifierColumnName))
            return (false, "Mapped Credit Column Identifier column was not found in the file headers.");

        return (true, string.Empty);
    }

    private static void ApplyMultiColumnMemoMapping(
        IReadOnlyList<CsvMappingResult<ParsedBankTransaction>> parsedResults,
        RFC4180Tokenizer tokenizer,
        IReadOnlyList<string> identifiedColumns,
        IReadOnlyList<string> fileLines,
        ImportProfile importProfile,
        IReadOnlyCollection<string> memoColumnNames)
    {
        var identifiedColumnsList = identifiedColumns.ToList();
        var memoColumnIndices = memoColumnNames
            .Select(columnName => identifiedColumnsList.IndexOf(columnName))
            .Where(i => i >= 0)
            .ToList();

        if (memoColumnIndices.Count <= 1) return;

        for (var i = 0; i < parsedResults.Count; i++)
        {
            var parsedResult = parsedResults[i];
            if (!parsedResult.IsValid || parsedResult.Result is null) continue;

            var fileLineIndex = importProfile.HeaderRow + i;
            if (fileLineIndex >= fileLines.Count) break;

            var tokens = tokenizer.Tokenize(fileLines[fileLineIndex]);
            parsedResult.Result.Memo = string.Join(
                " - ",
                memoColumnIndices
                    .Where(index => index < tokens.Length)
                    .Select(index => tokens[index]
                        .Trim()
                        .Trim(importProfile.TextQualifier)
                        .Trim())
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .ToList());
        }
    }

    private async Task<List<TransactionImportDuplicate>> DuplicateCheckOnParsedRecordsAsync(
        IReadOnlyCollection<CsvMappingResult<ParsedBankTransaction>> parsedRecords,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var transactions = _serviceManager.BankTransactionService
                .GetFromAccount(accountId)
                .ToList();
            var validParsedRecords = parsedRecords
                .Where(i => i.IsValid)
                .ToList();

            var matchQuery = validParsedRecords
                .GroupJoin(
                    transactions,
                    i => i.Result.AsBankTransaction(),
                    j => j,
                    (parsedRecord, matches) =>
                        new { ParsedRecord = parsedRecord, MatchList = matches.ToList() },
                    new DuplicateMatchComparer())
                .ToList();

            return matchQuery
                .Where(i => i.MatchList.Count > 0)
                .Select(i => new TransactionImportDuplicate(i.ParsedRecord, i.MatchList))
                .ToList();
        }, cancellationToken);
    }
}



