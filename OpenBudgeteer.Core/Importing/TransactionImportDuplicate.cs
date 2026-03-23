using System.Collections.Generic;
using OpenBudgeteer.Core.Common;
using OpenBudgeteer.Core.Data.Entities.Models;
using TinyCsvParser.Mapping;

namespace OpenBudgeteer.Core.Importing;

public record TransactionImportDuplicate(
    CsvMappingResult<ParsedBankTransaction> ParsedBankTransaction,
    List<BankTransaction> Duplicates);

