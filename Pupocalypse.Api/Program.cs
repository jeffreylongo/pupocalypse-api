
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Pupocalypse.Api;
using Pupocalypse.Api.Http;
using Pupocalypse.Api.Models;
using Pupocalypse.Api.Options;
using Pupocalypse.Api.Providers;

var builder = WebApplication.CreateBuilder(args);

if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PORT")))
{
    var port = Environment.GetEnvironmentVariable("PORT");
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.Configure<DogProviderOptions>(builder.Configuration.GetSection(DogProviderOptions.SectionName));
builder.Services.Configure<DogCacheOptions>(builder.Configuration.GetSection(DogCacheOptions.SectionName));
builder.Services.AddMemoryCache();
builder.Services.AddCors(CorsOrigins.Configure);

var providerName = builder.Configuration[$"{DogProviderOptions.SectionName}:Name"];
if (string.IsNullOrWhiteSpace(providerName))
{
    providerName = builder.Environment.IsDevelopment() ? "Mock" : "RescueGroups";
}

if (providerName.Equals("Mock", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IDogProvider>(sp =>
    {
        var inner = new MockDogProvider();
        return new CachingDogProvider(inner, sp.GetRequiredService<IMemoryCache>(), sp.GetRequiredService<IOptions<DogCacheOptions>>());
    });
}
else if (providerName.Equals("RescueGroups", StringComparison.OrdinalIgnoreCase))
{
    var apiKey = builder.Configuration["RESCUEGROUPS_API_KEY"] ?? builder.Configuration["RescueGroups:ApiKey"];
    RescueGroupsDogProvider.EnsureApiKey(apiKey);

    builder.Services.AddTransient<RetryAfterHandler>();
    builder.Services.AddHttpClient<RescueGroupsDogProvider>((_, client) =>
        {
            RescueGroupsHttp.Configure(client, apiKey!);
        })
        .AddHttpMessageHandler<RetryAfterHandler>();

    builder.Services.AddTransient<IDogProvider>(sp =>
    {
        var inner = sp.GetRequiredService<RescueGroupsDogProvider>();
        return new CachingDogProvider(inner, sp.GetRequiredService<IMemoryCache>(), sp.GetRequiredService<IOptions<DogCacheOptions>>());
    });
}
else
{
    throw new InvalidOperationException($"Unknown dog provider '{providerName}'. Use Mock or RescueGroups.");
}

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseCors(CorsOrigins.PolicyName);
app.UseExceptionHandler();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/dogs", async (
    [FromQuery] string? postalCode,
    [FromQuery] int? distance,
    [FromQuery] string? breed,
    [FromQuery] string? age,
    [FromQuery] string? size,
    [FromQuery] string? sex,
    [FromQuery] int? page,
    [FromQuery] int? limit,
    IDogProvider dogs,
    CancellationToken cancellationToken) =>
{
    if (!PostalCodes.IsValid(postalCode))
    {
        return Results.BadRequest(new
        {
            error = "postalCode is required and must be a US ZIP (12345 or 12345-6789) or Canadian postal code."
        });
    }

    var result = await dogs.SearchAsync(new DogSearchFilters
    {
        PostalCode = postalCode!.Trim(),
        DistanceMiles = distance,
        Breed = breed,
        Age = age,
        Size = size,
        Sex = sex,
        Page = page ?? 1,
        Limit = limit ?? 20
    }, cancellationToken);

    return Results.Ok(result);
});

app.MapGet("/dogs/{id}", async (string id, IDogProvider dogs, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(id))
    {
        return Results.BadRequest(new { error = "id is required." });
    }

    var dog = await dogs.GetByIdAsync(id, cancellationToken);
    return dog is null ? Results.NotFound() : Results.Ok(dog);
});

app.Run();

public partial class Program;
