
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
        Assert.Equal("Young", dog.Age);
        Assert.Equal("Female", dog.Sex);
        Assert.Equal("Medium", dog.Size);
        Assert.Equal("Sarasota Herding Hounds", dog.OrganizationName);
        Assert.Equal("https://example.org/herding-hounds", dog.OrganizationUrl);
        Assert.Contains("maple-large.jpg", dog.Photos[0]);
        Assert.Equal("https://www.rescuegroups.org/animal/88776655", dog.SourceUrl);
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
    }

    [Theory]
    [InlineData("88776655", "rg:88776655")]
    [InlineData("rg:88776655", "rg:88776655")]
    public void Public_ids_are_normalized(string input, string expected)
    {
        Assert.Equal(expected, RescueGroupsMapper.ToPublicId(input));
        Assert.Equal("88776655", RescueGroupsMapper.ToRescueGroupsId(input));
    }

    private static string Fixture(string name)
    {
        var path = MockDogProvider.FindFixture(name);
        Assert.NotNull(path);
        return path!;
    }
}
