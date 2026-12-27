
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Pupocalypse.Api.Models;

namespace Pupocalypse.Api.Providers;

public sealed class RescueGroupsDogProvider : IDogProvider
{
    public const string DefaultBaseUrl = "https://api.rescuegroups.org/v5/";
    public const string MissingKeyMessage =
        "RESCUEGROUPS_API_KEY is not set. Set it in the environment before starting in RescueGroups mode. For local development without a key, set DogProvider__Name=Mock.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly HttpClient _http;
    private readonly ILogger<RescueGroupsDogProvider> _logger;

    public RescueGroupsDogProvider(HttpClient http, ILogger<RescueGroupsDogProvider> logger)
    {
        _http = http;
        _logger = logger;
    }

    public string SourceName => RescueGroupsMapper.ProviderName;

    public static void EnsureApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(MissingKeyMessage);
        }
    }

    public async Task<DogSearchResult> SearchAsync(DogSearchFilters filters, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(filters.Page, 1);
        var limit = Math.Clamp(filters.Limit, 1, 50);
        var distance = Math.Clamp(filters.DistanceMiles ?? 25, 1, 500);

        var body = new Dictionary<string, object?>
        {
            ["data"] = new Dictionary<string, object?>
            {
                ["filters"] = BuildFilters(filters),
                ["filterRadius"] = new Dictionary<string, object?>
                {
                    ["miles"] = distance,
                    ["postalcode"] = filters.PostalCode.Trim()
                }
            }
        };

        // RescueGroups v5 requires fully-qualified sort fields (e.g. animals.distance).
        // Bare "distance" is rejected with "Invalid sort: distance" and surfaces as HTTP 500.
        // Omit fields[] so default animal attributes are returned; radius searches still
        // include a distance attribute on each animal.
        var path =
            $"public/animals/search/available/dogs/" +
            $"?limit={limit}&page={page}" +
            $"&sort=animals.distance" +
            $"&include=pictures,orgs";
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/vnd.api+json")
        };

        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return RescueGroupsMapper.MapSearch(document, page, limit);
    }

    public async Task<Dog?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var rgId = RescueGroupsMapper.ToRescueGroupsId(id);
        if (string.IsNullOrWhiteSpace(rgId))
        {
            return null;
        }

        var path = $"public/animals/{Uri.EscapeDataString(rgId)}?include=pictures,orgs";
        using var response = await _http.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccess(response, cancellationToken);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return RescueGroupsMapper.MapAnimalDocument(document);
    }

    private static List<object> BuildFilters(DogSearchFilters filters)
    {
        var list = new List<object>();
        AddFilter(list, "animals.breedPrimary", filters.Breed);
        AddFilter(list, "animals.ageGroup", filters.Age);
        AddFilter(list, "animals.sizeGroup", filters.Size);
        AddFilter(list, "animals.sex", filters.Sex);
        return list;
    }

    private static void AddFilter(List<object> list, string fieldName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        list.Add(new Dictionary<string, object>
        {
            ["fieldName"] = fieldName,
            ["operation"] = "equal",
            ["criteria"] = value.Trim()
        });
    }

    private async Task EnsureSuccess(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        _logger.LogError("RescueGroups request failed with {Status}: {Body}", (int)response.StatusCode, Trim(body));

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new HttpRequestException(
                "RescueGroups rate limit exceeded after retries (HTTP 429).",
                inner: null,
                statusCode: response.StatusCode);
        }

        throw new HttpRequestException(
            $"RescueGroups request failed with status {(int)response.StatusCode}.",
            inner: null,
            statusCode: response.StatusCode);
    }

    private static string Trim(string body) => body.Length <= 500 ? body : body[..500];
}

public static class RescueGroupsHttp
{
    public static void Configure(HttpClient client, string apiKey, string? baseUrl = null)
    {
        RescueGroupsDogProvider.EnsureApiKey(apiKey);
        client.BaseAddress = new Uri(baseUrl ?? RescueGroupsDogProvider.DefaultBaseUrl, UriKind.Absolute);
        client.DefaultRequestHeaders.Clear();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", apiKey);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.api+json"));
        client.Timeout = TimeSpan.FromSeconds(30);
    }
}
