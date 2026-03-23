using System.Collections.Generic;
using System.Linq;
using OpenBudgeteer.Core.Common;
using TinyCsvParser.Mapping;

namespace OpenBudgeteer.Core.Importing;

public class ImportPreviewResult
{
    public bool IsSuccessful { get; }
    public string Message { get; }
    public List<string> IdentifiedColumns { get; }
    public List<CsvMappingResult<ParsedBankTransaction>> ParsedRecords { get; }
    public List<TransactionImportDuplicate> Duplicates { get; }

    public int TotalRecords => ParsedRecords.Count;
    public int RecordsWithErrors => ParsedRecords.Count(i => !i.IsValid);
    public int ValidRecords => ParsedRecords.Count(i => i.IsValid);
    public int PotentialDuplicates => Duplicates.Count;

    private ImportPreviewResult(
        bool isSuccessful,
        string message,
        List<string>? identifiedColumns = null,
        List<CsvMappingResult<ParsedBankTransaction>>? parsedRecords = null,
        List<TransactionImportDuplicate>? duplicates = null)
    {
        IsSuccessful = isSuccessful;
        Message = message;
        IdentifiedColumns = identifiedColumns ?? [];
        ParsedRecords = parsedRecords ?? [];
        Duplicates = duplicates ?? [];
    }

    public static ImportPreviewResult Success(
        List<string> identifiedColumns,
        List<CsvMappingResult<ParsedBankTransaction>> parsedRecords,
        List<TransactionImportDuplicate> duplicates)
    {
        return new ImportPreviewResult(true, string.Empty, identifiedColumns, parsedRecords, duplicates);
    }

    public static ImportPreviewResult Failure(string message)
    {
        return new ImportPreviewResult(false, message);
    }
}

