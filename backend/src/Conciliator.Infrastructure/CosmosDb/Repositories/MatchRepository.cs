using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;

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

        // Batch in groups of 100 for efficiency
        const int batchSize = 100;
        for (int i = 0; i < matches.Count; i += batchSize)
        {
            var batch = matches.Skip(i).Take(batchSize).ToList();
            var tasks = batch.Select(m =>
                container.UpsertItemAsync(m, new PartitionKey(m.JobId), cancellationToken: ct));

            await Task.WhenAll(tasks);
        }

        _logger.LogInformation("Bulk inserted {Count} match records for job {JobId}", matches.Count, matches.First().JobId);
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
