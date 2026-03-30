using System.CommandLine;
using System.Text.Json;
using MonadicAgent.Core.Models;
using MonadicAgent.Core.Pipelines;
using MonadicAgent.Infrastructure.FileSystem;
using MonadicAgent.Infrastructure.GitHub;
using MonadicAgent.Infrastructure.NuGet;
using Spectre.Console;

namespace MonadicAgent.Cli.Commands;

public static class StatusCommand
{
    public static Command Build(ConfigStore configStore)
    {
        var jsonOption = new Option<bool>("--json", "Output JSON puro per integrazione con altri tool");
        var cmd = new Command("status", "Mostra stato dell'ecosistema MonadicSharp") { jsonOption };

        cmd.SetHandler(async (bool json, CancellationToken ct) =>
        {
            var configResult = configStore.Load();
            if (configResult.IsFailure)
            {
                AnsiConsole.MarkupLine($"[red]❌ Errore config: {configResult.Error.Message}[/]");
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
                .StartAsync("Raccolta dati ecosistema...", async ctx =>
                {
                    ctx.Status("Fetching GitHub stats...");
                    var result = await pipeline.RunAsync(config, ct);
                    result.Match(
                        onSuccess: r => report = r,
                        onFailure: err =>
                            AnsiConsole.MarkupLine($"[red]❌ {err.Message}[/]")
                    );
                });

            if (report is null) return;

            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                }));
                return;
            }

            RenderStatusTable(report);
        }, jsonOption, new CancellationTokenBinder());

        return cmd;
    }

    private static void RenderStatusTable(StatusReport report)
    {
        if (report.IsMockData)
            AnsiConsole.MarkupLine("[yellow]⚠ MOCK DATA — configura token con: monadic init[/]\n");

        AnsiConsole.MarkupLine($"[bold]MonadicWorkspace Status — {report.GeneratedAt:yyyy-MM-dd HH:mm:ss}[/]\n");

        var table = new Table()
            .Border(TableBorder.Double)
            .AddColumn("[bold]Repo[/]")
            .AddColumn("[bold]Stars[/]", c => c.Centered())
            .AddColumn("[bold]Last Release[/]", c => c.Centered())
            .AddColumn("[bold]Green Score[/]", c => c.Centered());

        foreach (var repo in report.Repos)
        {
            var nuget = report.NuGetPackages.FirstOrDefault(n =>
                n.PackageId.Equals(repo.Name, StringComparison.OrdinalIgnoreCase));

            var scoreColor = repo.GreenScore >= 85 ? "green" : repo.GreenScore >= 70 ? "yellow" : "red";
            table.AddRow(
                repo.Name,
                $"★ {repo.Stars}",
                repo.LastRelease ?? "—",
                $"[{scoreColor}]{repo.GreenScore}/100[/]"
            );
        }

        AnsiConsole.Write(table);

        var avgScore = report.AverageGreenScore;
        var filled = (int)(avgScore / 10.0);
        var bar = new string('█', filled) + new string('░', 10 - filled);
        AnsiConsole.MarkupLine($"\n  [bold]Green Score medio: [[{bar}]] {avgScore}/100[/] {(avgScore >= 85 ? "✅" : "⚠️")}");
        AnsiConsole.MarkupLine($"  CI/CD: {(report.AllCiPassing ? "[green]✅ All passing[/]" : "[red]❌ Issues found[/]")}  |  MCP: {(report.McpOnline ? "[green]✅ Online[/]" : "[yellow]⚠ Offline[/]")}");

        if (report.NuGetPackages.Any())
        {
            AnsiConsole.MarkupLine("\n  [bold]NuGet Downloads:[/]");
            foreach (var pkg in report.NuGetPackages)
                AnsiConsole.MarkupLine($"  • {pkg.PackageId} [green]v{pkg.LatestVersion}[/] — {pkg.TotalDownloads:N0} downloads");
        }
    }

    private sealed class NullForgeAnalyzer : IForgeAnalyzer
    {
        public Task<MonadicSharp.Result<IReadOnlyList<GreenScoreSummary>>> AnalyzeAsync(
            IReadOnlyList<RepoStats> repos, CancellationToken ct)
        {
            IReadOnlyList<GreenScoreSummary> empty = Array.Empty<GreenScoreSummary>();
            return Task.FromResult(MonadicSharp.Result<IReadOnlyList<GreenScoreSummary>>.Success(empty));
        }
    }
}

internal sealed class CancellationTokenBinder : System.CommandLine.Binding.BinderBase<CancellationToken>
{
    protected override CancellationToken GetBoundValue(System.CommandLine.Binding.BindingContext bindingContext)
        => bindingContext.GetService(typeof(CancellationToken)) is CancellationToken ct ? ct : CancellationToken.None;
}
