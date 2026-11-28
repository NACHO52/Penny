using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Penny.Infrastructure.Data.Migrations;

[DbContext(typeof(PennyDbContext))]
[Migration("20261128000200_InitializeUserCategories")]
public sealed class InitializeUserCategories : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        const string procedure = """
            CREATE PROCEDURE [dbo].[InitializeUserCategories]
                @UserId nvarchar(450)
            AS
            BEGIN
                SET NOCOUNT ON;

                DECLARE @Defaults TABLE (
                    CategoryName nvarchar(256) NOT NULL,
                    SubcategoryName nvarchar(256) NOT NULL,
                    PRIMARY KEY NONCLUSTERED (CategoryName, SubcategoryName)
                );

                INSERT INTO @Defaults (CategoryName, SubcategoryName)
                VALUES
                    (N'Supermercado', N'Almacén'),
                    (N'Supermercado', N'Verdulería'),
                    (N'Supermercado', N'Carnicería'),
                    (N'Comidas fuera de casa', N'Delivery'),
                    (N'Comidas fuera de casa', N'Restaurantes'),
                    (N'Comidas fuera de casa', N'Bares'),
                    (N'Gastos Fijos', N'Luz'),
                    (N'Gastos Fijos', N'Gas'),
                    (N'Gastos Fijos', N'Agua'),
                    (N'Gastos Fijos', N'Internet'),
                    (N'Gastos Fijos', N'Cable'),
                    (N'Gastos Fijos', N'Celular'),
                    (N'Formación', N'Universidad'),
                    (N'Formación', N'Material escolar'),
                    (N'Formación', N'Libros'),
                    (N'Formación', N'Cursos'),
                    (N'Ocio', N'Vacaciones'),
                    (N'Ocio', N'Paseos'),
                    (N'Ocio', N'Espectáculos'),
                    (N'Ocio', N'Deporte'),
                    (N'Transporte', N'Bus/Tren/Subte'),
                    (N'Transporte', N'Taxi/Apps'),
                    (N'Transporte', N'Combustible'),
                    (N'Vivienda', N'Alquiler'),
                    (N'Vivienda', N'Expensas'),
                    (N'Vivienda', N'Muebles'),
                    (N'Vivienda', N'Electrodomésticos'),
                    (N'Vivienda', N'Reparaciones'),
                    (N'Salud', N'Obra Social'),
                    (N'Salud', N'Farmacia'),
                    (N'Salud', N'Consultas médicas'),
                    (N'Impuestos', N'Ingresos Brutos'),
                    (N'Impuestos', N'Ganancias'),
                    (N'Impuestos', N'Sellos de tarjeta'),
                    (N'Impuestos', N'Impuesto País'),
                    (N'Compras personales', N'Cuidado Personal'),
                    (N'Compras personales', N'Ropa');

                DECLARE @CreatedCategories TABLE (
                    Id int NOT NULL PRIMARY KEY,
                    [Name] nvarchar(256) NOT NULL
                );

                INSERT INTO [dbo].[Category] ([Name], UserId)
                OUTPUT inserted.Id, inserted.[Name] INTO @CreatedCategories (Id, [Name])
                SELECT DISTINCT CategoryName, @UserId
                FROM @Defaults;

                INSERT INTO [dbo].[Subcategory] (CategoryId, [Name])
                SELECT category.Id, seed.SubcategoryName
                FROM @Defaults AS seed
                INNER JOIN @CreatedCategories AS category ON category.[Name] = seed.CategoryName;
            END;
            """;

        // Keep CREATE PROCEDURE in its own batch, including in idempotent migration scripts.
        migrationBuilder.Sql($"EXEC(N'{procedure.Replace("'", "''")}');");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP PROCEDURE [dbo].[InitializeUserCategories];");
    }
}
