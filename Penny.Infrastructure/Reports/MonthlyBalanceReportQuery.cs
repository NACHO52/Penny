using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Penny.Infrastructure.Data;

namespace Penny.Infrastructure.Reports;

public sealed record MonthlyBalanceRow(
    int Month, decimal Income, decimal Remainder, decimal Expense,
    double? ExpenseRatio, decimal AccumulatedBalance, decimal AccumulatedExpense);

public static class MonthlyBalanceReportQuery
{
    public static async Task<IReadOnlyList<MonthlyBalanceRow>> GetMonthlyBalanceReportAsync(
        this PennyDbContext db, string userId, int accountId, int year, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandType = CommandType.StoredProcedure;
            command.CommandText = "dbo.GetMonthlyBalanceReport";
            command.Parameters.Add(new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId });
            command.Parameters.Add(new SqlParameter("@AccountId", SqlDbType.Int) { Value = accountId });
            command.Parameters.Add(new SqlParameter("@Year", SqlDbType.Int) { Value = year });

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var rows = new List<MonthlyBalanceRow>(12);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(new MonthlyBalanceRow(
                    reader.GetInt32(0), reader.GetDecimal(1), reader.GetDecimal(2), reader.GetDecimal(3),
                    reader.IsDBNull(4) ? null : reader.GetDouble(4), reader.GetDecimal(5), reader.GetDecimal(6)));
            }
            return rows;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
