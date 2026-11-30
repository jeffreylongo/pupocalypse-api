namespace Pupocalypse.Api.Models;

public sealed record DogSearchFilters
{
    public required string PostalCode { get; init; }
    public int? DistanceMiles { get; init; }
    public string? Breed { get; init; }
    public string? Age { get; init; }
    public string? Size { get; init; }
    public string? Sex { get; init; }
    public int Page { get; init; } = 1;
    public int Limit { get; init; } = 20;
}
