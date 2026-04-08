using System.Text;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;

namespace Conciliator.Functions.Orchestrators;

public class ReconciliationQueueTrigger
{
    private readonly ILogger<ReconciliationQueueTrigger> _logger;

    public ReconciliationQueueTrigger(ILogger<ReconciliationQueueTrigger> logger)
    {
        _logger = logger;
    }

    [Function(nameof(StartReconciliationFromQueue))]
    public async Task StartReconciliationFromQueue(
        [QueueTrigger("reconciliation-queue")] string messageBase64,
        [DurableClient] DurableTaskClient client)
    {
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(messageBase64));
        var message = JsonSerializer.Deserialize<ReconciliationQueueMessage>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (message is null)
        {
            _logger.LogError("Failed to deserialize queue message");
            return;
        }

        _logger.LogInformation("Starting orchestration for job {JobId}", message.JobId);

        var instanceId = await client.ScheduleNewOrchestrationInstanceAsync(
            nameof(ReconciliationOrchestrator.ReconciliationOrchestration),
            message);

        _logger.LogInformation("Started orchestration {InstanceId} for job {JobId}", instanceId, message.JobId);
    }
}
