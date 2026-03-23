using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenBudgeteer.Core.Data.Entities.Models;

namespace OpenBudgeteer.Core.Importing;

public interface ITransactionImportService
{
    Task<ImportPreviewResult> PreviewAsync(
        Stream stream,
        Guid importProfileId,
        CancellationToken cancellationToken = default);

    Task<ImportPreviewResult> PreviewAsync(
        string fileText,
        Guid importProfileId,
        CancellationToken cancellationToken = default);

    Task<ImportPreviewResult> PreviewAsync(
        Stream stream,
        ImportProfile importProfile,
        CancellationToken cancellationToken = default);

    Task<ImportPreviewResult> PreviewAsync(
        string fileText,
        ImportProfile importProfile,
        CancellationToken cancellationToken = default);

    Task<ImportExecutionResult> ImportAsync(
        ImportPreviewResult previewResult,
        Guid importProfileId,
        bool withoutDuplicates = true,
        CancellationToken cancellationToken = default);

    Task<ImportExecutionResult> ImportAsync(
        ImportPreviewResult previewResult,
        ImportProfile importProfile,
        bool withoutDuplicates = true,
        CancellationToken cancellationToken = default);
}

