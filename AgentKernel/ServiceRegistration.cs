using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ScrapAgent.AgentKernel.Configuration;
using ScrapAgent.AgentKernel.Context;
using ScrapAgent.AgentKernel.Contracts;
using ScrapAgent.AgentKernel.Llm;
using ScrapAgent.AgentKernel.Memory;
using ScrapAgent.AgentKernel.Runtime;
using ScrapAgent.AgentKernel.Tools;

namespace ScrapAgent.AgentKernel;

public static class ServiceRegistration
{
    public static IServiceCollection AddAgentKernel(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AgentOptions>(configuration.GetSection(AgentOptions.SectionName));
        services.AddHttpClient<ILlmGateway, LiteLlmGatewayClient>();
        services.AddHttpClient<IEmbeddingClient, LiteLlmEmbeddingClient>();
        services.AddSingleton<VectorMemoryStore>();
        services.AddSingleton<InstructionContextProvider>();
        services.AddSingleton<JsonConversationHistoryStore>();
        services.AddSingleton<McpServerManager>();
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<McpServerManager>());

        services.AddSingleton<IAgentTool, ListWorkspaceTool>();
        services.AddSingleton<IAgentTool, ReadWorkspaceFileTool>();
        services.AddSingleton<IAgentTool, WriteWorkspaceFileTool>();
        services.AddSingleton<IAgentTool, DockerPowerShellTool>();
        services.AddSingleton<IAgentTool, RememberMemoryTool>();
        services.AddSingleton<IAgentTool, SearchMemoryTool>();
        services.AddSingleton<AgentToolRegistry>();
        services.AddSingleton<IAgentToolRegistry>(provider => provider.GetRequiredService<AgentToolRegistry>());
        services.AddSingleton<AgentRuntime>();
        services.AddSingleton<IAgentRuntime>(provider => provider.GetRequiredService<AgentRuntime>());
        return services;
    }
}
