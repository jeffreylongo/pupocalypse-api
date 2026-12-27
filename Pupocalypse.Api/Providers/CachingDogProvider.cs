
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Pupocalypse.Api.Models;
using Pupocalypse.Api.Options;

namespace Pupocalypse.Api.Providers;

public sealed class CachingDogProvider : IDogProvider
{
    private readonly IDogProvider _inner;
    private readonly IMemoryCache _cache;
    private readonly TimeSpan _ttl;

    public CachingDogProvider(IDogProvider inner, IMemoryCache cache, IOptions<DogCacheOptions> options)
    {
        _inner = inner;
        _cache = cache;
        var minutes = Math.Clamp(options.Value.Minutes, 15, 60);
        _ttl = TimeSpan.FromMinutes(minutes);
    }

    public string SourceName => _inner.SourceName;

    public Task<DogSearchResult> SearchAsync(DogSearchFilters filters, CancellationToken cancellationToken = default)
    {
        var key =
            $"search:{SourceName}:" +
            $"{Normalize(filters.PostalCode)}:" +
            $"{filters.DistanceMiles}:" +
            $"{Normalize(filters.Breed)}:" +
            $"{Normalize(filters.Age)}:" +
            $"{Normalize(filters.Size)}:" +
            $"{Normalize(filters.Sex)}:" +
            $"{Math.Max(filters.Page, 1)}:" +
            $"{Math.Clamp(filters.Limit, 1, 50)}";

        return _cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _ttl;
            return _inner.SearchAsync(filters, cancellationToken);
        })!;
    }

    public Task<Dog?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var key = $"dog:{SourceName}:{Normalize(id)}";
        return _cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _ttl;
            return _inner.GetByIdAsync(id, cancellationToken);
        })!;
    }

    private static string Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToUpperInvariant();
}
