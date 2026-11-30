namespace Penny.Domain.Category;

public sealed class Category
{
    public const int ColorCount = 12;
    // Keep the default colors stable as the selectable palette grows.
    public const int DefaultColorCount = 10;

    public int Id { get; set; }
    public required string Name { get; set; }
    public required string UserId { get; set; }
    public int? Color { get; set; }

    public static int DefaultColor(int id) => (id - 1) % DefaultColorCount;
}
