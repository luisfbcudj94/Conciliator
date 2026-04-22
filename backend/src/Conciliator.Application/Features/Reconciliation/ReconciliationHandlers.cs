using MediatR;
using Conciliator.Application.Common;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Application.Features.Reconciliation;

// --- Start Reconciliation ---

public record StartReconciliationCommand(
    string TenantId,
    string SourceFileId,
    string TargetFileId,
    string SourceFileName,
    string TargetFileName,
    string SourceBlobPath,
    string TargetBlobPath,
    string SourceFileType,
    string TargetFileType,
    int SourceRowCount,
    int TargetRowCount,
    List<string> RuleIds,
    List<ColumnMapping> ColumnMappings
) : IRequest<ReconciliationJob>;

public class StartReconciliationCommandHandler : IRequestHandler<StartReconciliationCommand, ReconciliationJob>
{
    private readonly IJobRepository _jobRepo;

    public StartReconciliationCommandHandler(IJobRepository jobRepo)
    {
        _jobRepo = jobRepo;
    }

    public async Task<ReconciliationJob> Handle(StartReconciliationCommand request, CancellationToken ct)
    {
        var job = new ReconciliationJob
        {
            TenantId = request.TenantId,
            SourceFileId = request.SourceFileId,
            TargetFileId = request.TargetFileId,
            SourceFileName = request.SourceFileName,
            TargetFileName = request.TargetFileName,
            Status = JobStatus.Queued,
            TotalSourceRecords = request.SourceRowCount,
            TotalTargetRecords = request.TargetRowCount,
            RuleIds = request.RuleIds,
            ColumnMappings = request.ColumnMappings,
        };

        await _jobRepo.CreateAsync(job, ct);

        return job;
    }
}

// --- Get Job Status ---

public record GetJobStatusQuery(string TenantId, string JobId) : IRequest<ReconciliationJob>;

public class GetJobStatusQueryHandler : IRequestHandler<GetJobStatusQuery, ReconciliationJob>
{
    private readonly IJobRepository _jobRepo;

    public GetJobStatusQueryHandler(IJobRepository jobRepo)
    {
        _jobRepo = jobRepo;
    }

    public async Task<ReconciliationJob> Handle(GetJobStatusQuery request, CancellationToken ct)
    {
        return await _jobRepo.GetAsync(request.TenantId, request.JobId, ct);
    }
}

// --- Get Matches ---

public record GetMatchesQuery(string JobId, string? StatusFilter, int Page = 1, int PageSize = 50) : IRequest<PaginatedResult<MatchRecord>>;

public class GetMatchesQueryHandler : IRequestHandler<GetMatchesQuery, PaginatedResult<MatchRecord>>
{
    private readonly IMatchRepository _matchRepo;

    public GetMatchesQueryHandler(IMatchRepository matchRepo)
    {
        _matchRepo = matchRepo;
    }

    public async Task<PaginatedResult<MatchRecord>> Handle(GetMatchesQuery request, CancellationToken ct)
    {
        var (items, totalCount) = await _matchRepo.GetByJobIdAsync(request.JobId, request.StatusFilter, request.Page, request.PageSize, ct);

        return new PaginatedResult<MatchRecord>
        {
            Items = items,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize,
        };
    }
}

// --- Get Recent Jobs ---

public record GetRecentJobsQuery(string TenantId, int Count = 20) : IRequest<List<ReconciliationJob>>;

public class GetRecentJobsQueryHandler : IRequestHandler<GetRecentJobsQuery, List<ReconciliationJob>>
{
    private readonly IJobRepository _jobRepo;

    public GetRecentJobsQueryHandler(IJobRepository jobRepo)
    {
        _jobRepo = jobRepo;
    }

    public async Task<List<ReconciliationJob>> Handle(GetRecentJobsQuery request, CancellationToken ct)
    {
        return await _jobRepo.GetRecentAsync(request.TenantId, request.Count, ct);
    }
}
