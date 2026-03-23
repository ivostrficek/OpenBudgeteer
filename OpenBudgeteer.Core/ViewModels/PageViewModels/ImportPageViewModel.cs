using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OpenBudgeteer.Core.Common;
using OpenBudgeteer.Core.Importing;
using OpenBudgeteer.Core.Data.Contracts.Services;
using OpenBudgeteer.Core.Data.Entities.Models;
using OpenBudgeteer.Core.Data.Services.Exceptions;
using OpenBudgeteer.Core.ViewModels.EntityViewModels;
using TinyCsvParser.Mapping;

namespace OpenBudgeteer.Core.ViewModels.PageViewModels;

public class ImportPageViewModel : ViewModelBase
{
    private string _filePath;
    /// <summary>
    /// Path to the file which should be imported
    /// </summary>
    public string FilePath
    {
        get => _filePath;
        set => Set(ref _filePath, value);
    }

    private string _fileText;
    /// <summary>
    /// Readonly content of the file
    /// </summary>
    public string FileText
    {
        get => _fileText;
        set
        {
            if (value == _fileText) return;
            Set(ref _fileText, value);
            _fileLines = value.Split(Environment.NewLine);
            _lastImportPreviewResult = null;
            _isProfileValid = false;
        }
    }

    private ImportProfileViewModel? _selectedImportProfile;
    /// <summary>
    /// Selected profile with import settings from the database
    /// </summary>
    public ImportProfileViewModel? SelectedImportProfile
    {
        get => _selectedImportProfile;
        set
        {
            Set(ref _selectedImportProfile, value);
            if (value is not null) ModifiedImportProfile =  ImportProfileViewModel.CreateAsCopy(value);
        }
    }

    private ImportProfileViewModel _modifiedImportProfile;
    /// <summary>
    /// Profile with import settings which can contain modifications set by the UI that have been not yet
    /// stored in the database
    /// </summary>
    public ImportProfileViewModel ModifiedImportProfile
    {
        get => _modifiedImportProfile;
        set
        {
            Set(ref _modifiedImportProfile, value);
            LoadHeaders();
        }
    }

    private int _totalRecords;
    /// <summary>
    /// Number of records identified in the file
    /// </summary>
    public int TotalRecords
    {
        get => _totalRecords;
        private set => Set(ref _totalRecords, value);
    }

    private int _recordsWithErrors;
    /// <summary>
    /// Number of records where import will fail or has failed
    /// </summary>
    public int RecordsWithErrors
    {
        get => _recordsWithErrors;
        private set => Set(ref _recordsWithErrors, value);
    }

    private int _validRecords;
    /// <summary>
    /// Number of records where import will be or was successful
    /// </summary>
    public int ValidRecords
    {
        get => _validRecords;
        private set => Set(ref _validRecords, value);
    }

    private int _potentialDuplicates;
    /// <summary>
    /// Number of records which have been identified as potential duplicate
    /// </summary>
    public int PotentialDuplicates
    {
        get => _potentialDuplicates;
        private set => Set(ref _potentialDuplicates, value);
    }

    /// <summary>
    /// Available <see cref="ImportProfile"/> in the database
    /// </summary>
    public readonly ObservableCollection<ImportProfileViewModel> AvailableImportProfiles;

    /// <summary>
    /// Helper collection to list all available <see cref="Account"/> in the database
    /// </summary>
    public readonly ObservableCollection<AccountViewModel> AvailableAccounts;

    /// <summary>
    /// Collection of columns that have been identified in the CSV file
    /// </summary>
    public readonly ObservableCollection<string> IdentifiedColumns;

    /// <summary>
    /// Results of <see cref="TinyCsvParser"/>
    /// </summary>
    public readonly ObservableCollection<CsvMappingResult<ParsedBankTransaction>> ParsedRecords;

    /// <summary>
    /// Collection of all parsed CSV records which are a potential duplicate of existing <see cref="BankTransaction"/>
    /// </summary>
    public readonly ObservableCollection<TransactionImportDuplicate> Duplicates;

    private bool _isProfileValid;
    private string[]? _fileLines;
    private ImportPreviewResult? _lastImportPreviewResult;
    private readonly ITransactionImportService _transactionImportService;

    /// <summary>
    /// Basic constructor
    /// </summary>
    /// <param name="serviceManager">Reference to API based services</param>
    public ImportPageViewModel(IServiceManager serviceManager)
        : base(serviceManager, serviceManager.CreateLogger(typeof(ImportPageViewModel)))
    {
        AvailableImportProfiles = new ObservableCollection<ImportProfileViewModel>();
        AvailableAccounts = new ObservableCollection<AccountViewModel>();
        IdentifiedColumns = new ObservableCollection<string>();
        ParsedRecords = new ObservableCollection<CsvMappingResult<ParsedBankTransaction>>();
        Duplicates = new ObservableCollection<TransactionImportDuplicate>();
        _filePath = string.Empty;
        _fileText = string.Empty;
        _modifiedImportProfile = ImportProfileViewModel.CreateEmpty(serviceManager);
        _transactionImportService = new TransactionImportService(serviceManager);
    }

