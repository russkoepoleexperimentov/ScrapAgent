using System.Text.Json;
using ScrapAgent.AgentKernel.Llm;

namespace ScrapAgent.AgentKernel.Tools;

public interface IAgentTool
{
    string Name { get; }
    string Description { get; }
    JsonElement Parameters { get; }
    bool RequiresApproval(JsonElement arguments) => true;
    Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken);
}

public interface IAgentToolRegistry
{
    IReadOnlyList<ChatTool> Definitions { get; }
    bool TryGet(string name, out IAgentTool tool);
}

public sealed class AgentToolRegistry(IEnumerable<IAgentTool> tools, McpServerManager mcpServers) : IAgentToolRegistry
{
    private readonly Dictionary<string, IAgentTool> _tools = tools.ToDictionary(x => x.Name, StringComparer.Ordinal);

    public IReadOnlyList<ChatTool> Definitions => _tools.Values
        .Concat(mcpServers.Tools)
        .Select(tool => new ChatTool
        {
            Function = new ChatFunction
            {
                Name = tool.Name,
                Description = tool.Description,
                Parameters = tool.Parameters
            }
        }).ToArray();

    public bool TryGet(string name, out IAgentTool tool) =>
        _tools.TryGetValue(name, out tool!) || mcpServers.TryGetTool(name, out tool!);
}
