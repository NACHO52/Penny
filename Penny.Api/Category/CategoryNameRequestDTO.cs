namespace Penny.Api.Category;

public sealed record CategoryNameRequestDTO(string? Name);

public sealed record CategoryRequestDTO(string? Name, int? Color);
