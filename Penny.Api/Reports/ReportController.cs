using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Penny.Api.Movement;
using Penny.Domain.Movement;
using Penny.Infrastructure.Data;
using Penny.Infrastructure.Reports;

namespace Penny.Api.Reports;

[ApiController]
[Authorize]
[Route("report")]
public sealed class ReportController(PennyDbContext db, UserManager<IdentityUser> userManager) : ControllerBase
{
    [HttpGet("monthly-expenses")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetMonthlyExpenses(
        [FromQuery] int accountId,
        [FromQuery] int year,
        CancellationToken cancellationToken)
    {
        var userId = userManager.GetUserId(User);
        if (userId is null)
        {
            return Unauthorized();
        }

        if (accountId <= 0 || year is < 1 or > 9999)
        {
            return BadRequest(new { error = "Enter a valid account ID and year." });
        }

        var report = await db.GetMonthlyExpenseReportAsync(userId, accountId, year, cancellationToken);
        if (report is null)
        {
            return NotFound(new { error = "Account not found." });
        }

        return Ok(new
        {
            report.FirstYear,
            report.LastYear,
            Rows = report.Rows.Select(row => new
            {
                row.RowKind,
                row.CategoryId,
                row.SubcategoryId,
                row.Name,
                MonthlyAmounts = row.MonthlyAmounts.Select(FormatAmount),
                AnnualTotal = FormatAmount(row.AnnualTotal),
                row.AnnualShare
            })
        });
    }

    [HttpGet("monthly-movements")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetMonthlyMovements(
        [FromQuery] int accountId,
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken cancellationToken)
    {
        var userId = userManager.GetUserId(User);
        if (userId is null) return Unauthorized();
        if (accountId <= 0 || year is < 1 or > 9999 || month is < 1 or > 12)
            return BadRequest(new { error = "Enter a valid account ID, year and month." });

        var accounts = db.Accounts.Where(account => account.Id == accountId && account.UserId == userId);
        if (!await accounts.AnyAsync(cancellationToken))
            return NotFound(new { error = "Account not found." });

        var firstDay = new DateTime(year, month, 1);
        var movements = db.Movements.Where(movement =>
            movement.AccountId == accountId && movement.MovementDate >= firstDay &&
            accounts.Any(account => account.Id == movement.AccountId));
        if (year != 9999 || month != 12)
        {
            var nextMonth = firstDay.AddMonths(1);
            movements = movements.Where(movement => movement.MovementDate < nextMonth);
        }

        var items = await (
            from movement in movements
            orderby movement.MovementDate descending, movement.Id descending
            select new
            {
                Movement = new MovementResponseDTO(
                    movement.Id, movement.AccountId, movement.Type,
                    DateOnly.FromDateTime(movement.MovementDate), movement.CategoryId,
                    movement.SubcategoryId, movement.Amount, movement.Description),
                CategoryName = db.Categories
                    .Where(category => category.Id == movement.CategoryId && category.UserId == userId)
                    .Select(category => category.Name).FirstOrDefault(),
                SubcategoryName = db.Subcategories
                    .Where(subcategory => subcategory.Id == movement.SubcategoryId &&
                        subcategory.CategoryId == movement.CategoryId &&
                        db.Categories.Any(category => category.Id == subcategory.CategoryId && category.UserId == userId))
                    .Select(subcategory => subcategory.Name).FirstOrDefault()
            }).ToListAsync(cancellationToken);

        var incomeTotal = items.Where(item => item.Movement.Type == MovementType.Income)
            .Sum(item => item.Movement.Amount);
        var expenses = items.Where(item => item.Movement.Type == MovementType.Expense)
            .Select(item => (decimal?)item.Movement.Amount);
        var maximum = expenses.Max();
        var minimum = expenses.Min();

        return Ok(new
        {
            Items = items,
            IncomeTotal = FormatAmount(incomeTotal),
            MaximumExpense = maximum.HasValue ? FormatAmount(maximum.Value) : null,
            MinimumExpense = minimum.HasValue ? FormatAmount(minimum.Value) : null
        });
    }

    private static string FormatAmount(decimal amount) =>
        amount.ToString("F2", CultureInfo.InvariantCulture);
}
