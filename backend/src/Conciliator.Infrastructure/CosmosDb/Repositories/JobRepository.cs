using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Infrastructure.CosmosDb.Repositories;

public class JobRepository : IJobRepository
{
    private readonly CosmosDbContext _context;
    private readonly ILogger<JobRepository> _logger;

    public JobRepository(CosmosDbContext context, ILogger<JobRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ReconciliationJob> GetAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("reconciliation-jobs");
        var response = await container.ReadItemAsync<ReconciliationJob>(id, new PartitionKey(tenantId), cancellationToken: ct);
        return response.Resource;
    }

    public async Task<List<ReconciliationJob>> GetRecentAsync(string tenantId, int count = 20, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("reconciliation-jobs");
        var query = container.GetItemLinqQueryable<ReconciliationJob>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(tenantId) })
            .Where(j => j.TenantId == tenantId)
            .OrderByDescending(j => j.CreatedAt)
            .Take(count);

        var iterator = query.ToFeedIterator();
        var results = new List<ReconciliationJob>();

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        return results;
    }

    public async Task CreateAsync(ReconciliationJob job, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("reconciliation-jobs");
        await container.CreateItemAsync(job, new PartitionKey(job.TenantId), cancellationToken: ct);
    }

    public async Task UpdateAsync(ReconciliationJob job, CancellationToken ct = default)
    {
        job.UpdatedAt = DateTime.UtcNow;
        var container = await _context.GetContainerAsync("reconciliation-jobs");
        await container.UpsertItemAsync(job, new PartitionKey(job.TenantId), cancellationToken: ct);
    }
}
