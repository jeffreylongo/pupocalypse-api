
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pupocalypse.Api.Models;

namespace Pupocalypse.Api.Tests;

public sealed class HealthAndSearchTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public HealthAndSearchTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_returns_ok()
    {
        var response = await _client.GetAsync("/health");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("ok", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/dogs")]
    [InlineData("/dogs?postalCode=")]
    [InlineData("/dogs?postalCode=abc")]
    [InlineData("/dogs?postalCode=1234")]
    public async Task Search_without_valid_zip_returns_400(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("postalCode", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Search_with_zip_returns_mock_dogs()
    {
        var response = await _client.GetAsync("/dogs?postalCode=33701");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<DogSearchResult>(Json);
        Assert.NotNull(result);
        Assert.True(result!.Total >= 5);
        Assert.All(result.Items, dog =>
        {
            Assert.StartsWith("rg:", dog.Id, StringComparison.OrdinalIgnoreCase);
            Assert.False(string.IsNullOrWhiteSpace(dog.OrganizationName));
        });
        Assert.Contains(result.Items, d => d.Name == "Luna");
    }

    [Fact]
    public async Task Search_can_filter_by_breed_and_age()
    {
        var response = await _client.GetAsync("/dogs?postalCode=33701&breed=Beagle&age=Adult");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<DogSearchResult>(Json);
        Assert.NotNull(result);
        Assert.Equal(1, result!.Total);
        Assert.Equal("Otto", result.Items[0].Name);
    }

    [Fact]
    public async Task GetById_returns_dog()
    {
        var response = await _client.GetAsync("dogs/rg:1001");
        response.EnsureSuccessStatusCode();
        var dog = await response.Content.ReadFromJsonAsync<Dog>(Json);
        Assert.NotNull(dog);
        Assert.Equal("Luna", dog!.Name);
        Assert.Equal("Suncoast Paws Rescue", dog.OrganizationName);
        Assert.Equal("https://example.org/suncoast-paws", dog.OrganizationUrl);
    }

    [Fact]
    public async Task GetById_unknown_returns_404()
    {
        var response = await _client.GetAsync("/dogs/rg:does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cors_allows_pupocalypse_origin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/dogs?postalCode=33701");
        request.Headers.Add("Origin", "https://pupocalypse.org");
        request.Headers.Add("Access-Control-Request-Method", "GET");
        var response = await _client.SendAsync(request);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Contains("https://pupocalypse.org", values);
    }
}
