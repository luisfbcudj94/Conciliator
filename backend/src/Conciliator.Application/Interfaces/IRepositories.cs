using Conciliator.Domain.Entities;

namespace Conciliator.Application.Interfaces;

public interface IJobRepository
{
    Task<ReconciliationJob> GetAsync(string id, CancellationToken ct = default);
    Task<List<ReconciliationJob>> GetRecentAsync(int count = 20, CancellationToken ct = default);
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
    Task<List<ReconciliationRule>> GetAllAsync(CancellationToken ct = default);
    Task<ReconciliationRule?> GetAsync(string id, CancellationToken ct = default);
    Task CreateAsync(ReconciliationRule rule, CancellationToken ct = default);
    Task UpdateAsync(ReconciliationRule rule, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
}

public interface IFileRepository
{
    Task CreateAsync(FileUpload file, CancellationToken ct = default);
    Task<FileUpload?> GetAsync(string id, CancellationToken ct = default);
    Task<List<FileUpload>> GetByJobIdAsync(string jobId, CancellationToken ct = default);
}
