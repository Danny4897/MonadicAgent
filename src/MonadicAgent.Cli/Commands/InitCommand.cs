using System.CommandLine;
using MonadicAgent.Core.Config;
using MonadicAgent.Infrastructure.FileSystem;
using Spectre.Console;

namespace MonadicAgent.Cli.Commands;

public static class InitCommand
{
    public static Command Build(ConfigStore configStore)
    {
        var cmd = new Command("init", "Configura MonadicAgent in modo interattivo");

        cmd.SetHandler(async () =>
        {
            AnsiConsole.Write(new FigletText("MonadicAgent").Color(Color.Green));
            AnsiConsole.MarkupLine("[bold green]Configurazione guidata[/]\n");

            var loadResult = configStore.Load();
            var config = loadResult.IsSuccess ? loadResult.Value : new AgentConfig();

            var token = AnsiConsole.Prompt(
                new TextPrompt<string>("[bold]GitHub Token[/] (lascia vuoto per skip):")
                    .AllowEmpty()
                    .Secret('*'));

            var nugetKey = AnsiConsole.Prompt(
                new TextPrompt<string>("[bold]NuGet API Key[/] (lascia vuoto per skip):")
                    .AllowEmpty()
                    .Secret('*'));

            var mcpPath = AnsiConsole.Prompt(
                new TextPrompt<string>("[bold]Path MCP server[/] (es: ../monadic-sharp-mcp/dist/index.js):")
                    .AllowEmpty());

            if (!string.IsNullOrWhiteSpace(token))
                config.GitHubToken = token;
            if (!string.IsNullOrWhiteSpace(nugetKey))
                config.NuGetApiKey = nugetKey;
            if (!string.IsNullOrWhiteSpace(mcpPath))
                config.McpPath = mcpPath;

            var saveResult = configStore.Save(config);

            saveResult.Match(
                onSuccess: _ =>
                {
                    AnsiConsole.MarkupLine("\n[bold green]✅ Configurazione salvata![/]");
                    AnsiConsole.MarkupLine($"   [dim]Path: {ConfigStore.GetConfigPath()}[/]");
                    AnsiConsole.MarkupLine($"   GitHub Token: {(config.HasGitHubToken ? "[green]✓ configurato[/]" : "[yellow]⚠ mancante[/]")}");
                    AnsiConsole.MarkupLine($"   NuGet Key: {(config.HasNuGetKey ? "[green]✓ configurato[/]" : "[yellow]⚠ mancante[/]")}");
                    AnsiConsole.MarkupLine($"   MCP Path: {(config.HasMcpPath ? "[green]✓ configurato[/]" : "[yellow]⚠ mancante[/]")}");
                },
                onFailure: err =>
                    AnsiConsole.MarkupLine($"\n[bold red]❌ Errore salvataggio: {err.Message}[/]")
            );

            await Task.CompletedTask;
        });

        return cmd;
    }
}
