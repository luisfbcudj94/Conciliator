using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Common;
using Conciliator.Domain.Entities;
using Conciliator.Infrastructure.CosmosDb;

namespace Conciliator.Infrastructure.Audit;

/// <summary>
/// Records immutable audit entries for every significant tenant action.
/// Fire-and-forget by default — audit failures never block the main operation.
/// </summary>
public sealed class AuditService
{
    private readonly CosmosDbContext _cosmos;
    private readonly ILogger<AuditService> _logger;

    public AuditService(CosmosDbContext cosmos, ILogger<AuditService> logger)
    {
        _cosmos = cosmos;
        _logger = logger;
    }

    public async Task RecordAsync(ITenantContext tenant, string action, string resourceType,
        string? resourceId = null, string? details = null, string? ipAddress = null)
    {
        try
        {
            var entry = new AuditEntry
            {
                TenantId = tenant.TenantId,
                UserId = tenant.UserId,
                UserEmail = tenant.Email,
                Action = action,
                ResourceType = resourceType,
                ResourceId = resourceId,
                Details = details,
                IpAddress = ipAddress,
            };

            var container = await _cosmos.GetContainerAsync("audit-log");
            await container.CreateItemAsync(entry, new PartitionKey(entry.TenantId));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record audit entry: {Action} {ResourceType}", action, resourceType);
        }
    }

    /// <summary>Fire-and-forget variant — does not await, never throws.</summary>
    public void Record(ITenantContext tenant, string action, string resourceType,
        string? resourceId = null, string? details = null)
    {
        _ = Task.Run(() => RecordAsync(tenant, action, resourceType, resourceId, details));
    }

    public async Task<List<AuditEntry>> GetRecentAsync(string tenantId, int count = 50, CancellationToken ct = default)
    {
        var container = await _cosmos.GetContainerAsync("audit-log");
        var query = container.GetItemLinqQueryable<AuditEntry>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(tenantId) })
            .Where(a => a.TenantId == tenantId)
            .OrderByDescending(a => a.Timestamp)
            .Take(count);

        var iterator = query.ToFeedIterator();
        var results = new List<AuditEntry>();

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        return results;
    }

    public async Task<List<AuditEntry>> SearchAsync(string tenantId, string? action = null,
        string? resourceType = null, DateTime? from = null, DateTime? to = null,
        int page = 1, int pageSize = 50, CancellationToken ct = default)
    {
        var container = await _cosmos.GetContainerAsync("audit-log");
        var baseQuery = container.GetItemLinqQueryable<AuditEntry>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(tenantId) })
            .Where(a => a.TenantId == tenantId);

        if (!string.IsNullOrEmpty(action))
            baseQuery = baseQuery.Where(a => a.Action == action);

        if (!string.IsNullOrEmpty(resourceType))
            baseQuery = baseQuery.Where(a => a.ResourceType == resourceType);

        if (from.HasValue)
            baseQuery = baseQuery.Where(a => a.Timestamp >= from.Value);

        if (to.HasValue)
            baseQuery = baseQuery.Where(a => a.Timestamp <= to.Value);

        var query = baseQuery
            .OrderByDescending(a => a.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize);

        var iterator = query.ToFeedIterator();
        var results = new List<AuditEntry>();

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        return results;
    }
}
