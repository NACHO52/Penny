namespace Penny.Api.Category;

public sealed record CategoryResponseDTO(
    int Id,
    string Name,
    int Color,
    IReadOnlyList<SubcategoryResponseDTO> Subcategories);
