
using System.Text.Json;
using Pupocalypse.Api.Models;

namespace Pupocalypse.Api.Providers;

public sealed class MockDogProvider : IDogProvider
{
    public const string FixtureFileName = "mock-dogs.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IReadOnlyList<Dog> _dogs;

    public MockDogProvider(IReadOnlyList<Dog>? dogs = null)
    {
        _dogs = dogs ?? LoadEmbeddedOrFile();
    }

    public string SourceName => "Mock";

    public Task<DogSearchResult> SearchAsync(DogSearchFilters filters, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IEnumerable<Dog> query = _dogs;

        if (!string.IsNullOrWhiteSpace(filters.Breed))
        {
            query = query.Where(d => Contains(d.Breed, filters.Breed));
        }

        if (!string.IsNullOrWhiteSpace(filters.Age))
        {
            query = query.Where(d => EqualsIgnoreCase(d.Age, filters.Age));
        }

        if (!string.IsNullOrWhiteSpace(filters.Size))
        {
            query = query.Where(d => EqualsIgnoreCase(d.Size, filters.Size));
        }

        if (!string.IsNullOrWhiteSpace(filters.Sex))
        {
            query = query.Where(d => EqualsIgnoreCase(d.Sex, filters.Sex));
        }

        var matches = query.ToList();
        var page = Math.Max(filters.Page, 1);
        var limit = Math.Clamp(filters.Limit, 1, 50);
        var items = matches.Skip((page - 1) * limit).Take(limit).ToList();

        return Task.FromResult(new DogSearchResult
        {
            Items = items,
            Total = matches.Count,
            Page = page,
            Limit = limit
        });
    }

    public Task<Dog?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = NormalizeId(id);
        var dog = _dogs.FirstOrDefault(d =>
            string.Equals(d.Id, normalized, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(dog);
    }

    public static string NormalizeId(string id)
    {
        id = id.Trim();
        if (id.StartsWith("rg:", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("mock:", StringComparison.OrdinalIgnoreCase))
        {
            return id;
        }

        return $"rg:{id}";
    }

    private static bool Contains(string? value, string term) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static bool EqualsIgnoreCase(string? value, string term) =>
        string.Equals(value, term, StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<Dog> LoadEmbeddedOrFile()
    {
        var file = FindFixture(FixtureFileName);
        if (file is null)
        {
            throw new FileNotFoundException($"Mock fixture '{FixtureFileName}' was not found.");
        }

        var json = File.ReadAllText(file);
        var dogs = JsonSerializer.Deserialize<List<Dog>>(json, JsonOptions)
                   ?? throw new InvalidOperationException("Mock fixture was empty or invalid.");
        return dogs;
    }

    internal static string? FindFixture(string fileName)
    {
        var start = AppContext.BaseDirectory;
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Fixtures", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            candidate = Path.Combine(dir.FullName, "Pupocalypse.Api", "Fixtures", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
