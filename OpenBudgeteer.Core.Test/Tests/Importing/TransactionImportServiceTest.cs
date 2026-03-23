using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using OpenBudgeteer.Core.Data.Entities.Models;
using OpenBudgeteer.Core.Importing;
using OpenBudgeteer.Core.Test.Mocking;
using OpenBudgeteer.Core.Test.Mocking.Services;
using Xunit;

namespace OpenBudgeteer.Core.Test.Tests.Importing;

public class TransactionImportServiceTest
{
    private readonly Account _testAccount = new()
    {
        Id = Guid.NewGuid(),
        Name = "Test Account",
        IsActive = 1
    };

    public TransactionImportServiceTest()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    private MockDatabase SetupMockDatabase()
    {
        return new MockDatabase
        {
            Accounts = { [_testAccount.Id] = _testAccount }
        };
    }

    [Fact]
    public async Task PreviewAsync_ByProfileId_CheckValidateDataWithMultipleMemoColumns()
    {
        var serviceManager = new MockServiceManager(SetupMockDatabase());
        var importProfile = new ImportProfile
        {
            ProfileName = "Test Profile",
            TransactionDateColumnName = "Date",
            PayeeColumnName = "Payee",
            MemoColumnName = JsonSerializer.Serialize(new[] { "Payee", "Memo" }),
            AmountColumnName = "Amount (EUR)",
            Delimiter = ';',
            TextQualifier = '"',
            DateFormat = "dd.MM.yyyy",
            NumberFormat = "de-DE",
            HeaderRow = 11,
            AccountId = _testAccount.Id
        };
        serviceManager.ImportProfileService.Create(importProfile);

        var service = new TransactionImportService(serviceManager);
        await using var stream = File.OpenRead("./Resources/TestImportFile1.txt");

        var previewResult = await service.PreviewAsync(stream, importProfile.Id);

        Assert.True(previewResult.IsSuccessful, previewResult.Message);
        Assert.Equal(4, previewResult.TotalRecords);
        Assert.Equal(4, previewResult.ValidRecords);
        Assert.Equal(0, previewResult.RecordsWithErrors);
        Assert.Equal(0, previewResult.PotentialDuplicates);
        Assert.Equal("Lorem ipsum - dolor sit amet", previewResult.ParsedRecords[0].Result.Memo);
        Assert.Equal("Foobar Company", previewResult.ParsedRecords[1].Result.Memo);
        Assert.Equal("EMPLOYER - Income Feb/2022", previewResult.ParsedRecords[2].Result.Memo);
        Assert.Equal("The Webshop.com - Billing", previewResult.ParsedRecords[3].Result.Memo);
    }

    [Fact]
    public async Task ImportAsync_WithoutDuplicates_SkipsKnownDuplicates()
    {
        var serviceManager = new MockServiceManager(SetupMockDatabase());
        var importProfile = new ImportProfile
        {
            ProfileName = "Test Profile",
            TransactionDateColumnName = "Date",
            PayeeColumnName = "Payee",
            MemoColumnName = "Memo",
            AmountColumnName = "Amount (EUR)",
            Delimiter = ';',
            TextQualifier = '"',
            DateFormat = "dd.MM.yyyy",
            NumberFormat = "de-DE",
            HeaderRow = 11,
            AccountId = _testAccount.Id
        };
        serviceManager.ImportProfileService.Create(importProfile);

        var service = new TransactionImportService(serviceManager);

        await using (var firstStream = File.OpenRead("./Resources/TestImportFile3.txt"))
        {
            var firstPreview = await service.PreviewAsync(firstStream, importProfile);
            Assert.True(firstPreview.IsSuccessful, firstPreview.Message);
            Assert.Equal(2, firstPreview.ValidRecords);
            Assert.Equal(0, firstPreview.PotentialDuplicates);

            var firstImport = await service.ImportAsync(firstPreview, importProfile);
            Assert.True(firstImport.IsSuccessful, firstImport.Message);
            Assert.Equal(2, firstImport.ImportedRecords);
        }

        await using (var secondStream = File.OpenRead("./Resources/TestImportFile1.txt"))
        {
            var secondPreview = await service.PreviewAsync(secondStream, importProfile.Id);
            Assert.True(secondPreview.IsSuccessful, secondPreview.Message);
            Assert.Equal(4, secondPreview.ValidRecords);
            Assert.Equal(2, secondPreview.PotentialDuplicates);

            var secondImport = await service.ImportAsync(secondPreview, importProfile.Id, withoutDuplicates: true);
            Assert.True(secondImport.IsSuccessful, secondImport.Message);
            Assert.Equal(2, secondImport.ImportedRecords);
            Assert.Equal(2, secondImport.SkippedDuplicateRecords);
        }

        Assert.Equal(4, serviceManager.BankTransactionService.GetAll().Count());
    }

    [Fact]
    public async Task PreviewAsync_ReturnsFailure_WhenMappedColumnsAreMissing()
    {
        var serviceManager = new MockServiceManager(SetupMockDatabase());
        var importProfile = new ImportProfile
        {
            ProfileName = "Test Profile",
            TransactionDateColumnName = "Date",
            PayeeColumnName = "Payee",
            MemoColumnName = "Memo",
            AmountColumnName = "Missing Amount Column",
            Delimiter = ';',
            TextQualifier = '"',
            DateFormat = "dd.MM.yyyy",
            NumberFormat = "de-DE",
            HeaderRow = 11,
            AccountId = _testAccount.Id
        };

        var service = new TransactionImportService(serviceManager);
        await using var stream = File.OpenRead("./Resources/TestImportFile1.txt");

        var previewResult = await service.PreviewAsync(stream, importProfile);

        Assert.False(previewResult.IsSuccessful);
        Assert.Contains("Mapped Amount column", previewResult.Message);
    }
}




