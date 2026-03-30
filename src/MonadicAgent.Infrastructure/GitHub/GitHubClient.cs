using MonadicAgent.Core.Config;
using MonadicAgent.Core.Models;
using MonadicAgent.Core.Pipelines;
using MonadicSharp;
using MonadicSharp.Extensions;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace MonadicAgent.Infrastructure.GitHub;

public sealed class GitHubClient : IGitHubDataFetcher, IGitHubReleaseCreator
{
    private readonly HttpClient _http;
    private const string Owner = "Danny4897";

    public GitHubClient(AgentConfig config)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri("https://api.github.com/")
        };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MonadicAgent", "0.1.0"));
        _http.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        if (!string.IsNullOrWhiteSpace(config.GitHubToken))
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", config.GitHubToken);
    }

    public async Task<Result<IReadOnlyList<RepoStats>>> FetchRepoStatsAsync(
        AgentConfig config, CancellationToken ct)
    {
        var results = new List<RepoStats>();

        foreach (var repo in config.Repos)
        {
            var repoResult = await GetRepoAsync(repo, ct);
            repoResult.Match(
                onSuccess: r => results.Add(r),
                onFailure: _ => { }
            );
        }

        return Result<IReadOnlyList<RepoStats>>.Success(results);
    }

    public async Task<Result<RepoStats>> GetRepoAsync(string repo, CancellationToken ct)
    {
        return await Try.ExecuteAsync(async () =>
        {
            var response = await _http.GetAsync($"repos/{Owner}/{repo}", ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<GitHubRepoDto>(cancellationToken: ct)
                ?? throw new InvalidOperationException("Null response from GitHub");
        })
        .Map(dto =>
        {
            var lastRelease = dto.TagName ?? dto.DefaultBranch;
            return new RepoStats(
                Name: dto.Name,
                Stars: dto.StargazersCount,
                LastRelease: lastRelease,
                UpdatedAt: dto.UpdatedAt,
                CiPassing: true,
                GreenScore: 100
            );
        });
    }

    public async Task<Result<string>> CreateReleaseAsync(
        string repo, string tag, string body, CancellationToken ct)
    {
        return await Try.ExecuteAsync(async () =>
        {
            var payload = new { tag_name = tag, name = tag, body, draft = false, prerelease = false };
            var response = await _http.PostAsJsonAsync($"repos/{Owner}/{repo}/releases", payload, cancellationToken: ct);
            response.EnsureSuccessStatusCode();
            return tag;
        });
    }

    private sealed record GitHubRepoDto(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("stargazers_count")] int StargazersCount,
        [property: JsonPropertyName("updated_at")] DateTimeOffset UpdatedAt,
        [property: JsonPropertyName("default_branch")] string DefaultBranch,
        [property: JsonPropertyName("tag_name")] string? TagName = null
    );
}
