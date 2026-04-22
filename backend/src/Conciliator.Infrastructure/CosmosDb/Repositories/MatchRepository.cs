using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;
using System.Net;

namespace Conciliator.Infrastructure.CosmosDb.Repositories;

public class MatchRepository : IMatchRepository
{
    private readonly CosmosDbContext _context;
    private readonly ILogger<MatchRepository> _logger;

    public MatchRepository(CosmosDbContext context, ILogger<MatchRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task BulkInsertAsync(List<MatchRecord> matches, CancellationToken ct = default)
    {
        if (matches.Count == 0) return;

        var container = await _context.GetContainerAsync("matches");

        // Use smaller transactional batches to reduce write pressure on local emulator.
        const int batchSize = 25;
        foreach (var group in matches.GroupBy(m => m.JobId))
        {
            var partitionKey = new PartitionKey(group.Key);
            var items = group.ToList();

            for (var i = 0; i < items.Count; i += batchSize)
            {
                var chunk = items.Skip(i).Take(batchSize).ToList();
                await ExecuteResilientUpsertChunkAsync(container, partitionKey, chunk, ct);
            }
        }

        _logger.LogInformation("Bulk inserted {Count} match records for job {JobId}", matches.Count, matches.First().JobId);
    }

    private async Task ExecuteTransactionalUpsertBatchAsync(
        Container container,
        PartitionKey partitionKey,
        List<MatchRecord> chunk,
        CancellationToken ct)
    {
        const int maxAttempts = 8;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                var batch = container.CreateTransactionalBatch(partitionKey);
                foreach (var item in chunk)
                {
                    batch.UpsertItem(item);
                }

                var response = await batch.ExecuteAsync(ct);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }

                var transient = IsTransientStatusCode(response.StatusCode);
                if (!transient || attempt == maxAttempts)
                {
                    throw new InvalidOperationException(
                        $"Cosmos transactional batch failed with status {(int)response.StatusCode} after {attempt} attempt(s).");
                }

                var delay = CalculateRetryDelay(attempt);
                _logger.LogWarning(
                    "Retrying transactional batch upsert. Status={StatusCode}, Attempt={Attempt}/{MaxAttempts}",
                    (int)response.StatusCode,
                    attempt + 1,
                    maxAttempts);

                await Task.Delay(delay, ct);
            }
            catch (CosmosException ex)
            {
                var transient = IsTransientStatusCode(ex.StatusCode);
                if (!transient || attempt == maxAttempts)
                {
                    throw;
                }

                var delay = CalculateRetryDelay(attempt);
                _logger.LogWarning(
                    ex,
                    "Retrying transactional batch upsert after Cosmos exception. Status={StatusCode}, Attempt={Attempt}/{MaxAttempts}",
                    (int)ex.StatusCode,
                    attempt + 1,
                    maxAttempts);

                await Task.Delay(delay, ct);
            }
        }
    }

    private async Task ExecuteResilientUpsertChunkAsync(
        Container container,
        PartitionKey partitionKey,
        List<MatchRecord> chunk,
        CancellationToken ct)
    {
        try
        {
            await ExecuteTransactionalUpsertBatchAsync(container, partitionKey, chunk, ct);
        }
        catch (Exception ex) when (chunk.Count > 1 && IsTransientWriteFailure(ex))
        {
            _logger.LogWarning(
                ex,
                "Transactional batch failed for chunk size {ChunkSize}. Falling back to single upserts.",
                chunk.Count);

            foreach (var item in chunk)
            {
                await ExecuteSingleUpsertAsync(container, partitionKey, item, ct);
            }
        }
    }

    private async Task ExecuteSingleUpsertAsync(
        Container container,
        PartitionKey partitionKey,
        MatchRecord item,
        CancellationToken ct)
    {
        const int maxAttempts = 8;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await container.UpsertItemAsync(item, partitionKey, cancellationToken: ct);
                return;
            }
            catch (CosmosException ex)
            {
                var transient = IsTransientStatusCode(ex.StatusCode);
                if (!transient || attempt == maxAttempts)
                {
                    throw;
                }

                var delay = CalculateRetryDelay(attempt);
                _logger.LogWarning(
                    ex,
                    "Retrying single upsert. Status={StatusCode}, Attempt={Attempt}/{MaxAttempts}",
                    (int)ex.StatusCode,
                    attempt + 1,
                    maxAttempts);

                await Task.Delay(delay, ct);
            }
        }
    }

    private static TimeSpan CalculateRetryDelay(int attempt)
    {
        var backoffMs = Math.Min(15_000, 500 * (int)Math.Pow(2, Math.Max(attempt - 1, 0)));
        return TimeSpan.FromMilliseconds(backoffMs);
    }

    private static bool IsTransientWriteFailure(Exception ex)
    {
        if (ex is CosmosException cosmosEx)
        {
            return IsTransientStatusCode(cosmosEx.StatusCode);
        }

        if (ex is InvalidOperationException invalidOp)
        {
            var message = invalidOp.Message;
            return message.Contains("status 408", StringComparison.OrdinalIgnoreCase)
                || message.Contains("RequestTimeout", StringComparison.OrdinalIgnoreCase)
                || message.Contains("status 429", StringComparison.OrdinalIgnoreCase)
                || message.Contains("TooManyRequests", StringComparison.OrdinalIgnoreCase)
                || message.Contains("status 503", StringComparison.OrdinalIgnoreCase)
                || message.Contains("ServiceUnavailable", StringComparison.OrdinalIgnoreCase)
                || message.Contains("status 504", StringComparison.OrdinalIgnoreCase)
                || message.Contains("GatewayTimeout", StringComparison.OrdinalIgnoreCase)
                || message.Contains("status 500", StringComparison.OrdinalIgnoreCase)
                || message.Contains("InternalServerError", StringComparison.OrdinalIgnoreCase)
                || message.Contains("status 502", StringComparison.OrdinalIgnoreCase)
                || message.Contains("BadGateway", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static bool IsTransientStatusCode(HttpStatusCode statusCode)
    {
        return statusCode == HttpStatusCode.RequestTimeout
            || statusCode == HttpStatusCode.TooManyRequests
            || statusCode == HttpStatusCode.ServiceUnavailable
            || statusCode == HttpStatusCode.GatewayTimeout
            || statusCode == HttpStatusCode.InternalServerError
            || statusCode == HttpStatusCode.BadGateway;
    }

    public async Task<(List<MatchRecord> Items, int TotalCount)> GetByJobIdAsync(
        string jobId, string? statusFilter, int page, int pageSize, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("matches");

        var queryText = "SELECT * FROM c WHERE c.jobId = @jobId";
        if (!string.IsNullOrEmpty(statusFilter) && Enum.TryParse<MatchStatus>(statusFilter, out var status))
        {
            queryText += " AND c.status = @status";
        }
        queryText += " ORDER BY c.createdAt DESC OFFSET @offset LIMIT @limit";

        var queryDef = new QueryDefinition(queryText)
            .WithParameter("@jobId", jobId)
            .WithParameter("@offset", (page - 1) * pageSize)
            .WithParameter("@limit", pageSize);

        if (!string.IsNullOrEmpty(statusFilter) && Enum.TryParse<MatchStatus>(statusFilter, out var s))
        {
            queryDef = queryDef.WithParameter("@status", (int)s);
        }

        var iterator = container.GetItemQueryIterator<MatchRecord>(queryDef,
            requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(jobId) });

        var results = new List<MatchRecord>();
        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        // Count query
        var countQueryText = "SELECT VALUE COUNT(1) FROM c WHERE c.jobId = @jobId";
        if (!string.IsNullOrEmpty(statusFilter) && Enum.TryParse<MatchStatus>(statusFilter, out _))
        {
            countQueryText += " AND c.status = @status";
        }

        var countDef = new QueryDefinition(countQueryText)
            .WithParameter("@jobId", jobId);

        if (!string.IsNullOrEmpty(statusFilter) && Enum.TryParse<MatchStatus>(statusFilter, out var sc))
        {
            countDef = countDef.WithParameter("@status", (int)sc);
        }

        var countIterator = container.GetItemQueryIterator<int>(countDef,
            requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(jobId) });

        var totalCount = 0;
        while (countIterator.HasMoreResults)
        {
            var response = await countIterator.ReadNextAsync(ct);
            totalCount = response.FirstOrDefault();
        }

        return (results, totalCount);
    }
}
