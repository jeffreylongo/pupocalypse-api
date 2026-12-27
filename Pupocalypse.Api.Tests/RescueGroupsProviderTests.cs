using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Pupocalypse.Api.Http;
using Pupocalypse.Api.Models;
using Pupocalypse.Api.Providers;

namespace Pupocalypse.Api.Tests;

public sealed class RescueGroupsProviderTests
{
    private const string TestApiKey = "test-api-key-12345";

    [Fact]
    public async Task SearchAsync_returns_dogs_from_response()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-search-response.json"));
        var provider = CreateProvider(json);

        var result = await provider.SearchAsync(new DogSearchFilters { PostalCode = "34231" });

        Assert.Equal(1, result.Total);
        Assert.Single(result.Items);
        var dog = result.Items[0];
        Assert.Equal("rg:88776655", dog.Id);
        Assert.Equal("RescueGroups", dog.Provider);
        Assert.Equal("Maple", dog.Name);
        Assert.Equal("Border Collie", dog.Breed);
        Assert.Equal("Australian Shepherd", dog.BreedSecondary);
        Assert.True(dog.IsMixedBreed);
        Assert.Equal("Sarasota Herding Hounds", dog.OrganizationName);
        Assert.Equal("info@herdingrescue.org", dog.OrganizationEmail);
        Assert.Equal("941-555-0199", dog.OrganizationPhone);
        Assert.Equal("https://example.org/herding-hounds/adopt/maple", dog.AdoptionUrl);
        Assert.Equal(5.2, dog.DistanceMiles);
        Assert.Contains("maple-large.jpg", dog.Photos[0]);
    }

    [Fact]
    public async Task SearchAsync_handles_empty_results()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-empty-response.json"));
        var provider = CreateProvider(json);

        var result = await provider.SearchAsync(new DogSearchFilters { PostalCode = "00000" });

        Assert.Equal(0, result.Total);
        Assert.Empty(result.Items);
        Assert.Equal(1, result.Page);
    }

    [Fact]
    public async Task SearchAsync_handles_minimal_animal_data()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-minimal-response.json"));
        var provider = CreateProvider(json);

        var result = await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" });

        Assert.Equal(1, result.Total);
        var dog = Assert.Single(result.Items);
        Assert.Equal("rg:99999", dog.Id);
        Assert.Equal("Buddy", dog.Name);
        Assert.Equal("Unknown organization", dog.OrganizationName);
        Assert.Null(dog.Breed);
        Assert.Null(dog.Age);
        Assert.Empty(dog.Photos);
        Assert.Equal("Available", dog.Status);
    }

    [Fact]
    public async Task SearchAsync_handles_animal_with_no_photos()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-no-photos-response.json"));
        var provider = CreateProvider(json);

        var result = await provider.SearchAsync(new DogSearchFilters { PostalCode = "32801" });

        var dog = Assert.Single(result.Items);
        Assert.Equal("Shadow", dog.Name);
        Assert.Empty(dog.Photos);
        Assert.Equal("Central Florida Rescue", dog.OrganizationName);
        Assert.Equal("https://facebook.com/cflrescue", dog.OrganizationUrl);
    }

    [Fact]
    public async Task SearchAsync_respects_pagination_meta_count()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-pagination-response.json"));
        var provider = CreateProvider(json);

        var result = await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701", Page = 2, Limit = 2 });

        Assert.Equal(150, result.Total);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(2, result.Page);
        Assert.Equal(2, result.Limit);
    }

    [Fact]
    public async Task SearchAsync_handles_mixed_breeds_with_distance()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-mixed-breeds-response.json"));
        var provider = CreateProvider(json);

        var result = await provider.SearchAsync(new DogSearchFilters { PostalCode = "33101" });

        var dog = Assert.Single(result.Items);
        Assert.Equal("Cooper", dog.Name);
        Assert.Equal("Labrador Retriever", dog.Breed);
        Assert.Equal("Poodle", dog.BreedSecondary);
        Assert.True(dog.IsMixedBreed);
        Assert.Equal(15.7, dog.DistanceMiles);
        Assert.Equal("South Florida Poodle Rescue", dog.OrganizationName);
        Assert.Equal("adopt@sfpoodlerescue.org", dog.OrganizationEmail);
        Assert.Equal("305-555-0123", dog.OrganizationPhone);
        Assert.Equal("https://example.org/adopt/cooper", dog.AdoptionUrl);
        Assert.Equal(2, dog.Photos.Count);
        Assert.Contains("cooper-large.jpg", dog.Photos[0]);
    }

    [Fact]
    public async Task SearchAsync_handles_null_and_empty_fields()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-null-fields-response.json"));
        var provider = CreateProvider(json);

        var result = await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" });

        var dog = Assert.Single(result.Items);
        Assert.Equal("Unknown Pup", dog.Name);
        Assert.Null(dog.Breed);
        Assert.Null(dog.BreedSecondary);
        Assert.Null(dog.Age);
        Assert.Null(dog.Sex);
        Assert.Null(dog.Size);
        Assert.Null(dog.Color);
        Assert.Null(dog.Description);
        Assert.Null(dog.City);
        Assert.Null(dog.DistanceMiles);
        Assert.Equal("Unknown organization", dog.OrganizationName);
        Assert.Equal("Available", dog.Status);
    }

    [Fact]
    public async Task SearchAsync_clamps_page_and_limit()
    {
        var requestPath = "";
        var provider = CreateProvider(
            File.ReadAllText(Fixture("rescuegroups-search-response.json")),
            req => requestPath = req.RequestUri?.PathAndQuery ?? "");

        await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701", Page = -5, Limit = 100 });

        Assert.Contains("page=1", requestPath);
        Assert.Contains("limit=50", requestPath);
    }

    [Fact]
    public async Task SearchAsync_uses_v5_qualified_distance_sort()
    {
        var requestPath = "";
        var provider = CreateProvider(
            File.ReadAllText(Fixture("rescuegroups-search-response.json")),
            req => requestPath = req.RequestUri?.PathAndQuery ?? "");

        await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" });

        Assert.Contains("sort=animals.distance", requestPath);
        Assert.DoesNotContain("sort=+distance", requestPath);
        Assert.Contains("include=pictures,orgs", requestPath);
    }

    [Fact]
    public async Task SearchAsync_clamps_distance()
    {
        var requestBody = "";
        var provider = CreateProvider(
            File.ReadAllText(Fixture("rescuegroups-search-response.json")),
            req =>
            {
                if (req.Content is not null)
                {
                    requestBody = req.Content.ReadAsStringAsync().Result;
                }
            });

        await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701", DistanceMiles = 1000 });

        Assert.Contains("\"miles\":500", requestBody);
    }

    [Fact]
    public async Task GetByIdAsync_returns_dog_from_response()
    {
        var json = File.ReadAllText(Fixture("rescuegroups-animal-response.json"));
        var provider = CreateProvider(json);

        var dog = await provider.GetByIdAsync("rg:88776655");

        Assert.NotNull(dog);
        Assert.Equal("rg:88776655", dog!.Id);
        Assert.Equal("Maple", dog.Name);
        Assert.Equal("Sarasota Herding Hounds", dog.OrganizationName);
    }

    [Fact]
    public async Task GetByIdAsync_returns_null_for_404()
    {
        var provider = CreateProvider("", statusCode: HttpStatusCode.NotFound);

        var dog = await provider.GetByIdAsync("rg:does-not-exist");

        Assert.Null(dog);
    }

    [Fact]
    public async Task GetByIdAsync_returns_null_for_invalid_id()
    {
        var provider = CreateProvider("");

        var dog = await provider.GetByIdAsync("");

        Assert.Null(dog);
    }

    [Fact]
    public async Task GetByIdAsync_strips_prefix_from_id()
    {
        var requestPath = "";
        var json = File.ReadAllText(Fixture("rescuegroups-animal-response.json"));
        var provider = CreateProvider(json, req => requestPath = req.RequestUri?.PathAndQuery ?? "");

        await provider.GetByIdAsync("rg:88776655");

        Assert.Contains("/animals/88776655", requestPath);
        Assert.DoesNotContain("rg:", requestPath);
    }

    [Fact]
    public async Task SearchAsync_throws_on_server_error()
    {
        var provider = CreateProvider("""{"error":"Internal Server Error"}""", statusCode: HttpStatusCode.InternalServerError);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" }));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
    }

    [Fact]
    public async Task SearchAsync_throws_on_401_unauthorized()
    {
        var provider = CreateProvider("""{"error":"Unauthorized"}""", statusCode: HttpStatusCode.Unauthorized);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" }));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
    }

    [Fact]
    public async Task SearchAsync_throws_on_429_after_retries_exhausted()
    {
        var attempts = 0;
        var handler = new RetryAfterHandler(
            NullLogger<RetryAfterHandler>.Instance,
            maxRetries: 2,
            baseDelay: TimeSpan.FromMilliseconds(1),
            delayOverride: (_, _, _) => Task.CompletedTask)
        {
            InnerHandler = new StubHandler(_ =>
            {
                attempts++;
                return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent("""{"error":"Rate limit exceeded"}""", Encoding.UTF8, "application/vnd.api+json")
                };
            })
        };

        using var client = new HttpClient(handler);
        RescueGroupsHttp.Configure(client, TestApiKey);
        var provider = new RescueGroupsDogProvider(client, NullLogger<RescueGroupsDogProvider>.Instance);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" }));

        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Contains("429", ex.Message);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task SearchAsync_includes_filters_in_request()
    {
        var requestBody = "";
        var provider = CreateProvider(
            File.ReadAllText(Fixture("rescuegroups-search-response.json")),
            req =>
            {
                if (req.Content is not null)
                {
                    requestBody = req.Content.ReadAsStringAsync().Result;
                }
            });

        await provider.SearchAsync(new DogSearchFilters
        {
            PostalCode = "33701",
            Breed = "Labrador",
            Age = "Adult",
            Size = "Large",
            Sex = "Female"
        });

        Assert.Contains("animals.breedPrimary", requestBody);
        Assert.Contains("Labrador", requestBody);
        Assert.Contains("animals.ageGroup", requestBody);
        Assert.Contains("Adult", requestBody);
        Assert.Contains("animals.sizeGroup", requestBody);
        Assert.Contains("Large", requestBody);
        Assert.Contains("animals.sex", requestBody);
        Assert.Contains("Female", requestBody);
    }

    [Fact]
    public async Task SearchAsync_omits_empty_filters()
    {
        var requestBody = "";
        var provider = CreateProvider(
            File.ReadAllText(Fixture("rescuegroups-search-response.json")),
            req =>
            {
                if (req.Content is not null)
                {
                    requestBody = req.Content.ReadAsStringAsync().Result;
                }
            });

        await provider.SearchAsync(new DogSearchFilters
        {
            PostalCode = "33701",
            Breed = "",
            Age = null,
            Size = "   ",
            Sex = null
        });

        Assert.DoesNotContain("animals.breedPrimary", requestBody);
        Assert.DoesNotContain("animals.ageGroup", requestBody);
        Assert.DoesNotContain("animals.sizeGroup", requestBody);
        Assert.DoesNotContain("animals.sex", requestBody);
    }

    [Fact]
    public void Configure_sets_authorization_header_without_bearer()
    {
        using var client = new HttpClient();
        RescueGroupsHttp.Configure(client, TestApiKey);

        Assert.True(client.DefaultRequestHeaders.TryGetValues("Authorization", out var values));
        var authValue = Assert.Single(values);
        Assert.Equal(TestApiKey, authValue);
        Assert.DoesNotContain("Bearer", authValue);
    }

    [Fact]
    public void Configure_sets_base_address()
    {
        using var client = new HttpClient();
        RescueGroupsHttp.Configure(client, TestApiKey);

        Assert.Equal("https://api.rescuegroups.org/v5/", client.BaseAddress?.ToString());
    }

    [Fact]
    public void Configure_allows_custom_base_url()
    {
        using var client = new HttpClient();
        RescueGroupsHttp.Configure(client, TestApiKey, "https://custom.api.test/v1/");

        Assert.Equal("https://custom.api.test/v1/", client.BaseAddress?.ToString());
    }

    [Fact]
    public async Task SearchAsync_handles_timeout()
    {
        var handler = new StubHandler(_ => throw new TaskCanceledException("Timeout", new TimeoutException()));
        using var client = new HttpClient(handler);
        RescueGroupsHttp.Configure(client, TestApiKey);
        var provider = new RescueGroupsDogProvider(client, NullLogger<RescueGroupsDogProvider>.Instance);

        await Assert.ThrowsAsync<TaskCanceledException>(
            () => provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" }));
    }

    [Fact]
    public async Task SearchAsync_throws_on_malformed_json()
    {
        var provider = CreateProvider("not valid json at all {{{", statusCode: HttpStatusCode.OK);

        var ex = await Assert.ThrowsAnyAsync<JsonException>(
            () => provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" }));
        Assert.NotNull(ex);
    }

    [Fact]
    public async Task GetByIdAsync_throws_on_server_error()
    {
        var provider = CreateProvider("""{"error":"Service unavailable"}""", statusCode: HttpStatusCode.ServiceUnavailable);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.GetByIdAsync("rg:12345"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.StatusCode);
    }

    [Fact]
    public async Task SearchAsync_sends_correct_content_type()
    {
        var contentType = "";
        var provider = CreateProvider(
            File.ReadAllText(Fixture("rescuegroups-search-response.json")),
            req => contentType = req.Content?.Headers.ContentType?.MediaType ?? "");

        await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701" });

        Assert.Equal("application/vnd.api+json", contentType);
    }

    [Fact]
    public async Task SearchAsync_includes_distance_in_request()
    {
        var requestBody = "";
        var provider = CreateProvider(
            File.ReadAllText(Fixture("rescuegroups-search-response.json")),
            req =>
            {
                if (req.Content is not null)
                {
                    requestBody = req.Content.ReadAsStringAsync().Result;
                }
            });

        await provider.SearchAsync(new DogSearchFilters { PostalCode = "33701", DistanceMiles = 50 });

        Assert.Contains("\"miles\":50", requestBody);
        Assert.Contains("\"postalcode\":\"33701\"", requestBody);
    }

    private static RescueGroupsDogProvider CreateProvider(
        string responseJson,
        Action<HttpRequestMessage>? captureRequest = null,
        HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var handler = new StubHandler(request =>
        {
            captureRequest?.Invoke(request);
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/vnd.api+json")
            };
        });

        var client = new HttpClient(handler);
        RescueGroupsHttp.Configure(client, TestApiKey);
        return new RescueGroupsDogProvider(client, NullLogger<RescueGroupsDogProvider>.Instance);
    }

    private static string Fixture(string name)
    {
        var path = MockDogProvider.FindFixture(name);
        Assert.NotNull(path);
        return path!;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_handler(request));
    }
}
