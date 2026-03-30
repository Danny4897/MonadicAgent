using MonadicAgent.Core.Config;
using MonadicAgent.Core.Models;
using MonadicAgent.Core.Pipelines;
using MonadicSharp;
using Xunit;

namespace MonadicAgent.Core.Tests.Pipelines;

public sealed class ReleasePipelineTests
{
    private static ReleasePipeline MakePipeline(
        Func<string, string, string, CancellationToken, Task<Result<string>>>? processOverride = null,
        string? promptedVersion = "1.0.1")
    {
        var runner = new StubProcessRunner(processOverride ?? ((_, _, _, _) =>
            Task.FromResult(Result<string>.Success(string.Empty))));
        var github = new StubGitHubRelease(Result<string>.Success("v1.0.1"));
        return new ReleasePipeline(runner, github, _ => Task.FromResult<string?>(promptedVersion));
    }

    [Fact]
    public void ValidateCleanTree_CleanRepo_ReturnsSuccess()
    {
        var pipeline = MakePipeline(
            processOverride: (_, _, _, _) => Task.FromResult(Result<string>.Success(string.Empty)));

        var tempDir = CreateTempRepo();
        var ctx = new ReleaseContext(tempDir, "TestRepo", "1.0.0");

        var task = pipeline.ValidateCleanWorkingTree(ctx, CancellationToken.None);
        task.Wait();
        Assert.True(task.Result.IsSuccess);
    }

    [Fact]
    public void ValidateCleanTree_DirtyRepo_ReturnsFailure()
    {
        var pipeline = MakePipeline(
            processOverride: (_, _, _, _) => Task.FromResult(Result<string>.Success(" M dirty-file.cs")));

        var tempDir = CreateTempRepo();
        var ctx = new ReleaseContext(tempDir, "TestRepo", "1.0.0");

        var task = pipeline.ValidateCleanWorkingTree(ctx, CancellationToken.None);
        task.Wait();
        Assert.True(task.Result.IsFailure);
        Assert.Contains("dirty", task.Result.Error.Message);
    }

    [Fact]
    public void RunForgeCheck_ScoreBelowThreshold_ReturnsFailure()
    {
        var pipeline = MakePipeline(
            processOverride: (_, _, _, _) =>
                Task.FromResult(Result<string>.Success(@"{""score"": 72}")));

        var tempDir = CreateTempRepo();
        var ctx = new ReleaseContext(tempDir, "TestRepo", "1.0.0");

        var task = pipeline.RunForgeCheck(ctx, CancellationToken.None);
        task.Wait();
        Assert.True(task.Result.IsFailure);
        Assert.Contains("85", task.Result.Error.Message);
    }

    [Fact]
    public void RunForgeCheck_ScoreAboveThreshold_ReturnsSuccess()
    {
        var pipeline = MakePipeline(
            processOverride: (_, _, _, _) =>
                Task.FromResult(Result<string>.Success(@"{""score"": 92}")));

        var tempDir = CreateTempRepo();
        var ctx = new ReleaseContext(tempDir, "TestRepo", "1.0.0");

        var task = pipeline.RunForgeCheck(ctx, CancellationToken.None);
        task.Wait();
        Assert.True(task.Result.IsSuccess);
    }

    [Fact]
    public async Task DryRun_SkipsPushSteps()
    {
        var pushCalled = false;
        var pipeline = new ReleasePipeline(
            new StubProcessRunner((cmd, args, dir, ct) =>
            {
                if (args.Contains("nuget push")) pushCalled = true;
                if (args.Contains("status --porcelain"))
                    return Task.FromResult(Result<string>.Success(string.Empty));
                if (args.Contains("test"))
                    return Task.FromResult(Result<string>.Success(string.Empty));
                if (args.Contains("forge analyze"))
                    return Task.FromResult(Result<string>.Success(@"{""score"": 90}"));
                if (args.Contains("pack"))
                    return Task.FromResult(Result<string>.Success(string.Empty));
                return Task.FromResult(Result<string>.Success(string.Empty));
            }),
            new StubGitHubRelease(Result<string>.Success("v1.0.1")),
            _ => Task.FromResult<string?>("1.0.1")
        );

        var tempDir = CreateTempRepoWithCsproj("1.0.0");
        var ctx = new ReleaseContext(tempDir, "TestRepo", "1.0.0", DryRun: true);

        await pipeline.RunAsync(ctx, new AgentConfig(), CancellationToken.None);

        Assert.False(pushCalled, "nuget push should not be called in dry-run mode");
    }

