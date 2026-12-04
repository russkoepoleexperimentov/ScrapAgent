using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ScrapAgent.AgentKernel.Observability;

public static class AgentDiagnostics
{
    public static readonly ActivitySource ActivitySource = new("ScrapAgent.AgentKernel", "1.0.0");
    public static readonly Meter Meter = new("ScrapAgent.AgentKernel", "1.0.0");
    private static readonly Counter<long> TurnCounter = Meter.CreateCounter<long>("scrapagent.turns");
    private static readonly Counter<long> LlmRequestCounter = Meter.CreateCounter<long>("scrapagent.llm.requests");
    private static readonly Counter<long> InputTokenCounter = Meter.CreateCounter<long>("scrapagent.llm.input_tokens", "tokens");
    private static readonly Counter<long> OutputTokenCounter = Meter.CreateCounter<long>("scrapagent.llm.output_tokens", "tokens");
    private static readonly Counter<long> ToolCounter = Meter.CreateCounter<long>("scrapagent.tool.calls");
    private static long _turns;
    private static long _llmRequests;
    private static long _inputTokens;
    private static long _outputTokens;
    private static long _toolCalls;
    private static long _failedTools;
    private static long _estimatedCostMicros;

    public static void RecordTurn()
    {
        Interlocked.Increment(ref _turns);
        TurnCounter.Add(1);
    }

    public static void RecordLlm(int inputTokens, int outputTokens, decimal? cost)
    {
        Interlocked.Increment(ref _llmRequests);
        Interlocked.Add(ref _inputTokens, inputTokens);
        Interlocked.Add(ref _outputTokens, outputTokens);
        if (cost is { } amount) Interlocked.Add(ref _estimatedCostMicros, (long)decimal.Round(amount * 1_000_000m, 0));
        LlmRequestCounter.Add(1);
        InputTokenCounter.Add(inputTokens);
        OutputTokenCounter.Add(outputTokens);
    }

    public static void RecordTool(bool success)
    {
        Interlocked.Increment(ref _toolCalls);
        if (!success) Interlocked.Increment(ref _failedTools);
        ToolCounter.Add(1);
    }

    public static string RenderPrometheus() =>
        "# TYPE scrapagent_turns_total counter\nscrapagent_turns_total " + Interlocked.Read(ref _turns) +
        "\n# TYPE scrapagent_llm_requests_total counter\nscrapagent_llm_requests_total " + Interlocked.Read(ref _llmRequests) +
        "\n# TYPE scrapagent_llm_input_tokens_total counter\nscrapagent_llm_input_tokens_total " + Interlocked.Read(ref _inputTokens) +
        "\n# TYPE scrapagent_llm_output_tokens_total counter\nscrapagent_llm_output_tokens_total " + Interlocked.Read(ref _outputTokens) +
        "\n# TYPE scrapagent_tool_calls_total counter\nscrapagent_tool_calls_total " + Interlocked.Read(ref _toolCalls) +
        "\n# TYPE scrapagent_tool_failures_total counter\nscrapagent_tool_failures_total " + Interlocked.Read(ref _failedTools) +
        "\n# TYPE scrapagent_litellm_reported_cost_total counter\nscrapagent_litellm_reported_cost_total " +
        (Interlocked.Read(ref _estimatedCostMicros) / 1_000_000m).ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n";
}
