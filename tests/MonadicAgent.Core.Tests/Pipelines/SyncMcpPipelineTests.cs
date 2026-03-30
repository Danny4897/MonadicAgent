using MonadicAgent.Core.Pipelines;
using MonadicSharp;
using Xunit;

namespace MonadicAgent.Core.Tests.Pipelines;

public sealed class SyncMcpPipelineTests
{
    private static SyncMcpPipeline MakePipeline(
        Func<string, string, string, CancellationToken, Task<Result<string>>>? processOverride = null)
    {
        var runner = new StubProcessRunner(processOverride ?? ((_, _, _, _) =>
            Task.FromResult(Result<string>.Success(string.Empty))));
        return new SyncMcpPipeline(runner);
    }

    [Fact]
    public void ValidateMcpPath_MissingPackageJson_ReturnsFailure()
    {
        var pipeline = MakePipeline();
        var dir = Path.Combine(Path.GetTempPath(), $"mcp-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);

        var result = pipeline.ValidateMcpPath(dir);

        Assert.True(result.IsFailure);
        Assert.Contains("package.json", result.Error.Message);
    }

    [Fact]
    public void ValidateMcpPath_ValidPath_ReturnsSuccess()
    {
        var pipeline = MakePipeline();
        var dir = CreateMcpDir(withPackageJson: true);

        var result = pipeline.ValidateMcpPath(dir);

        Assert.True(result.IsSuccess);
        Assert.Equal(dir, result.Value);
    }

    [Fact]
    public void ValidateMcpPath_EmptyPath_ReturnsFailure()
    {
        var pipeline = MakePipeline();

        var result = pipeline.ValidateMcpPath(string.Empty);

        Assert.True(result.IsFailure);
        Assert.Contains("empty", result.Error.Message);
    }

    [Fact]
    public void ValidateDistExists_MissingDist_ReturnsFailure()
    {
        var pipeline = MakePipeline();
        var dir = CreateMcpDir(withPackageJson: true);

        var result = pipeline.ValidateDistExists(dir);

        Assert.True(result.IsFailure);
        Assert.Contains("dist/index.js", result.Error.Message);
    }

    [Fact]
    public void ValidateDistExists_WithDistIndexJs_ReturnsSuccess()
    {
        var pipeline = MakePipeline();
        var dir = CreateMcpDir(withPackageJson: true, withDistIndex: true);

        var result = pipeline.ValidateDistExists(dir);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void UpdateMcpEntry_ExistingEntry_UpdatesPath()
    {
        var pipeline = MakePipeline();
        var dir = CreateMcpDir(withPackageJson: true, withDistIndex: true);

        var existingConfig = System.Text.Json.Nodes.JsonNode.Parse(@"{
            ""mcpServers"": {
                ""monadic-sharp-mcp"": { ""command"": ""node"", ""args"": [""/old/path""] }
            }
        }")!.AsObject();

        var result = pipeline.UpdateMcpEntry(dir, existingConfig);

        Assert.True(result.IsSuccess);
        var servers = result.Value.config["mcpServers"]!.AsObject();
        Assert.True(servers.ContainsKey("monadic-sharp-mcp"));
        var args = servers["monadic-sharp-mcp"]!["args"]!.AsArray();
        Assert.Contains("dist", args[0]!.GetValue<string>());
    }

    [Fact]
    public void UpdateMcpEntry_MissingEntry_AddsEntry()
    {
        var pipeline = MakePipeline();
        var dir = CreateMcpDir(withPackageJson: true, withDistIndex: true);
        var emptyConfig = new System.Text.Json.Nodes.JsonObject();

        var result = pipeline.UpdateMcpEntry(dir, emptyConfig);

        Assert.True(result.IsSuccess);
        var servers = result.Value.config["mcpServers"]!.AsObject();
        Assert.True(servers.ContainsKey("monadic-sharp-mcp"));
    }

    [Fact]
    public void SaveClaudeConfig_WritesFileToPath()
    {
        var pipeline = MakePipeline();
        var tempPath = Path.Combine(Path.GetTempPath(), $"claude-test-{Guid.NewGuid():N}.json");
        var config = new System.Text.Json.Nodes.JsonObject
        {
            ["mcpServers"] = new System.Text.Json.Nodes.JsonObject()
        };

        var result = pipeline.SaveClaudeConfig(tempPath, config);

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(tempPath));
        var content = File.ReadAllText(tempPath);
        Assert.Contains("mcpServers", content);

        File.Delete(tempPath);
    }

    private static string CreateMcpDir(bool withPackageJson = false, bool withDistIndex = false)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"mcp-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);

        if (withPackageJson)
            File.WriteAllText(Path.Combine(dir, "package.json"), @"{ ""name"": ""monadic-sharp-mcp"" }");

        if (withDistIndex)
        {
            Directory.CreateDirectory(Path.Combine(dir, "dist"));
            File.WriteAllText(Path.Combine(dir, "dist", "index.js"), "// built");
        }

        return dir;
    }

    private sealed class StubProcessRunner : IProcessRunner
    {
        private readonly Func<string, string, string, CancellationToken, Task<Result<string>>> _func;
        public StubProcessRunner(Func<string, string, string, CancellationToken, Task<Result<string>>> func)
            => _func = func;
        public Task<Result<string>> RunAsync(string command, string args, string workingDir, CancellationToken ct)
            => _func(command, args, workingDir, ct);
    }
}
