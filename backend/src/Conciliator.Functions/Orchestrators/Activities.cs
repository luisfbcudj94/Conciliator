using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Engine;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Functions.Orchestrators;

public class Activities
{
    public record UpdateJobStatusInput(string JobId, JobStatus Status);
    public record UpdateJobChunksInput(string JobId, int TotalChunks);
    public record CompleteJobInput(string JobId, int MatchedCount, int UnmatchedCount, int PartialMatchCount);
    public record FailJobInput(string JobId, string Error);

    private readonly IJobRepository _jobRepo;
    private readonly IMatchRepository _matchRepo;
    private readonly IRuleRepository _ruleRepo;
    private readonly IBlobStorageService _blobStorage;
    private readonly IFileStreamParser _parser;
    private readonly IReconciliationEngine _engine;
    private readonly ILogger<Activities> _logger;

    public Activities(
        IJobRepository jobRepo,
        IMatchRepository matchRepo,
        IRuleRepository ruleRepo,
        IBlobStorageService blobStorage,
        IFileStreamParser parser,
        IReconciliationEngine engine,
        ILogger<Activities> logger)
    {
        _jobRepo = jobRepo;
        _matchRepo = matchRepo;
        _ruleRepo = ruleRepo;
        _blobStorage = blobStorage;
        _parser = parser;
        _engine = engine;
        _logger = logger;
    }

    [Function(nameof(UpdateJobStatusActivity))]
    public async Task UpdateJobStatusActivity([ActivityTrigger] UpdateJobStatusInput input)
    {
        var job = await _jobRepo.GetAsync(input.JobId);
        job.Status = input.Status;
        await _jobRepo.UpdateAsync(job);
    }

    [Function(nameof(UpdateJobChunksActivity))]
    public async Task UpdateJobChunksActivity([ActivityTrigger] UpdateJobChunksInput input)
    {
        var job = await _jobRepo.GetAsync(input.JobId);
        job.TotalChunks = input.TotalChunks;
        await _jobRepo.UpdateAsync(job);
    }

    [Function(nameof(ReconcileChunkActivity))]
    public async Task<ReconcileChunkResult> ReconcileChunkActivity([ActivityTrigger] ReconcileChunkInput input)
    {
        _logger.LogInformation("Processing chunk {ChunkIndex} for job {JobId} (rows {Start}-{End})",
            input.ChunkIndex, input.JobId, input.SourceStartRow, input.SourceEndRow);

        // Parse source chunk
        using var sourceStream = await _blobStorage.DownloadAsync("source-files", input.SourceBlobPath);
        var sourceRecords = await _parser.ParseChunkAsync(sourceStream, input.SourceFileType, input.SourceStartRow, input.SourceEndRow);

        // Parse target chunk (full target for matching)
        using var targetStream = await _blobStorage.DownloadAsync("target-files", input.TargetBlobPath);
        var targetRecords = await _parser.ParseChunkAsync(targetStream, input.TargetFileType, input.TargetStartRow, input.TargetEndRow);

        // Get rules
        var allRules = await _ruleRepo.GetAllAsync();
        var rules = input.RuleIds.Count > 0
            ? allRules.Where(r => input.RuleIds.Contains(r.Id)).ToList()
            : allRules;

        // Reconcile
        var result = _engine.ReconcileChunk(sourceRecords, targetRecords, rules, input.JobId);

        // Persist matches
        if (result.Matches.Count > 0)
        {
            await _matchRepo.BulkInsertAsync(result.Matches);
        }

        // Update job progress
        var job = await _jobRepo.GetAsync(input.JobId);
        job.ProcessedChunks++;
        job.Progress = job.TotalChunks > 0 ? (double)job.ProcessedChunks / job.TotalChunks * 100 : 0;
        await _jobRepo.UpdateAsync(job);

        return new ReconcileChunkResult
        {
            ChunkIndex = input.ChunkIndex,
            MatchedCount = result.MatchedCount,
            UnmatchedCount = result.UnmatchedCount,
            PartialMatchCount = result.PartialMatchCount,
            TotalProcessed = sourceRecords.Count,
        };
    }

    [Function(nameof(CompleteJobActivity))]
    public async Task CompleteJobActivity([ActivityTrigger] CompleteJobInput input)
    {
        var job = await _jobRepo.GetAsync(input.JobId);
        job.Status = JobStatus.Completed;
        job.MatchedCount = input.MatchedCount;
        job.UnmatchedCount = input.UnmatchedCount;
        job.PartialMatchCount = input.PartialMatchCount;
        job.Progress = 100;
        job.CompletedAt = DateTime.UtcNow;
        job.ProcessingTimeMs = (long)(DateTime.UtcNow - job.CreatedAt).TotalMilliseconds;
        await _jobRepo.UpdateAsync(job);
    }

    [Function(nameof(FailJobActivity))]
    public async Task FailJobActivity([ActivityTrigger] FailJobInput input)
    {
        var job = await _jobRepo.GetAsync(input.JobId);
        job.Status = JobStatus.Failed;
        job.Error = input.Error;
        job.CompletedAt = DateTime.UtcNow;
        await _jobRepo.UpdateAsync(job);
    }
}
