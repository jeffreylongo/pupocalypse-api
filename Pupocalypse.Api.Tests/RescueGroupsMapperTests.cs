
using System.Text.Json;
using Pupocalypse.Api.Providers;

namespace Pupocalypse.Api.Tests;

public sealed class RescueGroupsMapperTests
{
    [Fact]
    public void MapSearch_uses_recorded_fixture_and_rg_ids()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-search-response.json")));
        var result = RescueGroupsMapper.MapSearch(document, page: 1, limit: 20);

        Assert.Equal(1, result.Total);
        var dog = Assert.Single(result.Items);
        Assert.Equal("rg:88776655", dog.Id);
        Assert.Equal("RescueGroups", dog.Provider);
        Assert.Equal("Maple", dog.Name);
        Assert.Equal("Border Collie", dog.Breed);
        Assert.Equal("Australian Shepherd", dog.BreedSecondary);
        Assert.True(dog.IsMixedBreed);
        Assert.Equal("Young", dog.Age);
        Assert.Equal("Female", dog.Sex);
        Assert.Equal("Medium", dog.Size);
        Assert.Equal("Sarasota Herding Hounds", dog.OrganizationName);
        Assert.Equal("https://example.org/herding-hounds", dog.OrganizationUrl);
        Assert.Equal("info@herdingrescue.org", dog.OrganizationEmail);
        Assert.Equal("941-555-0199", dog.OrganizationPhone);
        Assert.Contains("maple-large.jpg", dog.Photos[0]);
        Assert.Equal("https://www.rescuegroups.org/animal/88776655", dog.SourceUrl);
        Assert.Equal("https://example.org/herding-hounds/adopt/maple", dog.AdoptionUrl);
        Assert.Equal(5.2, dog.DistanceMiles);
    }

    [Fact]
    public void MapAnimal_uses_recorded_detail_fixture()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-animal-response.json")));
        var dog = RescueGroupsMapper.MapAnimalDocument(document);
        Assert.NotNull(dog);
        Assert.Equal("rg:88776655", dog!.Id);
        Assert.Equal("Maple", dog.Name);
        Assert.Equal("Sarasota Herding Hounds", dog.OrganizationName);
        Assert.Equal("info@herdingrescue.org", dog.OrganizationEmail);
        Assert.Equal("https://example.org/herding-hounds/adopt/maple", dog.AdoptionUrl);
    }

    [Fact]
    public void MapSearch_handles_empty_data_array()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-empty-response.json")));
        var result = RescueGroupsMapper.MapSearch(document, page: 1, limit: 20);

        Assert.Equal(0, result.Total);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void MapSearch_handles_minimal_animal()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-minimal-response.json")));
        var result = RescueGroupsMapper.MapSearch(document, page: 1, limit: 20);

        var dog = Assert.Single(result.Items);
        Assert.Equal("rg:99999", dog.Id);
        Assert.Equal("Buddy", dog.Name);
        Assert.Equal("Dog", dog.Species);
        Assert.Null(dog.Breed);
        Assert.Null(dog.Age);
        Assert.Equal("Unknown organization", dog.OrganizationName);
        Assert.Equal("Available", dog.Status);
    }

    [Fact]
    public void MapSearch_handles_single_org_relationship()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-no-photos-response.json")));
        var result = RescueGroupsMapper.MapSearch(document, page: 1, limit: 20);

        var dog = Assert.Single(result.Items);
        Assert.Equal("Central Florida Rescue", dog.OrganizationName);
        Assert.Equal("https://facebook.com/cflrescue", dog.OrganizationUrl);
    }

    [Fact]
    public void MapSearch_handles_mixed_photo_formats()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-mixed-breeds-response.json")));
        var result = RescueGroupsMapper.MapSearch(document, page: 1, limit: 20);

        var dog = Assert.Single(result.Items);
        Assert.Equal(2, dog.Photos.Count);
        Assert.Contains("cooper-large.jpg", dog.Photos[0]);
        Assert.Contains("cooper-2-small.jpg", dog.Photos[1]);
    }

    [Fact]
    public void MapSearch_uses_fallback_description()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-mixed-breeds-response.json")));
        var result = RescueGroupsMapper.MapSearch(document, page: 1, limit: 20);

        var dog = Assert.Single(result.Items);
        Assert.Equal("Cooper is a lovable labradoodle mix.", dog.Description);
    }

    [Fact]
    public void MapSearch_handles_null_and_empty_attributes()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Fixture("rescuegroups-null-fields-response.json")));
        var result = RescueGroupsMapper.MapSearch(document, page: 1, limit: 20);

        var dog = Assert.Single(result.Items);
        Assert.Equal("Unknown Pup", dog.Name);
        Assert.Null(dog.Breed);
        Assert.Null(dog.Color);
        Assert.Null(dog.Description);
        Assert.Equal("Available", dog.Status);
    }

    [Fact]
    public void MapAnimalDocument_returns_null_for_missing_data()
    {
        using var document = JsonDocument.Parse("""{"meta":{}}""");
        var dog = RescueGroupsMapper.MapAnimalDocument(document);
        Assert.Null(dog);
    }

    [Fact]
    public void MapAnimalDocument_returns_null_for_null_data()
    {
        using var document = JsonDocument.Parse("""{"data":null}""");
        var dog = RescueGroupsMapper.MapAnimalDocument(document);
        Assert.Null(dog);
    }

    [Theory]
    [InlineData("88776655", "rg:88776655")]
    [InlineData("rg:88776655", "rg:88776655")]
    [InlineData("RG:88776655", "rg:88776655")]
    public void Public_ids_are_normalized(string input, string expected)
    {
        Assert.Equal(expected, RescueGroupsMapper.ToPublicId(input));
        Assert.Equal("88776655", RescueGroupsMapper.ToRescueGroupsId(input));
    }

    [Theory]
    [InlineData("  88776655  ", "88776655")]
    [InlineData("  rg:88776655  ", "88776655")]
    public void ToRescueGroupsId_trims_whitespace(string input, string expected)
    {
        Assert.Equal(expected, RescueGroupsMapper.ToRescueGroupsId(input));
    }

    private static string Fixture(string name)
    {
        var path = MockDogProvider.FindFixture(name);
        Assert.NotNull(path);
        return path!;
    }
}
