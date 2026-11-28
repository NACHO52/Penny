using Microsoft.EntityFrameworkCore;
using Penny.Domain.Category;
using Penny.Infrastructure.Data;
using CategoryEntity = Penny.Domain.Category.Category;

namespace Penny.Api.Account;

internal static class StarterCategories
{
    private static readonly (string Name, string[] Subcategories)[] Defaults =
    [
        ("Supermercado", ["Almacén", "Verdulería", "Carnicería"]),
        ("Comidas fuera de casa", ["Delivery", "Restaurantes", "Bares"]),
        ("Gastos Fijos", ["Luz", "Gas", "Agua", "Internet", "Cable", "Celular"]),
        ("Formación", ["Universidad", "Material escolar", "Libros", "Cursos"]),
        ("Ocio", ["Vacaciones", "Paseos", "Espectáculos", "Deporte"]),
        ("Transporte", ["Bus/Tren/Subte", "Taxi/Apps", "Combustible"]),
        ("Vivienda", ["Alquiler", "Expensas", "Muebles", "Electrodomésticos", "Reparaciones"]),
        ("Salud", ["Obra Social", "Farmacia", "Consultas médicas"]),
        ("Impuestos", ["Ingresos Brutos", "Ganancias", "Sellos de tarjeta", "Impuesto País"]),
        ("Compras personales", ["Cuidado Personal", "Ropa"])
    ];

    // The caller holds the user lock and owns the transaction.
    public static async Task AddMissingAsync(
        PennyDbContext db, string userId, CancellationToken cancellationToken)
    {
        var userCategories = db.Categories.Where(category => category.UserId == userId);
        var hasExistingCategories = await userCategories.AnyAsync(cancellationToken);
        var categories = new List<(CategoryEntity Category, string[] MissingSubcategories)>();

        foreach (var (name, subcategories) in Defaults)
        {
            var category = hasExistingCategories
                ? await userCategories
                    .Where(item => EF.Functions.Collate(item.Name.Trim(), AccountController.NameCollation) == name)
                    .OrderBy(item => item.Id)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;

            if (category is null)
            {
                category = new CategoryEntity { Name = name, UserId = userId };
                db.Categories.Add(category);
                categories.Add((category, subcategories));
                continue;
            }

            var missing = new List<string>();
            foreach (var subcategory in subcategories)
            {
                var exists = await db.Subcategories.AnyAsync(item => item.CategoryId == category.Id &&
                    EF.Functions.Collate(item.Name.Trim(), AccountController.NameCollation) == subcategory, cancellationToken);
                if (!exists)
                {
                    missing.Add(subcategory);
                }
            }
            categories.Add((category, missing.ToArray()));
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var (category, subcategories) in categories)
        {
            db.Subcategories.AddRange(subcategories.Select(name =>
                new Subcategory { CategoryId = category.Id, Name = name }));
        }
    }
}
