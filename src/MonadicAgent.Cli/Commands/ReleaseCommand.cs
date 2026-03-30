using System.CommandLine;
using MonadicAgent.Core.Models;
using MonadicAgent.Core.Pipelines;
using MonadicAgent.Infrastructure.FileSystem;
using MonadicAgent.Infrastructure.GitHub;
using MonadicAgent.Infrastructure.Process;
using Spectre.Console;

namespace MonadicAgent.Cli.Commands;

public static class ReleaseCommand
{
    public static Command Build(ConfigStore configStore)
    {
        var repoArg = new Argument<string>("repo", "Nome del repo da rilasciare");
        var dryRunOption = new Option<bool>("--dry-run", "Esegue tutti i check senza pubblicare");
        var skipTestsOption = new Option<bool>("--skip-tests", "Salta l'esecuzione dei test");

        var cmd = new Command("release", "Esegui la pipeline di release completa")
        {
            repoArg, dryRunOption, skipTestsOption
        };

        cmd.SetHandler(async (string repo, bool dryRun, bool skipTests, CancellationToken ct) =>
        {
            var configResult = configStore.Load();
            if (configResult.IsFailure)
            {
                AnsiConsole.MarkupLine($"[red]❌ {configResult.Error.Message}[/]");
                return;
            }

            var config = configResult.Value;
            var repoPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", repo));

            if (dryRun)
                AnsiConsole.MarkupLine("[bold yellow]⚡ DRY RUN — nessuna pubblicazione reale[/]\n");

            AnsiConsole.MarkupLine($"[bold]Pipeline release: {repo}[/]");
            AnsiConsole.MarkupLine($"[dim]Repo path: {repoPath}[/]\n");

            var processRunner = new ProcessRunner();
            var ghClient = new GitHubClient(config);

            string? promptedVersion = null;
            var pipeline = new ReleasePipeline(
                process: processRunner,
                github: ghClient,
                versionPrompter: currentVersion =>
                {
                    promptedVersion = AnsiConsole.Prompt(
                        new TextPrompt<string>($"[bold]Nuova versione[/] (attuale: {currentVersion}):")
                            .DefaultValue(BumpPatch(currentVersion))
                            .Validate(v => System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d+\.\d+\.\d+")
                                ? ValidationResult.Success()
                                : ValidationResult.Error("Formato semver richiesto: X.Y.Z")));
                    return Task.FromResult<string?>(promptedVersion);
                });

            var ctx = new ReleaseContext(
                RepoPath: repoPath,
                RepoName: repo,
                CurrentVersion: "0.0.0",
                DryRun: dryRun,
                SkipTests: skipTests
            );

            await RunWithProgress(pipeline, ctx, config, ct);
        }, repoArg, dryRunOption, skipTestsOption, new CancellationTokenBinder());

        return cmd;
    }

    private static async Task RunWithProgress(
        ReleasePipeline pipeline, ReleaseContext ctx, Core.Config.AgentConfig config, CancellationToken ct)
    {
        var result = await pipeline.RunAsync(ctx, config, ct);

        result.Match(
            onSuccess: msg => AnsiConsole.MarkupLine($"\n[bold green]✅ {msg}[/]"),
            onFailure: err => AnsiConsole.MarkupLine($"\n[bold red]❌ Errore: {err.Message}[/]")
        );
    }

    private static string BumpPatch(string version)
    {
        var parts = version.Split('.');
        if (parts.Length == 3 && int.TryParse(parts[2], out var patch))
            return $"{parts[0]}.{parts[1]}.{patch + 1}";
        return version;
    }
}
