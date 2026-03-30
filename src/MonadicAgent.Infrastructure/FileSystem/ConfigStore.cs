using MonadicAgent.Core.Config;
using MonadicSharp;
using System.Text.Json;

namespace MonadicAgent.Infrastructure.FileSystem;

public sealed class ConfigStore
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".monadic");

    private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public Result<AgentConfig> Load()
    {
        if (!File.Exists(ConfigPath))
        {
            var defaultConfig = new AgentConfig();
            var saveResult = Save(defaultConfig);
            return saveResult.Map(_ => defaultConfig);
        }

        return Try.Execute(() =>
        {
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<AgentConfig>(json, JsonOptions) ?? new AgentConfig();
        });
    }

    public Result<AgentConfig> Save(AgentConfig config)
    {
        return Try.Execute(() =>
        {
            if (!Directory.Exists(ConfigDir))
                Directory.CreateDirectory(ConfigDir);

            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(ConfigPath, json);
            return config;
        });
    }

    public static string GetConfigPath() => ConfigPath;
}
