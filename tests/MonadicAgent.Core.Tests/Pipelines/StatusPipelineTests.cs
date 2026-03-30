using MonadicAgent.Core.Config;
using MonadicAgent.Core.Models;
using MonadicAgent.Core.Pipelines;
using MonadicSharp;
using Xunit;

namespace MonadicAgent.Core.Tests.Pipelines;

public sealed class StatusPipelineTests
{
    [Fact]
    public async Task BuildStatusReport_WithValidStats_ReturnsReport()
    {
        var config = new AgentConfig { GitHubToken = "test-token" };
        var pipeline = new StatusPipeline(
            new StubGitHub(Result<IReadOnlyList<RepoStats>>.Success(new[]
            {
                new RepoStats("MonadicSharp", 42, "v1.4.0", DateTimeOffset.UtcNow.AddDays(-5))
            })),
            new StubNuGet(Result<IReadOnlyList<NuGetStats>>.Success(new[]
            {
                new NuGetStats("MonadicSharp", 1234, "1.4.0")
            })),
            new StubForge(Result<IReadOnlyList<GreenScoreSummary>>.Success(Array.Empty<GreenScoreSummary>()))
        );

        var result = await pipeline.RunAsync(config);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Repos.Count);
        Assert.Equal("MonadicSharp", result.Value.Repos[0].Name);
    }

    [Fact]
    public async Task BuildStatusReport_WithMissingToken_ReturnsMockData()
    {
        var config = new AgentConfig { GitHubToken = string.Empty };
        var pipeline = new StatusPipeline(
            new StubGitHub(Result<IReadOnlyList<RepoStats>>.Failure("not called")),
            new StubNuGet(Result<IReadOnlyList<NuGetStats>>.Failure("not called")),
            new StubForge(Result<IReadOnlyList<GreenScoreSummary>>.Failure("not called"))
        );

        var result = await pipeline.RunAsync(config);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsMockData);
        Assert.True(result.Value.Repos.Count > 0);
    }

    [Fact]
    public async Task ValidateConfig_MissingToken_DoesNotReturnFailure()
    {
        var config = new AgentConfig { GitHubToken = string.Empty };
        var pipeline = new StatusPipeline(
            new StubGitHub(Result<IReadOnlyList<RepoStats>>.Failure("not called")),
            new StubNuGet(Result<IReadOnlyList<NuGetStats>>.Failure("not called")),
            new StubForge(Result<IReadOnlyList<GreenScoreSummary>>.Failure("not called"))
        );

        var result = await pipeline.RunAsync(config);

        // Missing token returns mock, not failure
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task BuildStatusReport_MultipleRepos_ComputesAverageScore()
    {
        var config = new AgentConfig { GitHubToken = "token" };
        var repos = new List<RepoStats>
        {
            new("Repo1", 10, "v1.0", DateTimeOffset.UtcNow),
            new("Repo2", 20, "v2.0", DateTimeOffset.UtcNow),
        };
        var scores = new List<GreenScoreSummary>
        {
            new("Repo1", 80, 2, 1, 0),
            new("Repo2", 90, 0, 1, 0),
        };

        var pipeline = new StatusPipeline(
            new StubGitHub(Result<IReadOnlyList<RepoStats>>.Success(repos)),
            new StubNuGet(Result<IReadOnlyList<NuGetStats>>.Success(Array.Empty<NuGetStats>())),
            new StubForge(Result<IReadOnlyList<GreenScoreSummary>>.Success(scores))
        );

        var result = await pipeline.RunAsync(config);

        Assert.True(result.IsSuccess);
        Assert.Equal(85, result.Value.AverageGreenScore);
    }

    [Fact]
    public async Task BuildStatusReport_GitHubFailure_ReturnsFailure()
    {
        var config = new AgentConfig { GitHubToken = "token" };
        var pipeline = new StatusPipeline(
            new StubGitHub(Result<IReadOnlyList<RepoStats>>.Failure("GitHub API error")),
            new StubNuGet(Result<IReadOnlyList<NuGetStats>>.Success(Array.Empty<NuGetStats>())),
            new StubForge(Result<IReadOnlyList<GreenScoreSummary>>.Success(Array.Empty<GreenScoreSummary>()))
        );

        var result = await pipeline.RunAsync(config);

        Assert.True(result.IsFailure);
    }

    private sealed class StubGitHub : IGitHubDataFetcher
    {
        private readonly Result<IReadOnlyList<RepoStats>> _result;
        public StubGitHub(Result<IReadOnlyList<RepoStats>> result) => _result = result;
        public Task<Result<IReadOnlyList<RepoStats>>> FetchRepoStatsAsync(AgentConfig config, CancellationToken ct)
            => Task.FromResult(_result);
    }

    private sealed class StubNuGet : INuGetDataFetcher
    {
        private readonly Result<IReadOnlyList<NuGetStats>> _result;
        public StubNuGet(Result<IReadOnlyList<NuGetStats>> result) => _result = result;
        public Task<Result<IReadOnlyList<NuGetStats>>> FetchPackageStatsAsync(AgentConfig config, CancellationToken ct)
            => Task.FromResult(_result);
    }

    private sealed class StubForge : IForgeAnalyzer
    {
        private readonly Result<IReadOnlyList<GreenScoreSummary>> _result;
        public StubForge(Result<IReadOnlyList<GreenScoreSummary>> result) => _result = result;
        public Task<Result<IReadOnlyList<GreenScoreSummary>>> AnalyzeAsync(IReadOnlyList<RepoStats> repos, CancellationToken ct)
            => Task.FromResult(_result);
    }
}
