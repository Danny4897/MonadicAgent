using System.CommandLine;
using MonadicAgent.Infrastructure.Process;
using Spectre.Console;

namespace MonadicAgent.Cli.Commands;

public static class ForgeCommand
{
    public static Command Build()
    {
        var subcommandArg = new Argument<string>("subcommand", "analyze | migrate | report")
        {
            Arity = ArgumentArity.ExactlyOne
        };
        var pathOption = new Option<string?>("--path", "Path del progetto da analizzare");

        var cmd = new Command("forge", "Wrapper avanzato su dotnet forge (MonadicLeaf)")
        {
            subcommandArg, pathOption
        };

        cmd.SetHandler(async (string subcommand, string? path, CancellationToken ct) =>
        {
            var workingDir = path is not null
                ? Path.GetFullPath(path)
                : Directory.GetCurrentDirectory();

            if (!Directory.Exists(workingDir))
            {
                AnsiConsole.MarkupLine($"[red]❌ Path non trovato: {workingDir}[/]");
                return;
            }

            AnsiConsole.MarkupLine($"[bold]🔨 monadic forge {subcommand}[/]");
            AnsiConsole.MarkupLine($"[dim]   Path: {workingDir}[/]\n");

            var processRunner = new ProcessRunner();

            var args = subcommand switch
            {
                "analyze" => "forge analyze",
                "migrate" => "forge migrate",
                "report"  => "forge analyze --report",
                _         => $"forge {subcommand}"
            };

            string? output = null;

            await AnsiConsole.Progress()
                .StartAsync(async ctx =>
                {
                    var task = ctx.AddTask($"[green]Esecuzione dotnet {args}...[/]", maxValue: 100);

                    for (int i = 0; i < 40; i++)
                    {
                        await Task.Delay(25, ct);
                        task.Increment(1);
                    }

                    var result = await processRunner.RunAsync("dotnet", args, workingDir, ct);
                    task.Increment(60);

                    result.Match(
                        onSuccess: o => output = o,
                        onFailure: err =>
                        {
                            AnsiConsole.MarkupLine($"\n[red]❌ dotnet forge fallito: {err.Message}[/]");
                            AnsiConsole.MarkupLine("[dim]Assicurati che MonadicLeaf sia installato: dotnet tool install -g MonadicForge[/]");
                        }
                    );
                });

            if (output is null) return;

            RenderForgeOutput(subcommand, output, workingDir);
        }, subcommandArg, pathOption, new CancellationTokenBinder());

        return cmd;
    }

    private static void RenderForgeOutput(string subcommand, string output, string workingDir)
    {
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            if (line.Contains("error", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("GC", StringComparison.OrdinalIgnoreCase))
                AnsiConsole.MarkupLine($"[red]🔴 {Markup.Escape(line)}[/]");
            else if (line.Contains("warning", StringComparison.OrdinalIgnoreCase))
                AnsiConsole.MarkupLine($"[yellow]🟡 {Markup.Escape(line)}[/]");
            else if (line.Contains("info", StringComparison.OrdinalIgnoreCase))
                AnsiConsole.MarkupLine($"[blue]🔵 {Markup.Escape(line)}[/]");
            else
                AnsiConsole.MarkupLine($"  {Markup.Escape(line)}");
        }

        var scoreMatch = System.Text.RegularExpressions.Regex.Match(output, @"[Gg]reen\s*[Ss]core[:\s]+(\d+)");
        if (scoreMatch.Success && int.TryParse(scoreMatch.Groups[1].Value, out var score))
        {
            var color = score >= 85 ? "green" : score >= 70 ? "yellow" : "red";
            var filled = (int)(score / 10.0);
            var bar = new string('█', filled) + new string('░', 10 - filled);
            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine($"[bold {color}]  Green Score: {score}/100 [{bar}][/]");
        }

        if (subcommand == "report")
        {
            var reportPath = Path.Combine(workingDir, "forge-report.html");
            if (File.Exists(reportPath))
            {
                AnsiConsole.MarkupLine($"\n[green]📄 Report salvato: {reportPath}[/]");
                OpenBrowser(reportPath);
            }
        }
    }

    private static void OpenBrowser(string path)
    {
        var url = $"file://{path}";
        try
        {
            if (OperatingSystem.IsLinux())
                System.Diagnostics.Process.Start("xdg-open", url);
            else if (OperatingSystem.IsWindows())
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                System.Diagnostics.Process.Start("open", url);
        }
        catch { /* best-effort */ }
    }
}
