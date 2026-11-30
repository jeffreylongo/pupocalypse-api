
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
        var key = $"search:{SourceName}:{filters.PostalCode}:{filters.DistanceMiles}:{filters.Breed}:{filters.Age}:{filters.Size}:{filters.Sex}:{filters.Page}:{filters.Limit}";
        return _cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _ttl;
            return _inner.SearchAsync(filters, cancellationToken);
        })!;
    }

    public Task<Dog?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var key = $"dog:{SourceName}:{id}";
        return _cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _ttl;
            return _inner.GetByIdAsync(id, cancellationToken);
        })!;
    }
}
