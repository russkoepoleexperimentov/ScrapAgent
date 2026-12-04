namespace ScrapAgent.AgentKernel.Configuration;

public sealed class AgentOptions
{
    public const string SectionName = "Agent";

    public string Model { get; set; } = "assistant-local";
    public string GatewayBaseUrl { get; set; } = "http://localhost:4000/v1/";
    public string? GatewayApiKey { get; set; }
    public string WorkspaceRoot { get; set; } = "./workspace";
    public string ConversationStoreDirectory { get; set; } = "data/conversations";
    public string MemoryStorePath { get; set; } = "data/memory/vector-index.json";
    public string EmbeddingModel { get; set; } = "memory-embedding";
    public int ShellTimeoutSeconds { get; set; } = 45;
    public int MaxToolRounds { get; set; } = 8;
    public int MaxHistoryMessages { get; set; } = 32;
    public int PreserveRecentMessages { get; set; } = 12;
    public int MaxInstructionCharacters { get; set; } = 24_000;
    public string OwnerId { get; set; } = "owner";
    public string SearchBaseUrl { get; set; } = "http://searxng:8080/";
    public string? GitHubToken { get; set; }
    public string GitHubApiBaseUrl { get; set; } = "https://api.github.com/";
    public string? ExternalCalendarIcsUrl { get; set; }
    public string CalendarStorePath { get; set; } = "data/calendar/events.json";
    public string ReminderStorePath { get; set; } = "data/reminders/reminders.json";
    public string? HomeAssistantBaseUrl { get; set; }
    public string? HomeAssistantToken { get; set; }
    public List<McpServerConfiguration> McpServers { get; set; } = [];
}

public sealed class McpServerConfiguration
{
    public string Name { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public List<string> Arguments { get; set; } = [];
    public Dictionary<string, string> Environment { get; set; } = new(StringComparer.Ordinal);
}
