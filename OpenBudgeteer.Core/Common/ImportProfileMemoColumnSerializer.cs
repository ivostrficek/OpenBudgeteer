using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace OpenBudgeteer.Core.Common;

internal static class ImportProfileMemoColumnSerializer
{
    public static List<string> Deserialize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];

        var trimmedValue = value.Trim();
        if (!trimmedValue.StartsWith("[")) return [trimmedValue];

        try
        {
            var parsedValues = JsonSerializer.Deserialize<List<string>>(trimmedValue);
            return Normalize(parsedValues);
        }
        catch (JsonException)
        {
            return [trimmedValue];
        }
    }

    public static List<string> Normalize(IEnumerable<string>? value)
    {
        return value?
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Select(i => i.Trim())
            .Distinct()
            .ToList() ?? [];
    }

    public static string Serialize(IEnumerable<string>? value)
    {
        var memoColumnNames = Normalize(value);
        return memoColumnNames.Count switch
        {
            0 => string.Empty,
            1 => memoColumnNames[0],
            _ => JsonSerializer.Serialize(memoColumnNames)
        };
    }
}

