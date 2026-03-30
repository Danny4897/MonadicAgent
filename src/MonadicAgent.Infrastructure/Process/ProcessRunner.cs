using MonadicAgent.Core.Pipelines;
using MonadicSharp;
using System.Diagnostics;

namespace MonadicAgent.Infrastructure.Process;

public sealed class ProcessRunner : IProcessRunner
{
    public async Task<Result<string>> RunAsync(
        string command, string args, string workingDir, CancellationToken ct)
    {
        return await Try.ExecuteAsync(async () =>
        {
            var psi = new ProcessStartInfo(command, args)
            {
                WorkingDirectory = workingDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = System.Diagnostics.Process.Start(psi)
                ?? throw new InvalidOperationException($"Failed to start process: {command} {args}");

            var outputTask = process.StandardOutput.ReadToEndAsync(ct);
            var errorTask = process.StandardError.ReadToEndAsync(ct);

            await process.WaitForExitAsync(ct);

            var output = await outputTask;
            var error = await errorTask;

            if (process.ExitCode != 0)
                throw new InvalidOperationException(
                    $"Process '{command} {args}' exited with code {process.ExitCode}.\n{error}");

            return output;
        });
    }
}
