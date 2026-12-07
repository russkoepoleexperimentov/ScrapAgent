using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class DockerPowerShellTool(IOptions<AgentOptions> options) : IAgentTool
{
    public string Name => "run_powershell";
    public string Description => "Run a PowerShell 7 command inside the isolated ScrapAgent container. Use only for commands relevant to the user's workspace.";
    public bool RequiresApproval(JsonElement arguments) => true;
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"command":{"type":"string","description":"PowerShell command to run"}},"required":["command"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var command = arguments.GetProperty("command").GetString();
        if (string.IsNullOrWhiteSpace(command))
            throw new ArgumentException("PowerShell command cannot be empty.");
        if (command.Length > 8_000)
            throw new ArgumentException("PowerShell command exceeds the 8,000 character limit.");

        if (Environment.GetEnvironmentVariable("SCRAPAGENT_CONTAINER") != "1")
            throw new InvalidOperationException("Shell execution is enabled only when the backend runs inside its Docker sandbox. Start the service with docker compose.");

        var workspace = Path.GetFullPath(options.Value.WorkspaceRoot);
        Directory.CreateDirectory(workspace);
        var startInfo = new ProcessStartInfo(OperatingSystem.IsWindows() ? "pwsh.exe" : "pwsh")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = workspace
        };
        foreach (var argument in new[]
        {
            "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", command
        })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Docker could not be started.");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException("PowerShell 7 (pwsh) is missing from the agent container image.", ex);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.Value.ShellTimeoutSeconds, 1, 300)));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        return JsonSerializer.Serialize(new
        {
            exitCode = process.ExitCode,
            stdout = Limit(stdout, 16_000),
            stderr = Limit(stderr, 4_000)
        });
    }

    private static string Limit(string text, int maxLength) => text.Length <= maxLength ? text : text[..maxLength];
}
