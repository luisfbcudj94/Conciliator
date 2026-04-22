using Conciliator.Domain.Entities;

namespace Conciliator.Application.Interfaces;

public interface IJobRepository
{
    Task<ReconciliationJob> GetAsync(string tenantId, string id, CancellationToken ct = default);
    Task<List<ReconciliationJob>> GetRecentAsync(string tenantId, int count = 20, CancellationToken ct = default);
    Task CreateAsync(ReconciliationJob job, CancellationToken ct = default);
    Task UpdateAsync(ReconciliationJob job, CancellationToken ct = default);
}

public interface IMatchRepository
{
    Task BulkInsertAsync(List<MatchRecord> matches, CancellationToken ct = default);
    Task<(List<MatchRecord> Items, int TotalCount)> GetByJobIdAsync(string jobId, string? statusFilter, int page, int pageSize, CancellationToken ct = default);
}

public interface IRuleRepository
{
    Task<List<ReconciliationRule>> GetAllAsync(string tenantId, CancellationToken ct = default);
    Task<ReconciliationRule?> GetAsync(string tenantId, string id, CancellationToken ct = default);
    Task CreateAsync(ReconciliationRule rule, CancellationToken ct = default);
    Task UpdateAsync(ReconciliationRule rule, CancellationToken ct = default);
    Task DeleteAsync(string tenantId, string id, CancellationToken ct = default);
}

public interface IFileRepository
{
    Task CreateAsync(FileUpload file, CancellationToken ct = default);
    Task<FileUpload?> GetAsync(string tenantId, string id, CancellationToken ct = default);
    Task<List<FileUpload>> GetByJobIdAsync(string tenantId, string jobId, CancellationToken ct = default);
}

public interface ITenantRepository
{
    Task<Tenant?> GetAsync(string tenantId, CancellationToken ct = default);
    Task CreateAsync(Tenant tenant, CancellationToken ct = default);
    Task UpdateAsync(Tenant tenant, CancellationToken ct = default);
}

public interface ITenantUserRepository
{
    Task<TenantUser?> GetByUserIdAsync(string userId, CancellationToken ct = default);
    Task<List<TenantUser>> GetByTenantAsync(string tenantId, CancellationToken ct = default);
    Task CreateAsync(TenantUser user, CancellationToken ct = default);
    Task UpdateAsync(TenantUser user, CancellationToken ct = default);
    Task DeleteAsync(string tenantId, string id, CancellationToken ct = default);
}

public interface IUsageRepository
{
    Task<UsageRecord?> GetAsync(string tenantId, string period, CancellationToken ct = default);
    Task UpsertAsync(UsageRecord record, CancellationToken ct = default);
}
