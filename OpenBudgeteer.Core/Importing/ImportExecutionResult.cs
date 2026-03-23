namespace OpenBudgeteer.Core.Importing;

public class ImportExecutionResult
{
    public bool IsSuccessful { get; }
    public string Message { get; }
    public int ImportedRecords { get; }
    public int AttemptedValidRecords { get; }
    public int SkippedDuplicateRecords { get; }

    private ImportExecutionResult(
        bool isSuccessful,
        string message,
        int importedRecords = 0,
        int attemptedValidRecords = 0,
        int skippedDuplicateRecords = 0)
    {
        IsSuccessful = isSuccessful;
        Message = message;
        ImportedRecords = importedRecords;
        AttemptedValidRecords = attemptedValidRecords;
        SkippedDuplicateRecords = skippedDuplicateRecords;
    }

    public static ImportExecutionResult Success(
        string message,
        int importedRecords,
        int attemptedValidRecords,
        int skippedDuplicateRecords)
    {
        return new ImportExecutionResult(true, message, importedRecords, attemptedValidRecords, skippedDuplicateRecords);
    }

    public static ImportExecutionResult Failure(string message)
    {
        return new ImportExecutionResult(false, message);
    }
}

