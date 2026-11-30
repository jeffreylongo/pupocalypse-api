namespace Pupocalypse.Api.Options;

public sealed class DogProviderOptions
{
    public const string SectionName = "DogProvider";

    /// <summary>Mock or RescueGroups.</summary>
    public string Name { get; set; } = "RescueGroups";
}

public sealed class DogCacheOptions
{
    public const string SectionName = "DogCache";

    public int Minutes { get; set; } = 30;
}
