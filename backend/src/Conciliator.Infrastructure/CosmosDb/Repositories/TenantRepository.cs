using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Infrastructure.CosmosDb.Repositories;

public class TenantRepository : ITenantRepository
{
    private readonly CosmosDbContext _context;
    private readonly ILogger<TenantRepository> _logger;

    public TenantRepository(CosmosDbContext context, ILogger<TenantRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<Tenant?> GetAsync(string tenantId, CancellationToken ct = default)
    {
        try
        {
            var container = await _context.GetContainerAsync("tenants");
            var response = await container.ReadItemAsync<Tenant>(tenantId, new PartitionKey(tenantId), cancellationToken: ct);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task CreateAsync(Tenant tenant, CancellationToken ct = default)
    {
        tenant.TenantId = tenant.Id;
        var container = await _context.GetContainerAsync("tenants");
        await container.CreateItemAsync(tenant, new PartitionKey(tenant.TenantId), cancellationToken: ct);
    }

    public async Task UpdateAsync(Tenant tenant, CancellationToken ct = default)
    {
        tenant.UpdatedAt = DateTime.UtcNow;
        var container = await _context.GetContainerAsync("tenants");
        await container.UpsertItemAsync(tenant, new PartitionKey(tenant.TenantId), cancellationToken: ct);
    }
}

public class TenantUserRepository : ITenantUserRepository
{
    private readonly CosmosDbContext _context;
    private readonly ILogger<TenantUserRepository> _logger;

    public TenantUserRepository(CosmosDbContext context, ILogger<TenantUserRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<TenantUser?> GetByUserIdAsync(string userId, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("tenant-users");
        var query = container.GetItemLinqQueryable<TenantUser>(allowSynchronousQueryExecution: false)
            .Where(u => u.UserId == userId && u.IsActive);

        var iterator = query.ToFeedIterator();
        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            var result = response.FirstOrDefault();
            if (result is not null) return result;
        }

        return null;
    }

    public async Task<List<TenantUser>> GetByTenantAsync(string tenantId, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("tenant-users");
        var query = container.GetItemLinqQueryable<TenantUser>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(tenantId) })
            .Where(u => u.TenantId == tenantId);

        var iterator = query.ToFeedIterator();
        var results = new List<TenantUser>();

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        return results;
    }

    public async Task CreateAsync(TenantUser user, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("tenant-users");
        await container.CreateItemAsync(user, new PartitionKey(user.TenantId), cancellationToken: ct);
    }

    public async Task UpdateAsync(TenantUser user, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("tenant-users");
        await container.UpsertItemAsync(user, new PartitionKey(user.TenantId), cancellationToken: ct);
    }

    public async Task DeleteAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("tenant-users");
        await container.DeleteItemAsync<TenantUser>(id, new PartitionKey(tenantId), cancellationToken: ct);
    }
}

public class UsageRepository : IUsageRepository
{
    private readonly CosmosDbContext _context;

    public UsageRepository(CosmosDbContext context)
    {
        _context = context;
    }

    public async Task<UsageRecord?> GetAsync(string tenantId, string period, CancellationToken ct = default)
    {
        try
        {
            var container = await _context.GetContainerAsync("usage");
            var id = UsageRecord.BuildId(tenantId, period);
            var response = await container.ReadItemAsync<UsageRecord>(id, new PartitionKey(tenantId), cancellationToken: ct);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task UpsertAsync(UsageRecord record, CancellationToken ct = default)
    {
        record.Id = UsageRecord.BuildId(record.TenantId, record.Period);
        record.UpdatedAt = DateTime.UtcNow;
        var container = await _context.GetContainerAsync("usage");
        await container.UpsertItemAsync(record, new PartitionKey(record.TenantId), cancellationToken: ct);
    }
}
