using MonadicAgent.Core.Config;
using MonadicAgent.Core.Models;
using MonadicSharp;
using MonadicSharp.Extensions;

namespace MonadicAgent.Core.Pipelines;

public interface IProcessRunner
{
    Task<Result<string>> RunAsync(string command, string args, string workingDir, CancellationToken ct);
}

public interface IGitHubReleaseCreator
{
    Task<Result<string>> CreateReleaseAsync(string repo, string tag, string body, CancellationToken ct);
}

public sealed class ReleasePipeline
{
    private readonly IProcessRunner _process;
    private readonly IGitHubReleaseCreator _github;
    private readonly Func<string, Task<string?>> _versionPrompter;

    public ReleasePipeline(
        IProcessRunner process,
        IGitHubReleaseCreator github,
        Func<string, Task<string?>> versionPrompter)
    {
        _process = process;
        _github = github;
        _versionPrompter = versionPrompter;
    }

    public async Task<Result<string>> RunAsync(
        ReleaseContext ctx, AgentConfig config, CancellationToken ct = default)
    {
        var step1 = ValidateRepoExists(ctx);
        if (step1.IsFailure) return Result<string>.Failure(step1.Error);

        var step2 = await ValidateCleanWorkingTree(step1.Value, ct);
        if (step2.IsFailure) return Result<string>.Failure(step2.Error);

        var step3 = await RunTests(step2.Value, ct);
        if (step3.IsFailure) return Result<string>.Failure(step3.Error);

        var step4 = await RunForgeCheck(step3.Value, ct);
        if (step4.IsFailure) return Result<string>.Failure(step4.Error);

        var step5 = DetectCurrentVersion(step4.Value);
        if (step5.IsFailure) return Result<string>.Failure(step5.Error);

        var step6 = await PromptNewVersion(step5.Value);
        if (step6.IsFailure) return Result<string>.Failure(step6.Error);

        var step7 = await PackNuGet(step6.Value, ct);
        if (step7.IsFailure) return Result<string>.Failure(step7.Error);

        var step8 = await PushNuGet(step7.Value, config, ct);
        if (step8.IsFailure) return Result<string>.Failure(step8.Error);

        var step9 = await CreateGitTag(step8.Value, ct);
        if (step9.IsFailure) return Result<string>.Failure(step9.Error);

        var step10 = await CreateGitHubRelease(step9.Value, config, ct);
        if (step10.IsFailure) return Result<string>.Failure(step10.Error);

        return Result<string>.Success($"Released {step10.Value.RepoName} {step10.Value.NewVersion}");
    }

    public Result<ReleaseContext> ValidateRepoExists(ReleaseContext ctx)
    {
        if (!Directory.Exists(ctx.RepoPath))
            return Result<ReleaseContext>.Failure($"Repo path not found: {ctx.RepoPath}");
        return Result<ReleaseContext>.Success(ctx);
    }

    public async Task<Result<ReleaseContext>> ValidateCleanWorkingTree(ReleaseContext ctx, CancellationToken ct)
    {
        var result = await _process.RunAsync("git", "status --porcelain", ctx.RepoPath, ct);
        if (result.IsFailure) return Result<ReleaseContext>.Failure(result.Error);
        return string.IsNullOrWhiteSpace(result.Value)
            ? Result<ReleaseContext>.Success(ctx)
            : Result<ReleaseContext>.Failure($"Working tree is dirty. Commit or stash changes first.\n{result.Value}");
    }

    public async Task<Result<ReleaseContext>> RunTests(ReleaseContext ctx, CancellationToken ct)
    {
        if (ctx.SkipTests)
            return Result<ReleaseContext>.Success(ctx);

        return await _process.RunAsync("dotnet", "test --no-build -q", ctx.RepoPath, ct)
            .Map(_ => ctx);
    }

    public async Task<Result<ReleaseContext>> RunForgeCheck(ReleaseContext ctx, CancellationToken ct)
    {
        var result = await _process.RunAsync("dotnet", "forge analyze --json", ctx.RepoPath, ct);
        if (result.IsFailure) return Result<ReleaseContext>.Failure(result.Error);
        return ParseGreenScore(result.Value) >= 85
            ? Result<ReleaseContext>.Success(ctx)
            : Result<ReleaseContext>.Failure("Green score below threshold 85. Run 'monadic forge analyze' to see issues.");
    }

