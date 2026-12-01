using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;
using ScrapAgent.AgentKernel.Llm;

namespace ScrapAgent.AgentKernel.Tools;

/// <summary>Connects configured MCP servers over the standard stdio JSON-RPC transport.</summary>
public sealed class McpServerManager(
    IOptions<AgentOptions> options,
    ILogger<McpServerManager> logger) : IHostedService, IAsyncDisposable
{
    private readonly List<McpSession> _sessions = [];
    private readonly ConcurrentDictionary<string, IAgentTool> _tools = new(StringComparer.Ordinal);

    public IReadOnlyCollection<IAgentTool> Tools => _tools.Values.ToArray();

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var server in options.Value.McpServers)
        {
            if (string.IsNullOrWhiteSpace(server.Name) || string.IsNullOrWhiteSpace(server.Command))
            {
                logger.LogWarning("Skipping MCP server with an empty name or command");
                continue;
            }

            try
            {
                var session = new McpSession(server, logger);
                await session.StartAsync(cancellationToken);
                _sessions.Add(session);

                foreach (var definition in await session.ListToolsAsync(cancellationToken))
                {
                    var publicName = MakePublicName(server.Name, definition.Name);
                    if (!_tools.TryAdd(publicName, new McpTool(publicName, server.Name, definition, session)))
                        logger.LogWarning("Skipping duplicate MCP tool name {ToolName}", publicName);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Could not start MCP server {ServerName}", server.Name);
            }
        }
    }

    public bool TryGetTool(string name, out IAgentTool tool)
    {
        if (_tools.TryGetValue(name, out var found))
        {
            tool = found;
            return true;
        }

        tool = null!;
        return false;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var session in _sessions)
            await session.DisposeAsync();
        _sessions.Clear();
        _tools.Clear();
    }

    public ValueTask DisposeAsync() => new(StopAsync(CancellationToken.None));

    private static string MakePublicName(string serverName, string toolName)
    {
        static string Clean(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_'));
        return $"mcp_{Clean(serverName)}_{Clean(toolName)}";
    }

    private sealed class McpTool(
        string name,
        string serverName,
        McpToolDescription description,
        McpSession session) : IAgentTool
    {
        public string Name => name;
        public string Description => $"MCP server '{serverName}': {description.Description}";
        public JsonElement Parameters => description.InputSchema;
        public Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken) =>
            session.CallToolAsync(description.Name, arguments, cancellationToken);
    }

    private sealed class McpSession : IAsyncDisposable
    {
        private readonly McpServerConfiguration _configuration;
        private readonly ILogger _logger;
        private readonly Process _process;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private int _requestId;

        public McpSession(McpServerConfiguration configuration, ILogger logger)
        {
            _configuration = configuration;
            _logger = logger;
            var startInfo = new ProcessStartInfo(configuration.Command)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            foreach (var argument in configuration.Arguments)
                startInfo.ArgumentList.Add(argument);
            foreach (var pair in configuration.Environment)
                startInfo.Environment[pair.Key] = pair.Value;
            _process = new Process { StartInfo = startInfo };
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (!_process.Start())
                throw new InvalidOperationException($"MCP process '{_configuration.Name}' failed to start.");

            _ = DrainStandardErrorAsync();
            using var initialize = await SendRequestAsync("initialize", new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "ScrapAgent", version = "1.0.0" }
            }, cancellationToken);
            await SendNotificationAsync("notifications/initialized", new { }, cancellationToken);
        }

        public async Task<IReadOnlyList<McpToolDescription>> ListToolsAsync(CancellationToken cancellationToken)
        {
            using var response = await SendRequestAsync("tools/list", new { }, cancellationToken);
            if (!response.RootElement.TryGetProperty("result", out var result) ||
                !result.TryGetProperty("tools", out var tools) || tools.ValueKind != JsonValueKind.Array)
                return [];

            return tools.EnumerateArray()
                .Select(tool => new McpToolDescription(
                    tool.GetProperty("name").GetString() ?? string.Empty,
                    tool.TryGetProperty("description", out var description) ? description.GetString() ?? string.Empty : string.Empty,
                    tool.TryGetProperty("inputSchema", out var schema)
                        ? schema.Clone()
                        : JsonDocument.Parse("{\"type\":\"object\",\"properties\":{}} ").RootElement.Clone()))
                .Where(tool => !string.IsNullOrWhiteSpace(tool.Name))
                .ToArray();
        }

        public async Task<string> CallToolAsync(string name, JsonElement arguments, CancellationToken cancellationToken)
        {
            using var response = await SendRequestAsync("tools/call", new { name, arguments }, cancellationToken);
            if (!response.RootElement.TryGetProperty("result", out var result))
                return "MCP server returned an empty result.";

            if (result.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
            {
                var text = content.EnumerateArray()
                    .Where(item => item.TryGetProperty("text", out _))
                    .Select(item => item.GetProperty("text").GetString())
                    .Where(item => item is not null);
                var joined = string.Join(Environment.NewLine, text);
                if (!string.IsNullOrWhiteSpace(joined))
                    return Limit(joined, 32_000);
            }

            return Limit(result.GetRawText(), 32_000);
        }

        private async Task<JsonDocument> SendRequestAsync(string method, object parameters, CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                EnsureRunning();
                var id = Interlocked.Increment(ref _requestId);
                var request = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = parameters });
                await _process.StandardInput.WriteLineAsync(request.AsMemory(), cancellationToken);
                await _process.StandardInput.FlushAsync(cancellationToken);

                while (true)
                {
                    var line = await _process.StandardOutput.ReadLineAsync(cancellationToken);
                    if (line is null)
                        throw new EndOfStreamException($"MCP server '{_configuration.Name}' closed its output.");
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    JsonDocument message;
                    try
                    {
                        message = JsonDocument.Parse(line);
                    }
                    catch (JsonException)
                    {
                        _logger.LogDebug("Ignoring non-JSON stdout from MCP server {ServerName}", _configuration.Name);
                        continue;
                    }

                    using (message)
                    {
                        var root = message.RootElement;
                        if (!root.TryGetProperty("id", out var responseId) || responseId.GetInt32() != id)
                            continue;
                        if (root.TryGetProperty("error", out var error))
                            throw new InvalidOperationException($"MCP error: {error.GetRawText()}");
                        return JsonDocument.Parse(root.GetRawText());
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task SendNotificationAsync(string method, object parameters, CancellationToken cancellationToken)
        {
            EnsureRunning();
            var notification = JsonSerializer.Serialize(new { jsonrpc = "2.0", method, @params = parameters });
            await _process.StandardInput.WriteLineAsync(notification.AsMemory(), cancellationToken);
            await _process.StandardInput.FlushAsync(cancellationToken);
        }

        private void EnsureRunning()
        {
            if (_process.HasExited)
                throw new InvalidOperationException($"MCP server '{_configuration.Name}' exited with code {_process.ExitCode}.");
        }

        private async Task DrainStandardErrorAsync()
        {
            try
            {
                while (await _process.StandardError.ReadLineAsync() is { } line)
                    _logger.LogDebug("MCP {ServerName}: {Message}", _configuration.Name, line);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        public ValueTask DisposeAsync()
        {
            try
            {
                if (!_process.HasExited)
                    _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
            _process.Dispose();
            _gate.Dispose();
            return ValueTask.CompletedTask;
        }

        private static string Limit(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];
    }

    private sealed record McpToolDescription(string Name, string Description, JsonElement InputSchema);
}
