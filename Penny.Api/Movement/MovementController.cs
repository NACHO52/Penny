using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Penny.Domain.Movement;
using Penny.Infrastructure.Data;

namespace Penny.Api.Movement;

[ApiController]
[Authorize]
[Route("movement")]
public sealed class MovementController : ControllerBase
{
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    private readonly PennyDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public MovementController(PennyDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpPost]
    public async Task<IActionResult> CreateMovement(
        MovementRequestDTO request,
        CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Unauthorized();
        }

        var validationError = await ValidateMovementAsync(request, userId, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var movement = MovementMapper.ToEntity(request);
        _db.Movements.Add(movement);
        await _db.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, MovementMapper.ToResponse(movement));
    }

    [HttpPut("{movementId:int}")]
    public async Task<IActionResult> UpdateMovement(
        int movementId, MovementRequestDTO request, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Unauthorized();
        }

        var movement = await _db.Movements.SingleOrDefaultAsync(
            movement => movement.Id == movementId && movement.AccountId == request.AccountId &&
                _db.Accounts.Any(account => account.Id == movement.AccountId && account.UserId == userId),
            cancellationToken);
        if (movement is null)
        {
            return NotFound(new { error = "Movement not found." });
        }

        var validationError = await ValidateMovementAsync(request, userId, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var updatedMovement = MovementMapper.ToEntity(request);
        updatedMovement.Id = movement.Id;
        updatedMovement.CreationDate = movement.CreationDate;
        var movementEntry = _db.Entry(movement);
        movementEntry.CurrentValues.SetValues(updatedMovement);
        movementEntry.State = EntityState.Modified;
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(MovementMapper.ToResponse(movement));
    }

    private async Task<IActionResult?> ValidateMovementAsync(
        MovementRequestDTO request, string userId, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Type) ||
            request.Amount <= 0 ||
            request.Amount > MaxAmount ||
            decimal.Round(request.Amount, 2) != request.Amount)
        {
            return BadRequest(new
            {
                error = "Enter a valid type and a positive amount with up to two decimal places."
            });
        }

        var ownsAccount = await _db.Accounts.AnyAsync(
            account => account.Id == request.AccountId && account.UserId == userId,
            cancellationToken);

        if (!ownsAccount)
        {
            return NotFound(new { error = "Account not found." });
        }

        if (request.Type == MovementType.Expense)
        {
            if (request.CategoryId is not int categoryId ||
                !await _db.Categories.AnyAsync(
                    category => category.Id == categoryId && category.UserId == userId, cancellationToken))
            {
                return BadRequest(new { code = "invalid_category", error = "Select a valid category." });
            }

            if (request.SubcategoryId is int subcategoryId &&
                !await _db.Subcategories.AnyAsync(
                    subcategory => subcategory.Id == subcategoryId && subcategory.CategoryId == categoryId,
                    cancellationToken))
            {
                return BadRequest(new { code = "invalid_subcategory", error = "Select a subcategory from the selected category." });
            }
        }

        return null;
    }

    [HttpGet]
    public async Task<IActionResult> GetMovements(
        [FromQuery] int accountId,
        CancellationToken cancellationToken,
        [FromQuery] int? page = null,
        [FromQuery] int pageSize = 25,
        [FromQuery] string sort = "date",
        [FromQuery] string direction = "desc",
        [FromQuery] int? categoryId = null,
        [FromQuery] int? subcategoryId = null,
        [FromQuery] DateOnly? dateFrom = null,
        [FromQuery] DateOnly? dateTo = null)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Unauthorized();
        }

        if (accountId <= 0)
        {
            return BadRequest(new { error = "Enter a valid account ID." });
        }

        var ownsAccount = await _db.Accounts.AnyAsync(
            account => account.Id == accountId && account.UserId == userId,
            cancellationToken);

        if (!ownsAccount)
        {
            return NotFound(new { error = "Account not found." });
        }

        var movements = _db.Movements.AsNoTracking().Where(movement => movement.AccountId == accountId);

        if (categoryId is <= 0 || subcategoryId is < 0 ||
            (subcategoryId.HasValue && !categoryId.HasValue) || dateFrom > dateTo)
        {
            return BadRequest(new { error = "Enter valid movement filters." });
        }

        if (categoryId is int categoryFilter)
        {
            movements = movements.Where(movement => movement.CategoryId == categoryFilter);
        }

        if (subcategoryId is 0)
        {
            movements = movements.Where(movement =>
                movement.Type == MovementType.Expense && movement.SubcategoryId == null);
        }
        else if (subcategoryId is int subcategoryFilter)
        {
            movements = movements.Where(movement => movement.SubcategoryId == subcategoryFilter);
        }

        if (dateFrom is DateOnly start)
        {
            var startDate = start.ToDateTime(TimeOnly.MinValue);
            movements = movements.Where(movement => movement.MovementDate >= startDate);
        }

        if (dateTo is DateOnly end && end < DateOnly.MaxValue)
        {
            var endExclusive = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
            movements = movements.Where(movement => movement.MovementDate < endExclusive);
        }

        if (page is not null)
        {
            if (page < 1 || pageSize is < 1 or > 100 ||
                sort is not ("category" or "subcategory" or "date" or "description" or "amount") ||
                direction is not ("asc" or "desc"))
            {
                return BadRequest(new { error = "Enter valid pagination and sorting parameters." });
            }

            var totalCount = await movements.CountAsync(cancellationToken);
            var lastPage = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            var currentPage = Math.Min(page.Value, lastPage);
            var descending = direction == "desc";
            var rows =
                from movement in movements
                join category in _db.Categories.Where(category => category.UserId == userId)
                    on movement.CategoryId equals (int?)category.Id into categories
                from category in categories.DefaultIfEmpty()
                join subcategory in _db.Subcategories on movement.SubcategoryId equals (int?)subcategory.Id into subcategories
                from subcategory in subcategories.DefaultIfEmpty()
                select new
                {
                    Movement = movement,
                    CategoryName = category == null ? null : category.Name,
                    SubcategoryName = category == null || subcategory == null
                        ? (movement.Type == MovementType.Expense && movement.SubcategoryId == null ? "Otra" : null)
                        : subcategory.Name
                };

            var ordered = sort switch
            {
                "category" => OrderBy(rows, row => row.CategoryName, descending),
                "subcategory" => OrderBy(rows, row => row.SubcategoryName, descending),
                "description" => OrderBy(rows, row => row.Movement.Description, descending),
                "amount" => OrderBy(rows, row => row.Movement.Type == MovementType.Income
                    ? row.Movement.Amount : -row.Movement.Amount, descending),
                _ => OrderBy(rows, row => row.Movement.MovementDate, descending)
            };

            var stableOrder = descending
                ? ordered.ThenByDescending(row => row.Movement.Id)
                : ordered.ThenBy(row => row.Movement.Id);
            var items = await stableOrder
                .Skip((currentPage - 1) * pageSize)
                .Take(pageSize)
                .Select(row => new
                {
                    Movement = new MovementResponseDTO(
                        row.Movement.Id,
                        row.Movement.AccountId,
                        row.Movement.Type,
                        DateOnly.FromDateTime(row.Movement.MovementDate),
                        row.Movement.CategoryId,
                        row.Movement.SubcategoryId,
                        row.Movement.Amount,
                        row.Movement.Description),
                    row.CategoryName,
                    row.SubcategoryName
                })
                .ToListAsync(cancellationToken);

            return Ok(new { items, page = currentPage, pageSize, totalCount });
        }

        var history = await movements.OrderByDescending(movement => movement.MovementDate)
            .ThenByDescending(movement => movement.Id)
            .Select(movement => new MovementResponseDTO(
                movement.Id,
                movement.AccountId,
                movement.Type,
                DateOnly.FromDateTime(movement.MovementDate),
                movement.CategoryId,
                movement.SubcategoryId,
                movement.Amount,
                movement.Description))
            .ToListAsync(cancellationToken);

        return Ok(history);
    }

    private static IOrderedQueryable<TRow> OrderBy<TRow, TKey>(
        IQueryable<TRow> rows, System.Linq.Expressions.Expression<Func<TRow, TKey>> key, bool descending) =>
        descending ? rows.OrderByDescending(key) : rows.OrderBy(key);
}
