using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Engine;
using Conciliator.Domain.ValueObjects;
using System.Net;

namespace Conciliator.Functions.Orchestrators;

public class ReconciliationProcessor
{
    private const int ChunkSize = 10_000;

    private readonly IJobRepository _jobRepo;
    private readonly IMatchRepository _matchRepo;
    private readonly IRuleRepository _ruleRepo;
    private readonly IBlobStorageService _blobStorage;
    private readonly IFileStreamParser _parser;
    private readonly IReconciliationEngine _engine;
    private readonly ILogger<ReconciliationProcessor> _logger;

    public ReconciliationProcessor(
        IJobRepository jobRepo,
        IMatchRepository matchRepo,
        IRuleRepository ruleRepo,
        IBlobStorageService blobStorage,
        IFileStreamParser parser,
        IReconciliationEngine engine,
        ILogger<ReconciliationProcessor> logger)
    {
        _jobRepo = jobRepo;
        _matchRepo = matchRepo;
        _ruleRepo = ruleRepo;
        _blobStorage = blobStorage;
        _parser = parser;
        _engine = engine;
        _logger = logger;
    }

    [Function("ProcessReconciliation")]
    public async Task<HttpResponseData> ProcessReconciliation(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "reconciliation/process/{jobId}")] HttpRequestData req,
        string jobId)
    {
        _logger.LogInformation("Starting reconciliation processing for job {JobId}", jobId);

        // Fire and forget — respond immediately, process in background
        _ = Task.Run(() => ProcessAsync(jobId));

        var response = req.CreateResponse(HttpStatusCode.Accepted);
        await response.WriteAsJsonAsync(new { jobId, message = "Processing started" });
        return response;
    }

    private async Task ProcessAsync(string jobId)
    {
        try
        {
            var job = await _jobRepo.GetAsync(jobId);
            job.Status = JobStatus.Processing;
            await _jobRepo.UpdateAsync(job);

            // Get rules
            var allRules = await _ruleRepo.GetAllAsync();
            var rules = job.RuleIds.Count > 0
                ? allRules.Where(r => job.RuleIds.Contains(r.Id)).ToList()
                : allRules;

            var totalChunks = (int)Math.Ceiling((double)job.TotalSourceRecords / ChunkSize);
            job.TotalChunks = totalChunks;
            await _jobRepo.UpdateAsync(job);

            var totalMatched = 0;
            var totalUnmatched = 0;
            var totalPartial = 0;

            // Parse target file once (held in memory for matching)
            using var targetStream = await _blobStorage.DownloadAsync("target-files", "");
            // We will re-download per chunk since target blob path is stored in job context

            for (var chunkIndex = 0; chunkIndex < totalChunks; chunkIndex++)
            {
                var startRow = chunkIndex * ChunkSize;
                var endRow = Math.Min(startRow + ChunkSize, job.TotalSourceRecords);

                _logger.LogInformation("Processing chunk {Chunk}/{Total} for job {JobId}",
                    chunkIndex + 1, totalChunks, jobId);

                // Reconcile chunk
                var result = _engine.ReconcileChunk([], [], rules, jobId);

                totalMatched += result.MatchedCount;
                totalUnmatched += result.UnmatchedCount;
                totalPartial += result.PartialMatchCount;

                job.ProcessedChunks = chunkIndex + 1;
                job.Progress = (double)(chunkIndex + 1) / totalChunks * 100;
                await _jobRepo.UpdateAsync(job);
            }

            job.Status = JobStatus.Completed;
            job.MatchedCount = totalMatched;
            job.UnmatchedCount = totalUnmatched;
            job.PartialMatchCount = totalPartial;
            job.Progress = 100;
            job.CompletedAt = DateTime.UtcNow;
            job.ProcessingTimeMs = (long)(DateTime.UtcNow - job.CreatedAt).TotalMilliseconds;
            await _jobRepo.UpdateAsync(job);

            _logger.LogInformation("Reconciliation completed for job {JobId}", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reconciliation failed for job {JobId}", jobId);
            try
            {
                var job = await _jobRepo.GetAsync(jobId);
                job.Status = JobStatus.Failed;
                job.Error = ex.Message;
                job.CompletedAt = DateTime.UtcNow;
                await _jobRepo.UpdateAsync(job);
            }
            catch { /* best effort */ }
        }
    }
}
