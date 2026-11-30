using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Penny.Infrastructure.Data.Migrations;

[DbContext(typeof(PennyDbContext))]
[Migration("20261130000000_AddMonthlyBalanceReport")]
public sealed class AddMonthlyBalanceReport : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            EXEC(N'
            CREATE PROCEDURE [dbo].[GetMonthlyBalanceReport]
                @UserId nvarchar(450),
                @AccountId int,
                @Year int
            AS
            BEGIN
                SET NOCOUNT ON;

                DECLARE @StartDate datetime2(7) = DATEFROMPARTS(@Year, 1, 1);
                DECLARE @EndDate datetime2(7) = DATETIME2FROMPARTS(@Year, 12, 31, 23, 59, 59, 9999999, 7);

                WITH SelectedAccount AS (
                    SELECT Id FROM [dbo].[Account] WHERE Id = @AccountId AND UserId = @UserId
                ), MonthlyTotals AS (
                    SELECT MONTH(m.MovementDate) AS MonthNumber,
                           SUM(CASE WHEN m.[Type] = 1 THEN m.Amount ELSE 0 END) AS Income,
                           SUM(CASE WHEN m.[Type] = 2 THEN m.Amount ELSE 0 END) AS Expense
                    FROM [dbo].[Movement] AS m
                    INNER JOIN SelectedAccount AS a ON a.Id = m.AccountId
                    WHERE m.[Type] IN (1, 2) AND m.MovementDate BETWEEN @StartDate AND @EndDate
                    GROUP BY MONTH(m.MovementDate)
                ), ReportMonths AS (
                    SELECT months.MonthNumber,
                           CAST(ISNULL(t.Income, 0) AS decimal(26, 2)) AS Income,
                           CAST(ISNULL(t.Expense, 0) AS decimal(26, 2)) AS Expense
                    FROM SelectedAccount
                    CROSS JOIN (VALUES (1), (2), (3), (4), (5), (6), (7), (8), (9), (10), (11), (12)) AS months(MonthNumber)
                    LEFT JOIN MonthlyTotals AS t ON t.MonthNumber = months.MonthNumber
                )
                SELECT MonthNumber, Income, Income - Expense AS Remainder, Expense,
                       CAST(Expense / NULLIF(Income, 0) AS float) AS ExpenseRatio,
                       CAST(SUM(Income - Expense) OVER (ORDER BY MonthNumber ROWS UNBOUNDED PRECEDING) AS decimal(28, 2)) AS AccumulatedBalance,
                       CAST(SUM(Expense) OVER (ORDER BY MonthNumber ROWS UNBOUNDED PRECEDING) AS decimal(28, 2)) AS AccumulatedExpense
                FROM ReportMonths
                ORDER BY MonthNumber;
            END;
            ');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP PROCEDURE [dbo].[GetMonthlyBalanceReport];");
}