    [Fact]
    public async Task DryRun_StillRunsValidation()
    {
        var gitStatusCalled = false;
        var pipeline = new ReleasePipeline(
            new StubProcessRunner((cmd, args, dir, ct) =>
            {
                if (args.Contains("status --porcelain"))
                {
                    gitStatusCalled = true;
                    return Task.FromResult(Result<string>.Success(string.Empty));
                }
                if (args.Contains("test"))
                    return Task.FromResult(Result<string>.Success(string.Empty));
                if (args.Contains("forge analyze"))
                    return Task.FromResult(Result<string>.Success(@"{""score"": 90}"));
                return Task.FromResult(Result<string>.Success(string.Empty));
            }),
            new StubGitHubRelease(Result<string>.Success("v1.0.1")),
            _ => Task.FromResult<string?>("1.0.1")
        );

        var tempDir = CreateTempRepoWithCsproj("1.0.0");
        var ctx = new ReleaseContext(tempDir, "TestRepo", "1.0.0", DryRun: true);

        await pipeline.RunAsync(ctx, new AgentConfig(), CancellationToken.None);

        Assert.True(gitStatusCalled, "git status should be called even in dry-run");
    }

    [Fact]
    public void ValidateRepoExists_MissingPath_ReturnsFailure()
    {
        var pipeline = MakePipeline();
        var ctx = new ReleaseContext("/non/existent/path", "TestRepo", "1.0.0");

        var result = pipeline.ValidateRepoExists(ctx);

        Assert.True(result.IsFailure);
        Assert.Contains("not found", result.Error.Message);
    }

    [Fact]
    public void ValidateRepoExists_ExistingPath_ReturnsSuccess()
    {
        var pipeline = MakePipeline();
        var tempDir = CreateTempRepo();
        var ctx = new ReleaseContext(tempDir, "TestRepo", "1.0.0");

        var result = pipeline.ValidateRepoExists(ctx);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void DetectCurrentVersion_WithCsproj_ExtractsVersion()
    {
        var pipeline = MakePipeline();
        var tempDir = CreateTempRepoWithCsproj("2.3.4");
        var ctx = new ReleaseContext(tempDir, "TestRepo", "0.0.0");

        var result = pipeline.DetectCurrentVersion(ctx);

        Assert.True(result.IsSuccess);
        Assert.Equal("2.3.4", result.Value.CurrentVersion);
    }

    [Fact]
    public void DetectCurrentVersion_NoCsproj_FallsBackToDefault()
    {
        var pipeline = MakePipeline();
        var tempDir = CreateTempRepo();
        var ctx = new ReleaseContext(tempDir, "TestRepo", "0.0.0");

        var result = pipeline.DetectCurrentVersion(ctx);

        // No .csproj → failure
        Assert.True(result.IsFailure);
    }

    private static string CreateTempRepo()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"monadic-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string CreateTempRepoWithCsproj(string version)
    {
        var dir = CreateTempRepo();
        File.WriteAllText(Path.Combine(dir, "Test.csproj"), $@"
<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <Version>{version}</Version>
  </PropertyGroup>
</Project>");
        return dir;
    }

    private sealed class StubProcessRunner : IProcessRunner
    {
        private readonly Func<string, string, string, CancellationToken, Task<Result<string>>> _func;
        public StubProcessRunner(Func<string, string, string, CancellationToken, Task<Result<string>>> func)
            => _func = func;
        public Task<Result<string>> RunAsync(string command, string args, string workingDir, CancellationToken ct)
            => _func(command, args, workingDir, ct);
    }

    private sealed class StubGitHubRelease : IGitHubReleaseCreator
    {
        private readonly Result<string> _result;
        public StubGitHubRelease(Result<string> result) => _result = result;
        public Task<Result<string>> CreateReleaseAsync(string repo, string tag, string body, CancellationToken ct)
            => Task.FromResult(_result);
    }
}