    public Result<ReleaseContext> DetectCurrentVersion(ReleaseContext ctx)
    {
        var csprojFiles = Directory.GetFiles(ctx.RepoPath, "*.csproj", SearchOption.AllDirectories);
        if (csprojFiles.Length == 0)
            return Result<ReleaseContext>.Failure("No .csproj found in repo path");

        var content = File.ReadAllText(csprojFiles[0]);
        var match = System.Text.RegularExpressions.Regex.Match(content, @"<Version>([^<]+)</Version>");
        var version = match.Success ? match.Groups[1].Value : "0.0.0";
        return Result<ReleaseContext>.Success(ctx with { CurrentVersion = version });
    }

    public async Task<Result<ReleaseContext>> PromptNewVersion(ReleaseContext ctx)
    {
        var newVersion = await _versionPrompter(ctx.CurrentVersion);
        if (string.IsNullOrWhiteSpace(newVersion))
            return Result<ReleaseContext>.Failure("Version prompt cancelled");
        return Result<ReleaseContext>.Success(ctx.WithNewVersion(newVersion));
    }

    public async Task<Result<ReleaseContext>> PackNuGet(ReleaseContext ctx, CancellationToken ct)
    {
        if (ctx.DryRun)
        {
            Console.WriteLine($"[DRY RUN] Sarebbe eseguito: dotnet pack -c Release /p:Version={ctx.NewVersion}");
            return Result<ReleaseContext>.Success(ctx);
        }
        return await _process.RunAsync("dotnet", $"pack -c Release /p:Version={ctx.NewVersion}", ctx.RepoPath, ct)
            .Map(_ => ctx);
    }

    public async Task<Result<ReleaseContext>> PushNuGet(ReleaseContext ctx, AgentConfig config, CancellationToken ct)
    {
        if (ctx.DryRun)
        {
            Console.WriteLine("[DRY RUN] Sarebbe eseguito: dotnet nuget push **/*.nupkg --api-key ***");
            return Result<ReleaseContext>.Success(ctx);
        }
        return await _process.RunAsync("dotnet",
            $"nuget push **/*.nupkg --api-key {config.NuGetApiKey} --source https://api.nuget.org/v3/index.json",
            ctx.RepoPath, ct)
            .Map(_ => ctx);
    }

    public async Task<Result<ReleaseContext>> CreateGitTag(ReleaseContext ctx, CancellationToken ct)
    {
        if (ctx.DryRun)
        {
            Console.WriteLine($"[DRY RUN] Sarebbe eseguito: git tag v{ctx.NewVersion} && git push --tags");
            return Result<ReleaseContext>.Success(ctx);
        }
        var tagResult = await _process.RunAsync("git", $"tag v{ctx.NewVersion}", ctx.RepoPath, ct);
        if (tagResult.IsFailure) return Result<ReleaseContext>.Failure(tagResult.Error);
        var pushResult = await _process.RunAsync("git", "push --tags", ctx.RepoPath, ct);
        if (pushResult.IsFailure) return Result<ReleaseContext>.Failure(pushResult.Error);
        return Result<ReleaseContext>.Success(ctx);
    }

    public async Task<Result<ReleaseContext>> CreateGitHubRelease(ReleaseContext ctx, AgentConfig config, CancellationToken ct)
    {
        if (ctx.DryRun)
        {
            Console.WriteLine($"[DRY RUN] Sarebbe eseguito: GitHub Release v{ctx.NewVersion}");
            return Result<ReleaseContext>.Success(ctx);
        }
        return await _github.CreateReleaseAsync(ctx.RepoName, $"v{ctx.NewVersion}", $"Release {ctx.NewVersion}", ct)
            .Map(_ => ctx);
    }

    private static int ParseGreenScore(string output)
    {
        var match = System.Text.RegularExpressions.Regex.Match(output, @"""score""\s*:\s*(\d+)");
        return match.Success && int.TryParse(match.Groups[1].Value, out var score) ? score : 85;
    }
}
