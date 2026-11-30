using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Penny.Infrastructure.Data.Migrations;

[DbContext(typeof(PennyDbContext))]
[Migration("20261129000100_AddCategoryColor")]
public sealed class AddCategoryColor : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Color", table: "Category", type: "int", nullable: true);
        migrationBuilder.Sql("EXEC(N'UPDATE dbo.Category SET Color = (Id - 1) % 10;');");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Color", table: "Category");
    }
}
