namespace Pupocalypse.Api.Models;

public sealed record Dog
{
    public required string Id { get; init; }
    public required string Provider { get; init; }
    public required string Name { get; init; }
    public string? Species { get; init; }
    public string? Breed { get; init; }
    public string? BreedSecondary { get; init; }
    public bool? IsMixedBreed { get; init; }
    public string? Age { get; init; }
    public string? Sex { get; init; }
    public string? Size { get; init; }
    public string? Color { get; init; }
    public string? Description { get; init; }
    public IReadOnlyList<string> Photos { get; init; } = [];
    public string? City { get; init; }
    public string? State { get; init; }
    public string? PostalCode { get; init; }
    public double? DistanceMiles { get; init; }
    public required string OrganizationName { get; init; }
    public string? OrganizationUrl { get; init; }
    public string? OrganizationEmail { get; init; }
    public string? OrganizationPhone { get; init; }
    public string? AdoptionUrl { get; init; }
    public string? SourceUrl { get; init; }
    public string? Status { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
}
