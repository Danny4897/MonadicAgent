using System.CommandLine;
using System.Net.Http;
using MonadicAgent.Infrastructure.FileSystem;
using MonadicAgent.Infrastructure.Process;
using Spectre.Console;

namespace MonadicAgent.Cli.Commands;

public static class DashboardCommand
{
    public static Command Build(ConfigStore configStore)
    {
        var portOption = new Option<int>("--port", () => 3001, "Porta del dashboard");
        var cmd = new Command("dashboard", "Avvia o apre il MonadicDashboard") { portOption };

        cmd.SetHandler(async (int port, CancellationToken ct) =>
        {
            var configResult = configStore.Load();
            var resolvedPort = configResult.IsSuccess ? configResult.Value.DashboardPort : port;
            if (port != 3001) resolvedPort = port;

            var url = $"http://localhost:{resolvedPort}";

            AnsiConsole.MarkupLine($"[bold]🚀 MonadicDashboard[/] → {url}");

            var isRunning = await CheckRunning(url, ct);

            if (!isRunning)
            {
                AnsiConsole.MarkupLine("[yellow]⚡ Dashboard non in esecuzione. Avvio in corso...[/]");

                var dashboardPath = FindDashboardPath(configResult.IsSuccess ? configResult.Value.McpPath : null);

                if (dashboardPath is null)
                {
                    AnsiConsole.MarkupLine("[yellow]⚠ MonadicDashboard non trovato. Esegui manualmente:[/]");
                    AnsiConsole.MarkupLine($"[dim]  cd MonadicDashboard && npm run dev -- --port {resolvedPort}[/]");
                    return;
                }

                var processRunner = new ProcessRunner();
                AnsiConsole.MarkupLine($"[dim]Path: {dashboardPath}[/]");

                _ = processRunner.RunAsync("npm", $"run dev -- --port {resolvedPort}", dashboardPath, ct);
                await Task.Delay(2000, ct);
            }
            else
            {
                AnsiConsole.MarkupLine("[green]✅ Dashboard già in esecuzione[/]");
            }

            OpenBrowser(url);
            AnsiConsole.MarkupLine($"[green]🌐 Apertura browser: {url}[/]");
        }, portOption, new CancellationTokenBinder());

        return cmd;
    }

    private static async Task<bool> CheckRunning(string url, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        return await MonadicSharp.Try.ExecuteAsync(async () =>
        {
            var response = await http.GetAsync(url, ct);
            return response.IsSuccessStatusCode;
        })
        .ContinueWith(t => t.Result.IsSuccess && t.Result.Value, ct);
    }

    private static string? FindDashboardPath(string? mcpPath)
    {
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "MonadicDashboard"),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "MonadicDashboard"),
            mcpPath is not null ? Path.Combine(Path.GetDirectoryName(mcpPath) ?? "", "..", "MonadicDashboard") : null
        };

        return candidates
            .Where(p => p is not null && Directory.Exists(p) && File.Exists(Path.Combine(p, "package.json")))
            .FirstOrDefault();
    }

    private static void OpenBrowser(string url)
    {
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
