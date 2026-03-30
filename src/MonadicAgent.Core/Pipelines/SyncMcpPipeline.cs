using MonadicAgent.Core.Config;
using MonadicSharp;
using MonadicSharp.Extensions;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MonadicAgent.Core.Pipelines;

public sealed class SyncMcpPipeline
{
    private readonly IProcessRunner _process;

    public SyncMcpPipeline(IProcessRunner process)
    {
        _process = process;
    }

    public async Task<Result<string>> RunAsync(string mcpPath, CancellationToken ct = default)
    {
        var step1 = ValidateMcpPath(mcpPath);
        if (step1.IsFailure) return Result<string>.Failure(step1.Error);

        var step2 = await RunNpmBuild(step1.Value, ct);
        if (step2.IsFailure) return Result<string>.Failure(step2.Error);

        var step3 = ValidateDistExists(step2.Value);
        if (step3.IsFailure) return Result<string>.Failure(step3.Error);

        var step4 = LoadClaudeConfig(step3.Value);
        if (step4.IsFailure) return Result<string>.Failure(step4.Error);

        var (path, config, configPath) = step4.Value;
        var step5 = UpdateMcpEntry(path, config);
        if (step5.IsFailure) return Result<string>.Failure(step5.Error);

        var (updatedConfig, updatedConfigPath) = step5.Value;
        var step6 = SaveClaudeConfig(updatedConfigPath, updatedConfig);
        if (step6.IsFailure) return Result<string>.Failure(step6.Error);

        return Result<string>.Success("MCP server synced successfully");
    }

    public Result<string> ValidateMcpPath(string mcpPath)
    {
        if (string.IsNullOrWhiteSpace(mcpPath))
            return Result<string>.Failure("MCP path cannot be empty");

        var packageJson = Path.Combine(mcpPath, "package.json");
        if (!File.Exists(packageJson))
            return Result<string>.Failure($"package.json not found at: {packageJson}");

        return Result<string>.Success(mcpPath);
    }

    public async Task<Result<string>> RunNpmBuild(string mcpPath, CancellationToken ct)
    {
        return await _process.RunAsync("npm", "run build", mcpPath, ct)
            .Map(_ => mcpPath);
    }

    public Result<string> ValidateDistExists(string mcpPath)
    {
        var distIndex = Path.Combine(mcpPath, "dist", "index.js");
        if (!File.Exists(distIndex))
            return Result<string>.Failure($"dist/index.js not found after build at: {distIndex}");
        return Result<string>.Success(mcpPath);
    }

    public Result<(string path, JsonObject config, string configPath)> LoadClaudeConfig(string mcpPath)
    {
        var configPath = GetClaudeConfigPath();
        JsonObject config;

        if (File.Exists(configPath))
        {
            var raw = Try.Execute(() =>
            {
                var content = File.ReadAllText(configPath);
                return JsonNode.Parse(content)?.AsObject() ?? new JsonObject();
            });

            if (raw.IsFailure)
                return Result<(string, JsonObject, string)>.Failure($"Failed to parse Claude config: {raw.Error.Message}");

            config = raw.Value;
        }
        else
        {
            config = new JsonObject();
        }

        return Result<(string, JsonObject, string)>.Success((mcpPath, config, configPath));
    }

    public Result<(JsonObject config, string configPath)> UpdateMcpEntry(
        string mcpPath,
        JsonObject config)
    {
        var distIndexPath = Path.Combine(mcpPath, "dist", "index.js");

        if (!config.ContainsKey("mcpServers"))
            config["mcpServers"] = new JsonObject();

        var mcpServers = config["mcpServers"]!.AsObject();
        var entry = new JsonObject
        {
            ["command"] = "node",
            ["args"] = new JsonArray { JsonValue.Create(distIndexPath) }
        };

        mcpServers["monadic-sharp-mcp"] = entry;

        return Result<(JsonObject, string)>.Success((config, GetClaudeConfigPath()));
    }

    public Result<string> SaveClaudeConfig(string configPath, JsonObject config)
    {
        return Try.Execute(() =>
        {
            var dir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = config.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
            return configPath;
        });
    }

    public static string GetClaudeConfigPath()
    {
        if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "Claude", "claude_desktop_config.json");
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".config", "claude", "claude_desktop_config.json");
    }
}
