using MonadicAgent.Core.Config;
using MonadicAgent.Core.Models;
using MonadicAgent.Core.Pipelines;
using MonadicSharp;
using MonadicSharp.Extensions;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace MonadicAgent.Infrastructure.NuGet;

public sealed class NuGetClient : INuGetDataFetcher
{
    private readonly HttpClient _http;

    public NuGetClient()
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri("https://api.nuget.org/")
        };
        _http.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("MonadicAgent", "0.1.0"));
    }

    public async Task<Result<IReadOnlyList<NuGetStats>>> FetchPackageStatsAsync(
        AgentConfig config, CancellationToken ct)
    {
        var results = new List<NuGetStats>();

        foreach (var pkg in config.NuGetPackages)
        {
            var result = await GetPackageStatsAsync(pkg, ct);
            result.Match(
                onSuccess: s => results.Add(s),
                onFailure: _ => { }
            );
        }

        return Result<IReadOnlyList<NuGetStats>>.Success(results);
    }

    public async Task<Result<NuGetStats>> GetPackageStatsAsync(string packageId, CancellationToken ct)
    {
        return await Try.ExecuteAsync(async () =>
        {
            var response = await _http.GetAsync(
                $"v3/registration5-semver1/{packageId.ToLowerInvariant()}/index.json", ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<NuGetRegistrationDto>(cancellationToken: ct)
                ?? throw new InvalidOperationException("Null NuGet response");
        })
        .Map(dto =>
        {
            var latest = dto.Items?.LastOrDefault()?.Upper ?? "0.0.0";
            var downloads = dto.Items?.Sum(i => i.Count) ?? 0;
            return new NuGetStats(packageId, downloads, latest);
        });
    }

    private sealed record NuGetRegistrationDto(
        [property: JsonPropertyName("items")] List<NuGetPageDto>? Items
    );

    private sealed record NuGetPageDto(
        [property: JsonPropertyName("count")] long Count,
        [property: JsonPropertyName("upper")] string Upper
    );
}
