
using System.Text.Json;
using Pupocalypse.Api.Models;

namespace Pupocalypse.Api.Providers;

public static class RescueGroupsMapper
{
    public const string ProviderName = "RescueGroups";
    public const string IdPrefix = "rg:";

    public static string ToPublicId(string rescueGroupsId) =>
        rescueGroupsId.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase)
            ? $"rg:{rescueGroupsId[IdPrefix.Length..]}"
            : $"{IdPrefix}{rescueGroupsId}";

    public static string ToRescueGroupsId(string publicId)
    {
        publicId = publicId.Trim();
        return publicId.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase)
            ? publicId[IdPrefix.Length..]
            : publicId;
    }

    public static DogSearchResult MapSearch(JsonDocument document, int page, int limit)
    {
        var root = document.RootElement;
        var included = IndexIncluded(root);
        var items = new List<Dog>();

        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var element in data.EnumerateArray())
            {
                var dog = MapAnimal(element, included);
                if (dog is not null)
                {
                    items.Add(dog);
                }
            }
        }

        var total = items.Count;
        if (root.TryGetProperty("meta", out var meta) && meta.TryGetProperty("count", out var count) && count.TryGetInt32(out var parsed))
        {
            total = parsed;
        }

        return new DogSearchResult
        {
            Items = items,
            Total = total,
            Page = page,
            Limit = limit
        };
    }

    public static Dog? MapAnimalDocument(JsonDocument document)
    {
        var root = document.RootElement;
        if (!root.TryGetProperty("data", out var data) || data.ValueKind == JsonValueKind.Undefined || data.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var included = IndexIncluded(root);
        return MapAnimal(data, included);
    }

    public static Dog? MapAnimal(JsonElement animal, IReadOnlyDictionary<string, JsonElement> included)
    {
        if (animal.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!animal.TryGetProperty("id", out var idElement))
        {
            return null;
        }

        var id = idElement.GetString();
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var attrs = animal.TryGetProperty("attributes", out var attributes) ? attributes : default;

        string? orgName = null;
        string? orgUrl = null;
        string? orgEmail = null;
        string? orgPhone = null;
        if (TryRelatedId(animal, "orgs", out var orgId) && included.TryGetValue($"orgs:{orgId}", out var org))
        {
            var orgAttrs = org.TryGetProperty("attributes", out var oa) ? oa : default;
            orgName = ReadString(orgAttrs, "name");
            orgUrl = ReadString(orgAttrs, "url") ?? ReadString(orgAttrs, "facebookUrl") ?? ReadString(orgAttrs, "websiteUrl");
            orgEmail = ReadString(orgAttrs, "email");
            orgPhone = ReadString(orgAttrs, "phone");
        }

        var photos = ExtractPhotos(animal, included);

        var breed = ReadString(attrs, "breedPrimary") ?? ReadString(attrs, "breedPrimaryId");
        var breedSecondary = ReadString(attrs, "breedSecondary") ?? ReadString(attrs, "breedSecondaryId");
        var isMixedBreed = ReadBool(attrs, "breedMixed") ?? ReadBool(attrs, "isMixedBreed");

        var age = ReadString(attrs, "ageGroup")
                  ?? ReadString(attrs, "ageString")
                  ?? FormatAge(ReadDouble(attrs, "ageYears"), ReadDouble(attrs, "ageMonths"));

        var description = ReadString(attrs, "descriptionText")
                          ?? ReadString(attrs, "descriptionPlain")
                          ?? ReadString(attrs, "descriptionHtml");

        var adoptionUrl = ReadString(attrs, "adoptionUrl") ?? ReadString(attrs, "urlAdopt");
        var sourceUrl = ReadString(attrs, "url");

        return new Dog
        {
            Id = ToPublicId(id),
            Provider = ProviderName,
            Name = ReadString(attrs, "name") ?? "Dog",
            Species = "Dog",
            Breed = breed,
            BreedSecondary = breedSecondary,
            IsMixedBreed = isMixedBreed,
            Age = age,
            Sex = ReadString(attrs, "sex"),
            Size = ReadString(attrs, "sizeGroup") ?? ReadString(attrs, "sizeCurrent") ?? ReadString(attrs, "sizeUom"),
            Color = ReadString(attrs, "colorDetails") ?? ReadString(attrs, "color"),
            Description = description,
            Photos = photos,
            City = ReadString(attrs, "city") ?? ReadString(attrs, "locationCity"),
            State = ReadString(attrs, "state") ?? ReadString(attrs, "locationState"),
            PostalCode = ReadString(attrs, "postalcode") ?? ReadString(attrs, "postalCode") ?? ReadString(attrs, "locationPostalcode"),
            DistanceMiles = ReadDouble(attrs, "distance"),
            OrganizationName = orgName ?? "Unknown organization",
            OrganizationUrl = orgUrl,
            OrganizationEmail = orgEmail,
            OrganizationPhone = orgPhone,
            AdoptionUrl = adoptionUrl,
            SourceUrl = sourceUrl,
            Status = ReadString(attrs, "status") ?? "Available",
            UpdatedAt = ReadDate(attrs, "updatedDate") ?? ReadDate(attrs, "updatedAt")
        };
    }

    private static List<string> ExtractPhotos(JsonElement animal, IReadOnlyDictionary<string, JsonElement> included)
    {
        var photos = new List<string>();
        foreach (var pictureId in RelatedIds(animal, "pictures"))
        {
            if (!included.TryGetValue($"pictures:{pictureId}", out var picture))
            {
                continue;
            }

            var pictureAttrs = picture.TryGetProperty("attributes", out var pa) ? pa : default;
            var url = ReadNestedUrl(pictureAttrs, "large")
                      ?? ReadNestedUrl(pictureAttrs, "original")
                      ?? ReadNestedUrl(pictureAttrs, "small")
                      ?? ReadNestedUrl(pictureAttrs, "medium")
                      ?? ReadString(pictureAttrs, "url");
            if (!string.IsNullOrWhiteSpace(url))
            {
                photos.Add(url);
            }
        }
        return photos;
    }

    private static string? FormatAge(double? years, double? months)
    {
        if (years is > 0)
        {
            return years >= 7 ? "Senior" : years >= 2 ? "Adult" : years >= 1 ? "Young" : "Baby";
        }
        if (months is > 0)
        {
            return months >= 12 ? "Young" : "Baby";
        }
        return null;
    }

    private static Dictionary<string, JsonElement> IndexIncluded(JsonElement root)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("included", out var included) || included.ValueKind != JsonValueKind.Array)
        {
            return map;
        }

        foreach (var item in included.EnumerateArray())
        {
            var type = item.TryGetProperty("type", out var t) ? t.GetString() : null;
            var id = item.TryGetProperty("id", out var i) ? i.GetString() : null;
            if (type is not null && id is not null)
            {
                map[$"{type}:{id}"] = item;
            }
        }

        return map;
    }

    private static bool TryRelatedId(JsonElement animal, string rel, out string id)
    {
        id = RelatedIds(animal, rel).FirstOrDefault() ?? "";
        return !string.IsNullOrWhiteSpace(id);
    }

    private static IEnumerable<string> RelatedIds(JsonElement animal, string rel)
    {
        if (!animal.TryGetProperty("relationships", out var relationships) ||
            !relationships.TryGetProperty(rel, out var relObj) ||
            !relObj.TryGetProperty("data", out var data))
        {
            yield break;
        }

        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("id", out var oneId) && oneId.GetString() is { } single)
        {
            yield return single;
            yield break;
        }

        if (data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                if (item.TryGetProperty("id", out var idEl) && idEl.GetString() is { } value)
                {
                    yield return value;
                }
            }
        }
    }

    private static string? ReadString(JsonElement attrs, string name)
    {
        if (attrs.ValueKind != JsonValueKind.Object || !attrs.TryGetProperty(name, out var value))
        {
            return null;
        }

        var result = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };

        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static bool? ReadBool(JsonElement attrs, string name)
    {
        if (attrs.ValueKind != JsonValueKind.Object || !attrs.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.GetString(), out var parsed) => parsed,
            JsonValueKind.Number => value.TryGetInt32(out var num) && num != 0,
            _ => null
        };
    }

    private static double? ReadDouble(JsonElement attrs, string name)
    {
        if (attrs.ValueKind != JsonValueKind.Object || !attrs.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDouble(out var d) => d,
            JsonValueKind.String when double.TryParse(value.GetString(), out var parsed) => parsed,
            _ => null
        };
    }

    private static string? ReadNestedUrl(JsonElement attrs, string size)
    {
        if (attrs.ValueKind != JsonValueKind.Object || !attrs.TryGetProperty(size, out var node))
        {
            return null;
        }

        if (node.ValueKind == JsonValueKind.String)
        {
            var directUrl = node.GetString();
            return string.IsNullOrWhiteSpace(directUrl) ? null : directUrl;
        }

        if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty("url", out var urlElement))
        {
            var urlString = urlElement.GetString();
            return string.IsNullOrWhiteSpace(urlString) ? null : urlString;
        }

        return null;
    }

    private static DateTimeOffset? ReadDate(JsonElement attrs, string name)
    {
        var raw = ReadString(attrs, name);
        return DateTimeOffset.TryParse(raw, out var parsed) ? parsed : null;
    }
}
