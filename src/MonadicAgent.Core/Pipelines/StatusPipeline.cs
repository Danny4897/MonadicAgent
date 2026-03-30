using MonadicAgent.Core.Config;
using MonadicAgent.Core.Models;
using MonadicSharp;
using MonadicSharp.Extensions;

namespace MonadicAgent.Core.Pipelines;

public interface IGitHubDataFetcher
{
    Task<Result<IReadOnlyList<RepoStats>>> FetchRepoStatsAsync(AgentConfig config, CancellationToken ct);
}

public interface INuGetDataFetcher
{
    Task<Result<IReadOnlyList<NuGetStats>>> FetchPackageStatsAsync(AgentConfig config, CancellationToken ct);
}

public interface IForgeAnalyzer
{
    Task<Result<IReadOnlyList<GreenScoreSummary>>> AnalyzeAsync(IReadOnlyList<RepoStats> repos, CancellationToken ct);
}

public sealed class StatusPipeline
{
    private readonly IGitHubDataFetcher _github;
    private readonly INuGetDataFetcher _nuget;
    private readonly IForgeAnalyzer _forge;

    public StatusPipeline(
        IGitHubDataFetcher github,
        INuGetDataFetcher nuget,
        IForgeAnalyzer forge)
    {
        _github = github;
        _nuget = nuget;
        _forge = forge;
    }

    public async Task<Result<StatusReport>> RunAsync(AgentConfig config, CancellationToken ct = default)
    {
        if (!config.HasGitHubToken)
            return Result<StatusReport>.Success(BuildMockReport());

        var validationResult = ValidateConfig(config);
        if (validationResult.IsFailure)
            return Result<StatusReport>.Failure(validationResult.Error);

        var reposResult = await _github.FetchRepoStatsAsync(validationResult.Value, ct);
        if (reposResult.IsFailure)
            return Result<StatusReport>.Failure(reposResult.Error);

        var nugetResult = await _nuget.FetchPackageStatsAsync(config, ct);
        if (nugetResult.IsFailure)
            return Result<StatusReport>.Failure(nugetResult.Error);

        var scoresResult = await _forge.AnalyzeAsync(reposResult.Value, ct);
        if (scoresResult.IsFailure)
            return Result<StatusReport>.Failure(scoresResult.Error);

        return Result<StatusReport>.Success(
            BuildStatusReport(reposResult.Value, nugetResult.Value, scoresResult.Value));
    }

    private static Result<AgentConfig> ValidateConfig(AgentConfig config)
    {
        if (config.Repos.Count == 0)
            return Result<AgentConfig>.Failure("No repos configured");
        return Result<AgentConfig>.Success(config);
    }

    private static StatusReport BuildStatusReport(
        IReadOnlyList<RepoStats> repos,
        IReadOnlyList<NuGetStats> nuget,
        IReadOnlyList<GreenScoreSummary> scores)
    {
        var reposWithScores = repos.Select(r =>
        {
            var score = scores.FirstOrDefault(s => s.RepoName == r.Name);
            return r with { GreenScore = score?.Score ?? 100 };
        }).ToList();

        int avgScore = reposWithScores.Count > 0
            ? (int)reposWithScores.Average(r => r.GreenScore)
            : 100;

        return new StatusReport(
            GeneratedAt: DateTimeOffset.UtcNow,
            Repos: reposWithScores,
            NuGetPackages: nuget,
            AverageGreenScore: avgScore,
            AllCiPassing: reposWithScores.All(r => r.CiPassing),
            McpOnline: true
        );
    }

    public static StatusReport BuildMockReport()
    {
        var repos = new List<RepoStats>
        {
            new("MonadicSharp",       42, "v1.4.0", DateTimeOffset.UtcNow.AddDays(-5),  true, 95),
            new("MonadicLeaf",        18, "v0.3.0", DateTimeOffset.UtcNow.AddDays(-15), true, 88),
            new("monadic-sharp-mcp",   7, "v0.2.0", DateTimeOffset.UtcNow.AddDays(-30), true, 91),
            new("MonadicSharp-OpenCode", 3, "v0.1.0", DateTimeOffset.UtcNow.AddDays(-45), true, 87),
        };

        var nuget = new List<NuGetStats>
        {
            new("MonadicSharp",  1234, "1.4.0"),
            new("MonadicForge",   456, "0.3.0"),
        };

        return new StatusReport(
            GeneratedAt: DateTimeOffset.UtcNow,
            Repos: repos,
            NuGetPackages: nuget,
            AverageGreenScore: 90,
            AllCiPassing: true,
            McpOnline: false,
            IsMockData: true
        );
    }
}