    /// <summary>
    /// Initialize ViewModel and load data from database
    /// </summary>
    /// <returns></returns>
    public ViewModelOperationResult LoadData()
    {
        try
        {
            // Handle available ImportProfiles
            LoadAvailableProfiles();
            SelectedImportProfile = null;
            ModifiedImportProfile = ImportProfileViewModel.CreateEmpty(ServiceManager);

            // Handle available Accounts
            AvailableAccounts.Clear();
            foreach (var account in ServiceManager.AccountService.GetActiveAccounts())
            {
                AvailableAccounts.Add(AccountViewModel.CreateFromAccount(ServiceManager, account));
            }

            return new ViewModelOperationResult(true);
        }
        catch (ServiceException e)
        {
            return new ViewModelOperationResult(false, e.Message);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "An unexpected error occurred.");
            return new ViewModelOperationResult(false, "An unexpected error occurred. Please check the logs for more details.");
        }
    }

    /// <summary>
    /// Open a file based on <see cref="FilePath"/> and read its content
    /// </summary>
    /// <returns>Object which contains information and results of this method</returns>
    public ViewModelOperationResult HandleOpenFile()
    {
        try
        {
            FileText = File.ReadAllText(FilePath, Encoding.GetEncoding("utf-8"));

            return new ViewModelOperationResult(true);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "An unexpected error occurred.");
            return new ViewModelOperationResult(false, "An unexpected error occurred. Please check the logs for more details.");
        }
    }

    /// <summary>
    /// Open a file based on results of an OpenFileDialog and read its content
    /// </summary>
    /// <param name="dialogResults">OpenFileDialog results</param>
    /// <returns>Object which contains information and results of this method</returns>
    public ViewModelOperationResult HandleOpenFile(string[] dialogResults)
    {
        try
        {
            if (!dialogResults.Any()) return new ViewModelOperationResult(true);
            FilePath = dialogResults[0];
            return HandleOpenFile();
        }
        catch (Exception e)
        {
            Logger.LogError(e, "An unexpected error occurred.");
            return new ViewModelOperationResult(false, "An unexpected error occurred. Please check the logs for more details.");
        }
    }

    /// <summary>
    /// Open a file based on a <see cref="Stream"/> and read its content
    /// </summary>
    /// <param name="stream">Stream to the file</param>
    /// <returns>Object which contains information and results of this method</returns>
    public async Task<ViewModelOperationResult> HandleOpenFileAsync(Stream stream)
    {
        try
        {
            var stringBuilder = new StringBuilder();
            FilePath = string.Empty;

            using var lineReader = new StreamReader(stream, Encoding.GetEncoding("utf-8"));
            var line = await lineReader.ReadLineAsync();
            while(line is not null)
            {
                stringBuilder.AppendLine(line);
                line = await lineReader.ReadLineAsync();
            }

            FileText = stringBuilder.ToString();

            return new ViewModelOperationResult(true);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "An unexpected error occurred.");
            return new ViewModelOperationResult(false, "An unexpected error occurred. Please check the logs for more details.");
        }
    }

    /// <summary>
    /// Reset all figures and parsed records
    /// </summary>
    public void ResetLoadFigures()
    {
        _lastImportPreviewResult = null;
        _isProfileValid = false;
        ParsedRecords.Clear();
        TotalRecords = 0;
        RecordsWithErrors = 0;
        ValidRecords = 0;
        PotentialDuplicates = 0;
        Duplicates.Clear();
    }

    /// <summary>
    /// Reads column headers from the loaded file and updates current column mapping
    /// </summary>
    /// <remarks>
    /// Uses settings from current <see cref="ModifiedImportProfile"/>
    /// </remarks>
    /// <returns>Object which contains information and results of this method</returns>
    public ViewModelOperationResult LoadHeaders()
    {
        try
        {
            IdentifiedColumns.Clear();

            // Consistency checks
            if (_fileLines is null) return FallbackWithError("File content not loaded.");
            if (ModifiedImportProfile.HeaderRow < 1 || ModifiedImportProfile.HeaderRow > _fileLines.Length)
                return FallbackWithError("Cannot read headers with given header row.");

            // Collect Columns for Column Mapping selection
            var headerLine = _fileLines[ModifiedImportProfile.HeaderRow - 1];
            var columns = headerLine.Split(ModifiedImportProfile.Delimiter);
            foreach (var column in columns)
            {
                var normalizedColumn = column
                    .Trim()
                    .Trim(ModifiedImportProfile.TextQualifier)
                    .Trim(); // Exclude text qualifier and trailing line ending whitespace

                if (!string.IsNullOrEmpty(normalizedColumn))
                    IdentifiedColumns.Add(normalizedColumn);
            }

            // Make an initial selection after loading headers if possible
            if (IdentifiedColumns.Count == 0) return FallbackWithError("No headers found.");
            if (SelectedImportProfile is null)
            {
                var firstSelection = IdentifiedColumns.First();
                // No profile has been selected, column mapping is being created from scratch
                ModifiedImportProfile.TransactionDateColumnName = firstSelection;
                ModifiedImportProfile.PayeeColumnName = firstSelection;
                ModifiedImportProfile.MemoColumnNames = [firstSelection];
                ModifiedImportProfile.AmountColumnName = firstSelection;
                ModifiedImportProfile.CreditColumnName = firstSelection;
                ModifiedImportProfile.CreditColumnIdentifierColumnName = firstSelection;
            }
            else
            {
                // A profile has been selected, check if the columns really exist, otherwise reset
                // This can also potentially restore existing column mapping in case the header row number had to be updated
                ModifiedImportProfile.TransactionDateColumnName =
                    GetAssignableColumnName(SelectedImportProfile.TransactionDateColumnName);
                ModifiedImportProfile.PayeeColumnName =
                    GetAssignableColumnName(SelectedImportProfile.PayeeColumnName);
                ModifiedImportProfile.MemoColumnNames = SelectedImportProfile.MemoColumnNames
                    .Where(IdentifiedColumns.Contains)
                    .ToList();
                ModifiedImportProfile.AmountColumnName =
                    GetAssignableColumnName(SelectedImportProfile.AmountColumnName);
                ModifiedImportProfile.CreditColumnName =
                    GetAssignableColumnName(SelectedImportProfile.CreditColumnName);
                ModifiedImportProfile.CreditColumnIdentifierColumnName =
                    GetAssignableColumnName(SelectedImportProfile.CreditColumnIdentifierColumnName);
            }

            return new ViewModelOperationResult(true);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "An unexpected error occurred.");
            return FallbackWithError("An unexpected error occurred. Please check the logs for more details.");
        }

        string GetAssignableColumnName(string columnName)
        {
            return IdentifiedColumns.Contains(columnName) ? columnName : string.Empty;
        }

        ViewModelOperationResult FallbackWithError(string message)
        {
            // Something went wrong, reset current mapping
            ModifiedImportProfile.PayeeColumnName = string.Empty;
            ModifiedImportProfile.MemoColumnNames = [];
            ModifiedImportProfile.AmountColumnName = string.Empty;
            ModifiedImportProfile.CreditColumnName = string.Empty;
            ModifiedImportProfile.CreditColumnIdentifierColumnName = string.Empty;

            return new ViewModelOperationResult(false, $"Unable to load Headers: {message}");
        }
    }

    /// <summary>
    /// Reads the file and parses the content to a set of <see cref="BankTransaction"/>.
    /// Results will be stored in <see cref="ParsedRecords"/>
    /// </summary>
    /// <remarks>
    /// Sets also figures of the ViewModel like <see cref="TotalRecords"/> or <see cref="ValidRecords"/>
    /// </remarks>
    /// <returns>Object which contains information and results of this method</returns>
    public async Task<ViewModelOperationResult> ValidateDataAsync()
    {
        try
        {
            var previewResult = await _transactionImportService.PreviewAsync(FileText, ModifiedImportProfile.ConvertToDto());
            if (!previewResult.IsSuccessful) return ReturnWithError(previewResult.Message);

            _lastImportPreviewResult = previewResult;
            ParsedRecords.Clear();
            Duplicates.Clear();
            IdentifiedColumns.Clear();
            foreach (var identifiedColumn in previewResult.IdentifiedColumns)
            {
                IdentifiedColumns.Add(identifiedColumn);
            }

            foreach (var parsedResult in previewResult.ParsedRecords)
            {
                ParsedRecords.Add(parsedResult);
            }

            foreach (var duplicate in previewResult.Duplicates)
            {
                Duplicates.Add(duplicate);
            }

            TotalRecords = previewResult.TotalRecords;
            RecordsWithErrors = previewResult.RecordsWithErrors;
            ValidRecords = previewResult.ValidRecords;
            PotentialDuplicates = previewResult.PotentialDuplicates;

            if (ValidRecords > 0) _isProfileValid = true;
            return new ViewModelOperationResult(true);
        }
        catch (Exception e)
        {
            return ReturnWithError(e.Message);
        }

        ViewModelOperationResult ReturnWithError(string message)
        {
            TotalRecords = 0;
            RecordsWithErrors = 0;
            ValidRecords = 0;
            PotentialDuplicates = 0;
            ParsedRecords.Clear();
            Duplicates.Clear();
            return new ViewModelOperationResult(false, message);
        }
    }

    /// <summary>
    /// Update counts of several statistics
    /// </summary>
    private void UpdateCountValues()
    {
        TotalRecords = ParsedRecords.Count;
        RecordsWithErrors = ParsedRecords.Count(i => !i.IsValid);
        ValidRecords = ParsedRecords.Count(i => i.IsValid);
        PotentialDuplicates = Duplicates.Count;
    }

    /// <summary>
    /// Removes the passed duplicate from the parsed records to exclude it from import
    /// </summary>
    /// <param name="duplicate">Duplicate that should be excluded</param>
    public void ExcludeDuplicateRecord(TransactionImportDuplicate duplicate)
    {
        ParsedRecords.Remove(duplicate.ParsedBankTransaction);
        Duplicates.Remove(duplicate);
        _lastImportPreviewResult?.ParsedRecords.Remove(duplicate.ParsedBankTransaction);
        _lastImportPreviewResult?.Duplicates.Remove(duplicate);
        UpdateCountValues();
    }

    /// <summary>
    /// Uses data from <see cref="ParsedRecords"/> to store it in the database
    /// </summary>
    /// <param name="withoutDuplicates">Ignore records identified as potential duplicate</param>
    /// <returns>Object which contains information and results of this method</returns>
    public async Task<ViewModelOperationResult> ImportDataAsync(bool withoutDuplicates = true)
    {
        if (!_isProfileValid || _lastImportPreviewResult is null)
            return new ViewModelOperationResult(false, "Unable to Import Data as current settings are invalid.");

        var result = await _transactionImportService.ImportAsync(
            _lastImportPreviewResult,
            ModifiedImportProfile.ConvertToDto(),
            withoutDuplicates);

        return result.IsSuccessful
            ? new ViewModelOperationResult(true, result.Message)
            : new ViewModelOperationResult(false, result.Message);
    }

    /// <summary>
    /// Helper method to load <see cref="ImportProfile"/> from the database
    /// </summary>
    private void LoadAvailableProfiles()
    {
        AvailableImportProfiles.Clear();
        foreach (var profile in ServiceManager.ImportProfileService.GetAll())
        {
            AvailableImportProfiles.Add(ImportProfileViewModel.CreateFromImportProfile(ServiceManager, profile));
        }
    }

    /// <summary>
    /// Creates a new <see cref="ImportProfile"/> in the database based on <see cref="ModifiedImportProfile"/> data
    /// </summary>
    /// <returns>Object which contains information and results of this method</returns>
    public ViewModelOperationResult CreateProfile()
    {
        try
        {
            var result = ModifiedImportProfile.CreateProfile();
            if (!result.IsSuccessful) return new ViewModelOperationResult(false, result.Message);
            LoadAvailableProfiles();
            SelectedImportProfile = ModifiedImportProfile; //Setter will automatically create a detached copy for ModifiedImportProfile
            return new ViewModelOperationResult(true);
        }
        catch (ServiceException e)
        {
            return new ViewModelOperationResult(false, e.Message);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "An unexpected error occurred.");
            return new ViewModelOperationResult(false, "An unexpected error occurred. Please check the logs for more details.");
        }
    }

    /// <summary>
    /// Updates data of the current <see cref="ModifiedImportProfile"/> in the database
    /// </summary>
    /// <returns>Object which contains information and results of this method</returns>
    public ViewModelOperationResult SaveProfile()
    {
        var result = ModifiedImportProfile.SaveProfile();
        LoadAvailableProfiles();
        SelectedImportProfile = ModifiedImportProfile; //Setter will automatically create a detached copy for ModifiedImportProfile

        return result;
    }

    /// <summary>
    /// Deletes the <see cref="ImportProfile"/> from the database based on <see cref="ModifiedImportProfile"/>
    /// </summary>
    /// <returns>Object which contains information and results of this method</returns>
    public ViewModelOperationResult DeleteProfile()
    {
        try
        {
            var result = ModifiedImportProfile.DeleteProfile();
            if (!result.IsSuccessful) return new ViewModelOperationResult(false, result.Message);
            LoadAvailableProfiles();
            SelectedImportProfile = ImportProfileViewModel.CreateEmpty(ServiceManager);

            return new ViewModelOperationResult(true);
        }
        catch (ServiceException e)
        {
            return new ViewModelOperationResult(false, e.Message);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "An unexpected error occurred.");
            return new ViewModelOperationResult(false, "An unexpected error occurred. Please check the logs for more details.");
        }
    }
}
