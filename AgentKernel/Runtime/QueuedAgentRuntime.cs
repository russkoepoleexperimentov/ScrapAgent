using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScrapAgent.AgentKernel.Contracts;

namespace ScrapAgent.AgentKernel.Runtime;

/// <summary>Single shared FIFO for requests from backend interfaces such as the Java HTTP client.</summary>
public sealed class QueuedAgentRuntime(
    AgentRuntime executor,
    ILogger<QueuedAgentRuntime> logger) : BackgroundService, IAgentRuntime
{
    private readonly Channel<WorkItem> _queue = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false,
        AllowSynchronousContinuations = false
    });

    public async IAsyncEnumerable<AgentEvent> SendAsync(
        AgentTurnRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var output = Channel.CreateUnbounded<AgentEvent>();
        await _queue.Writer.WriteAsync(new WorkItem(request, output.Writer, cancellationToken), cancellationToken);
        await foreach (var item in output.Reader.ReadAllAsync(cancellationToken))
            yield return item;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var work in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await foreach (var item in executor.SendAsync(work.Request, work.CancellationToken))
                    await work.Output.WriteAsync(item, stoppingToken);
            }
            catch (OperationCanceledException) when (work.CancellationToken.IsCancellationRequested || stoppingToken.IsCancellationRequested)
            {
                // The requesting interface disconnected or the backend is stopping.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Queued agent task failed for conversation {ConversationId}", work.Request.ConversationId);
                work.Output.TryWrite(new AgentFailure("queued_execution_error", "The queued agent task could not be completed."));
            }
            finally { work.Output.TryComplete(); }
        }
    }

    private sealed record WorkItem(AgentTurnRequest Request, ChannelWriter<AgentEvent> Output, CancellationToken CancellationToken);
}
