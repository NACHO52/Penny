using Penny.Domain.Account;

namespace Penny.Api.Account;

using System.Text.Json.Serialization;

public sealed record AccountResponseDTO(
    int Id,
    string Name,
    CurrencyCode CurrencyCode,
    decimal InitialBalance,
    [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal CurrentBalance,
    AccountBalanceComparisonDTO BalanceComparison);

public sealed record AccountBalanceComparisonDTO(
    DateOnly ReferenceDate,
    [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal Difference,
    decimal? Ratio)
{
    public static AccountBalanceComparisonDTO Create(DateTime monthStart, decimal previousNet, decimal currentNet)
    {
        var difference = currentNet - previousNet;
        return new(DateOnly.FromDateTime(monthStart.AddDays(-1)), difference,
            previousNet == 0 ? null : difference / Math.Abs(previousNet));
    }
}
