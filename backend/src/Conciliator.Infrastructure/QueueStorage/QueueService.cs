using System.Text.Json;
using Azure.Storage.Queues;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;

namespace Conciliator.Infrastructure.QueueStorage;

public class QueueService : IQueueService
{
    private readonly QueueServiceClient _client;
    private readonly ILogger<QueueService> _logger;

    public QueueService(QueueServiceClient client, ILogger<QueueService> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task EnqueueAsync<T>(string queueName, T message, CancellationToken ct = default)
    {
        var queueClient = _client.GetQueueClient(queueName);
        await queueClient.CreateIfNotExistsAsync(cancellationToken: ct);

        var json = JsonSerializer.Serialize(message);
        var base64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json));
        await queueClient.SendMessageAsync(base64, cancellationToken: ct);

        _logger.LogInformation("Enqueued message to {Queue}", queueName);
    }
}
