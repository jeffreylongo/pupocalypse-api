
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pupocalypse.Api.Http;
using Pupocalypse.Api.Models;
using Pupocalypse.Api.Options;
using Pupocalypse.Api.Providers;

namespace Pupocalypse.Api.Tests;

public sealed class CachingAndRetryTests
{
    [Fact]
    public async Task Cache_decorator_reuses_search_results()
    {
        var inner = new CountingProvider();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new CachingDogProvider(inner, cache, Microsoft.Extensions.Options.Options.Create(new DogCacheOptions { Minutes = 15 }));
        var filters = new DogSearchFilters { PostalCode = "33701", Page = 1, Limit = 20 };

        var first = await sut.SearchAsync(filters);
        var second = await sut.SearchAsync(filters);

        Assert.Equal(1, inner.SearchCalls);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task Cache_decorator_normalizes_postal_code_casing()
    {
        var inner = new CountingProvider();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new CachingDogProvider(inner, cache, Microsoft.Extensions.Options.Options.Create(new DogCacheOptions { Minutes = 15 }));

        await sut.SearchAsync(new DogSearchFilters { PostalCode = "33701", Page = 1, Limit = 20 });
        await sut.SearchAsync(new DogSearchFilters { PostalCode = " 33701 ", Page = 1, Limit = 20 });

        Assert.Equal(1, inner.SearchCalls);
    }

    [Fact]
    public async Task Cache_decorator_misses_on_different_filters()
    {
        var inner = new CountingProvider();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new CachingDogProvider(inner, cache, Microsoft.Extensions.Options.Options.Create(new DogCacheOptions { Minutes = 15 }));

        await sut.SearchAsync(new DogSearchFilters { PostalCode = "33701", Breed = "Beagle", Page = 1, Limit = 20 });
        await sut.SearchAsync(new DogSearchFilters { PostalCode = "33701", Breed = "Poodle", Page = 1, Limit = 20 });

        Assert.Equal(2, inner.SearchCalls);
    }

    [Fact]
    public async Task Retry_handler_retries_on_429_then_succeeds()
    {
        var attempts = 0;
        var handler = new RetryAfterHandler(
            NullLogger<RetryAfterHandler>.Instance,
            maxRetries: 3,
            baseDelay: TimeSpan.FromMilliseconds(1),
            delayOverride: (_, _, _) => Task.CompletedTask)
        {
            InnerHandler = new StubHandler(_ =>
            {
                attempts++;
                if (attempts < 3)
                {
                    var tooMany = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                    tooMany.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(1));
                    return tooMany;
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"ok":true}""", Encoding.UTF8, "application/json")
                };
            })
        };

        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var response = await client.GetAsync("public/animals/1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public void Missing_api_key_fails_with_clear_message()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => RescueGroupsDogProvider.EnsureApiKey(null));
        Assert.Contains("RESCUEGROUPS_API_KEY", ex.Message);
        Assert.Contains("DogProvider__Name=Mock", ex.Message);
    }

    [Fact]
    public void RescueGroups_mode_without_key_prevents_host_start()
    {
        using var factory = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ENVIRONMENT", "Production");
                builder.UseSetting("DogProvider:Name", "RescueGroups");
                builder.UseSetting("RESCUEGROUPS_API_KEY", "");
                builder.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["DogProvider:Name"] = "RescueGroups",
                        ["RESCUEGROUPS_API_KEY"] = ""
                    });
                });
            });

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        var message = Flatten(ex);
        Assert.Contains("RESCUEGROUPS_API_KEY", message);
    }

    private static string Flatten(Exception ex)
    {
        var parts = new List<string>();
        for (var current = ex; current is not null; current = current.InnerException)
        {
            parts.Add(current.Message);
        }

        return string.Join(" | ", parts);
    }

    private sealed class CountingProvider : IDogProvider
    {
        public int SearchCalls { get; private set; }
        public string SourceName => "Mock";

        public Task<DogSearchResult> SearchAsync(DogSearchFilters filters, CancellationToken cancellationToken = default)
        {
            SearchCalls++;
            return Task.FromResult(new DogSearchResult
            {
                Items = [],
                Total = 0,
                Page = filters.Page,
                Limit = filters.Limit
            });
        }

        public Task<Dog?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Dog?>(null);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_handler(request));
    }
}
