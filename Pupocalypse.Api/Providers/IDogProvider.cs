using Pupocalypse.Api.Models;

namespace Pupocalypse.Api.Providers;

public interface IDogProvider
{
    string SourceName { get; }

    Task<DogSearchResult> SearchAsync(DogSearchFilters filters, CancellationToken cancellationToken = default);

    Task<Dog?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
}
