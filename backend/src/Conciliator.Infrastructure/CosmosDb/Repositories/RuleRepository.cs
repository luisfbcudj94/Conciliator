using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Infrastructure.CosmosDb.Repositories;

public class RuleRepository : IRuleRepository
{
    private readonly CosmosDbContext _context;
    private readonly ILogger<RuleRepository> _logger;

    public RuleRepository(CosmosDbContext context, ILogger<RuleRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<ReconciliationRule>> GetAllAsync(CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("rules");
        var query = container.GetItemLinqQueryable<ReconciliationRule>()
            .OrderByDescending(r => r.Priority);

        var iterator = query.ToFeedIterator();
        var results = new List<ReconciliationRule>();

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        return results;
    }

    public async Task<ReconciliationRule?> GetAsync(string id, CancellationToken ct = default)
    {
        try
        {
            var container = await _context.GetContainerAsync("rules");
            var response = await container.ReadItemAsync<ReconciliationRule>(id, new PartitionKey(id), cancellationToken: ct);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task CreateAsync(ReconciliationRule rule, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("rules");
        await container.CreateItemAsync(rule, new PartitionKey(rule.Id), cancellationToken: ct);
    }

    public async Task UpdateAsync(ReconciliationRule rule, CancellationToken ct = default)
    {
        rule.UpdatedAt = DateTime.UtcNow;
        var container = await _context.GetContainerAsync("rules");
        await container.UpsertItemAsync(rule, new PartitionKey(rule.Id), cancellationToken: ct);
    }

    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("rules");
        await container.DeleteItemAsync<ReconciliationRule>(id, new PartitionKey(id), cancellationToken: ct);
    }
}
