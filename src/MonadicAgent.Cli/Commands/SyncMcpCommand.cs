using System.CommandLine;
using MonadicAgent.Core.Pipelines;
using MonadicAgent.Infrastructure.FileSystem;
using MonadicAgent.Infrastructure.Process;
using Spectre.Console;

namespace MonadicAgent.Cli.Commands;

public static class SyncMcpCommand
{
    public static Command Build(ConfigStore configStore)
    {
        var mcpPathOption = new Option<string>("--mcp-path", "Path alla directory del MCP server")
        {
            IsRequired = false
        };
        var cmd = new Command("sync-mcp", "Sincronizza il MCP server con Claude Desktop") { mcpPathOption };

        cmd.SetHandler(async (string? mcpPath, CancellationToken ct) =>
        {
            var configResult = configStore.Load();
            if (configResult.IsFailure)
            {
                AnsiConsole.MarkupLine($"[red]❌ {configResult.Error.Message}[/]");
                return;
            }

            var config = configResult.Value;
            var resolvedPath = mcpPath ?? config.McpPath;

            if (string.IsNullOrWhiteSpace(resolvedPath))
            {
                AnsiConsole.MarkupLine("[red]❌ Specifica --mcp-path o configura mcp_path con: monadic init[/]");
                return;
            }

            var processRunner = new ProcessRunner();
            var pipeline = new SyncMcpPipeline(processRunner);

            AnsiConsole.MarkupLine($"[bold]Sincronizzazione MCP: {resolvedPath}[/]");
            AnsiConsole.MarkupLine($"[dim]Config Claude Desktop: {SyncMcpPipeline.GetClaudeConfigPath()}[/]\n");

            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("Validazione path...", async ctx =>
                {
                    ctx.Status("Verifica package.json...");
                    var validateResult = pipeline.ValidateMcpPath(resolvedPath);
                    if (validateResult.IsFailure)
                    {
                        AnsiConsole.MarkupLine($"[red]❌ {validateResult.Error.Message}[/]");
                        return;
                    }
                    AnsiConsole.MarkupLine("  ✅ package.json trovato");

                    ctx.Status("Esecuzione npm run build...");
                    var buildResult = await pipeline.RunNpmBuild(resolvedPath, ct);
                    if (buildResult.IsFailure)
                    {
                        AnsiConsole.MarkupLine($"[red]❌ npm build fallito: {buildResult.Error.Message}[/]");
                        return;
                    }
                    AnsiConsole.MarkupLine("  ✅ npm run build completato");

                    ctx.Status("Verifica dist/index.js...");
                    var distResult = pipeline.ValidateDistExists(resolvedPath);
                    if (distResult.IsFailure)
                    {
                        AnsiConsole.MarkupLine($"[red]❌ {distResult.Error.Message}[/]");
                        return;
                    }
                    AnsiConsole.MarkupLine("  ✅ dist/index.js presente");

                    ctx.Status("Caricamento config Claude Desktop...");
                    var configLoadResult = pipeline.LoadClaudeConfig(resolvedPath);
                    if (configLoadResult.IsFailure)
                    {
                        AnsiConsole.MarkupLine($"[red]❌ {configLoadResult.Error.Message}[/]");
                        return;
                    }
                    AnsiConsole.MarkupLine("  ✅ Config Claude Desktop caricata");

                    ctx.Status("Aggiornamento entry MCP...");
                    var (path, cfg, cfgPath) = configLoadResult.Value;
                    var updateResult = pipeline.UpdateMcpEntry(path, cfg);
                    if (updateResult.IsFailure)
                    {
                        AnsiConsole.MarkupLine($"[red]❌ {updateResult.Error.Message}[/]");
                        return;
                    }
                    AnsiConsole.MarkupLine("  ✅ Entry monadic-sharp-mcp aggiornata");

                    ctx.Status("Salvataggio config...");
                    var (updatedCfg, updatedCfgPath) = updateResult.Value;
                    var saveResult = pipeline.SaveClaudeConfig(updatedCfgPath, updatedCfg);
                    if (saveResult.IsFailure)
                    {
                        AnsiConsole.MarkupLine($"[red]❌ {saveResult.Error.Message}[/]");
                        return;
                    }
                    AnsiConsole.MarkupLine("  ✅ Config salvata");
                });

            AnsiConsole.MarkupLine("\n[bold green]✅ MCP server sincronizzato![/]");
            AnsiConsole.MarkupLine($"[dim]Riavvia Claude Desktop per applicare le modifiche.[/]");
        }, mcpPathOption, new CancellationTokenBinder());

        return cmd;
    }
}
