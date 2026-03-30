using System.CommandLine;
using MonadicAgent.Core.Models;
using MonadicAgent.Core.Pipelines;
using MonadicAgent.Infrastructure.FileSystem;
using MonadicAgent.Infrastructure.GitHub;
using MonadicAgent.Infrastructure.NuGet;
using MonadicSharp;
using Spectre.Console;

namespace MonadicAgent.Cli.Commands;

public static class PlanCommand
{
    public static Command Build(ConfigStore configStore)
    {
        var contextOption = new System.CommandLine.Option<string?>("--context", "Path al file di contesto aggiuntivo");
        var cmd = new Command("plan", "Analizza lo stato e suggerisce il prossimo step logico") { contextOption };

        cmd.SetHandler(async (string? context, CancellationToken ct) =>
        {
            var configResult = configStore.Load();
            if (configResult.IsFailure)
            {
                AnsiConsole.MarkupLine($"[red]❌ {configResult.Error.Message}[/]");
                return;
            }

            var config = configResult.Value;
            var ghClient = new GitHubClient(config);
            var nugetClient = new NuGetClient();
            var forgeAnalyzer = new NullForgeAnalyzer();
            var pipeline = new StatusPipeline(ghClient, nugetClient, forgeAnalyzer);

            StatusReport? report = null;

            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("Analisi ecosistema in corso...", async ctx =>
                {
                    var result = await pipeline.RunAsync(config, ct);
                    result.Match(r => report = r, _ => { });
                });

            report ??= StatusPipeline.BuildMockReport();

            var actions = BuildActionPlan(report);

            AnsiConsole.MarkupLine("\n[bold]📋 Piano d'azione suggerito:[/]\n");

            for (int i = 0; i < actions.Count; i++)
            {
                var (priority, message) = actions[i];
                var (color, label) = priority switch
                {
                    "CRITICO" => ("red", "CRITICO"),
                    "ALTO"    => ("yellow", "ALTO   "),
                    _         => ("blue", "MEDIO  ")
                };
                AnsiConsole.MarkupLine($"  {i + 1}. [[{color}]{label}[/{color}]] {message}");
            }

            if (actions.Count == 0)
            {
                AnsiConsole.MarkupLine("  [green]✅ Ecosistema in ottimo stato! Nessuna azione critica.[/]");
            }

            if (actions.Count > 0)
            {
                AnsiConsole.WriteLine();
                var execute = AnsiConsole.Confirm($"Eseguire il punto 1?", defaultValue: false);
                if (execute)
                {
                    AnsiConsole.MarkupLine($"\n[dim]Eseguire manualmente: {ExtractCommand(actions[0].message)}[/]");
                }
            }
        }, contextOption, new CancellationTokenBinder());

        return cmd;
    }

    private static List<(string priority, string message)> BuildActionPlan(StatusReport report)
    {
        var actions = new List<(string, string)>();

        foreach (var repo in report.Repos.Where(r => !r.CiPassing))
            actions.Add(("CRITICO", $"{repo.Name} ha CI rotto — controlla i workflow su GitHub"));

        foreach (var repo in report.Repos.Where(r => r.GreenScore < 85))
            actions.Add(("CRITICO", $"{repo.Name} ha green score {repo.GreenScore} — esegui: monadic forge analyze --path ../{repo.Name}"));

        foreach (var repo in report.Repos.Where(r => (DateTimeOffset.UtcNow - r.UpdatedAt).TotalDays > 30))
            actions.Add(("ALTO", $"{repo.Name} non ha release da {(int)(DateTimeOffset.UtcNow - repo.UpdatedAt).TotalDays}gg — considera: monadic release {repo.Name}"));

        if (actions.Count == 0)
            actions.Add(("MEDIO", "MonadicStudio non ancora avviato — prossimo: Tool 4 (MonadicStudio Web Dashboard)"));

        return actions;
    }

    private static string ExtractCommand(string message)
    {
        var idx = message.IndexOf("esegui: ", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) return message[(idx + 8)..];
        idx = message.IndexOf("considera: ", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) return message[(idx + 11)..];
        return message;
    }

    private sealed class NullForgeAnalyzer : IForgeAnalyzer
    {
        public Task<Result<IReadOnlyList<GreenScoreSummary>>> AnalyzeAsync(
            IReadOnlyList<RepoStats> repos, CancellationToken ct)
        {
            IReadOnlyList<GreenScoreSummary> empty = Array.Empty<GreenScoreSummary>();
            return Task.FromResult(Result<IReadOnlyList<GreenScoreSummary>>.Success(empty));
        }
    }
}
