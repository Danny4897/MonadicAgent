using System.Text.Json.Serialization;

namespace MonadicAgent.Core.Config;

public sealed class AgentConfig
{
    [JsonPropertyName("github_token")]
    public string GitHubToken { get; set; } = string.Empty;

    [JsonPropertyName("nuget_api_key")]
    public string NuGetApiKey { get; set; } = string.Empty;

    [JsonPropertyName("repos")]
    public List<string> Repos { get; set; } = new()
    {
        "MonadicSharp",
        "MonadicLeaf",
        "monadic-sharp-mcp",
        "MonadicSharp-OpenCode"
    };

    [JsonPropertyName("nuget_packages")]
    public List<string> NuGetPackages { get; set; } = new()
    {
        "MonadicSharp",
        "MonadicForge"
    };

    [JsonPropertyName("mcp_path")]
    public string McpPath { get; set; } = string.Empty;

    [JsonPropertyName("dashboard_port")]
    public int DashboardPort { get; set; } = 3001;

    [JsonPropertyName("planner_port")]
    public int PlannerPort { get; set; } = 3002;

    public bool HasGitHubToken => !string.IsNullOrWhiteSpace(GitHubToken);
    public bool HasNuGetKey => !string.IsNullOrWhiteSpace(NuGetApiKey);
    public bool HasMcpPath => !string.IsNullOrWhiteSpace(McpPath);
}
