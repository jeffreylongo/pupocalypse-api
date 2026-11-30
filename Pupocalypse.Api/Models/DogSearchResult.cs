namespace Pupocalypse.Api.Models;

public sealed record DogSearchResult
{
    public required IReadOnlyList<Dog> Items { get; init; }
    public required int Total { get; init; }
    public required int Page { get; init; }
    public required int Limit { get; init; }
}
