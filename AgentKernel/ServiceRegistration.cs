using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ScrapAgent.AgentKernel.Configuration;
using ScrapAgent.AgentKernel.Calendar;
using ScrapAgent.AgentKernel.Context;
using ScrapAgent.AgentKernel.Contracts;
using ScrapAgent.AgentKernel.Llm;
using ScrapAgent.AgentKernel.Memory;
using ScrapAgent.AgentKernel.Reminders;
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
        services.AddHttpClient("web-search", client => client.Timeout = TimeSpan.FromSeconds(25));
        services.AddHttpClient("external-calendar", client => client.Timeout = TimeSpan.FromSeconds(20));
        services.AddHttpClient("github", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ScrapAgent/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        });
        services.AddHttpClient("home-assistant", client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddSingleton<VectorMemoryStore>();
        services.AddSingleton<PersonalCalendarStore>();
        services.AddSingleton<ReminderService>();
        services.AddHostedService<ReminderDispatcher>();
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
        services.AddSingleton<IAgentTool, WebSearchTool>();
        services.AddSingleton<IAgentTool, ReminderTool>();
        services.AddSingleton<IAgentTool, PersonalCalendarTool>();
        services.AddSingleton<IAgentTool, ExternalCalendarTool>();
        services.AddSingleton<IAgentTool, GitHubTool>();
        services.AddSingleton<IAgentTool, MarketplaceSearchTool>();
        services.AddSingleton<IAgentTool, HomeAssistantTool>();
        services.AddSingleton<AgentToolRegistry>();
        services.AddSingleton<IAgentToolRegistry>(provider => provider.GetRequiredService<AgentToolRegistry>());
        services.AddSingleton<AgentRuntime>();
        services.AddSingleton<QueuedAgentRuntime>();
        services.AddSingleton<IAgentRuntime>(provider => provider.GetRequiredService<QueuedAgentRuntime>());
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<QueuedAgentRuntime>());
        return services;
    }
}
