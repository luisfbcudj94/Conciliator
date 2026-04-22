using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Engine;
using Conciliator.Domain.ValueObjects;
using Conciliator.Infrastructure.Auth;
using System.Net;

namespace Conciliator.Functions.Orchestrators;

public class ReconciliationProcessor
{
    private const int ChunkSize = 10_000;

    private readonly IJobRepository _jobRepo;
    private readonly IFileRepository _fileRepo;
    private readonly IMatchRepository _matchRepo;
    private readonly IRuleRepository _ruleRepo;
    private readonly IBlobStorageService _blobStorage;
    private readonly IFileStreamParser _parser;
    private readonly IReconciliationEngine _engine;
    private readonly TenantContext _tenant;
    private readonly ILogger<ReconciliationProcessor> _logger;

    public ReconciliationProcessor(
        IJobRepository jobRepo,
        IFileRepository fileRepo,
        IMatchRepository matchRepo,
        IRuleRepository ruleRepo,
        IBlobStorageService blobStorage,
        IFileStreamParser parser,
        IReconciliationEngine engine,
        TenantContext tenant,
        ILogger<ReconciliationProcessor> logger)
    {
        _jobRepo = jobRepo;
        _fileRepo = fileRepo;
        _matchRepo = matchRepo;
        _ruleRepo = ruleRepo;
        _blobStorage = blobStorage;
        _parser = parser;
        _engine = engine;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("ProcessReconciliation")]
    public async Task<HttpResponseData> ProcessReconciliation(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "reconciliation/process/{jobId}")] HttpRequestData req,
        string jobId)
    {
        _logger.LogInformation("Starting reconciliation processing for job {JobId}", jobId);

        var tenantId = _tenant.TenantId;
        _ = Task.Run(() => ProcessAsync(tenantId, jobId));

        var response = req.CreateResponse(HttpStatusCode.Accepted);
        await response.WriteAsJsonAsync(new { jobId, message = "Processing started" });
        return response;
    }

    private async Task ProcessAsync(string tenantId, string jobId)
    {
        try
        {
            var job = await _jobRepo.GetAsync(tenantId, jobId);
            job.Status = JobStatus.Processing;
            job.Progress = 0;
            job.ProcessedChunks = 0;
            job.TotalChunks = 0;
            job.TotalSourceRecords = 0;
            job.TotalTargetRecords = 0;
            job.MatchedCount = 0;
            job.UnmatchedCount = 0;
            job.PartialMatchCount = 0;
            job.MatchResultRunId = $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
            job.ProcessingTimeMs = 0;
            job.Error = null;
            job.CompletedAt = null;
            await _jobRepo.UpdateAsync(job);

            var sourceFile = await _fileRepo.GetAsync(tenantId, job.SourceFileId);
            var targetFile = await _fileRepo.GetAsync(tenantId, job.TargetFileId);
            if (sourceFile is null || targetFile is null)
            {
                throw new InvalidOperationException("Source or target file metadata was not found.");
            }

            // Get rules
            var allRules = await _ruleRepo.GetAllAsync(tenantId);
            var rules = job.RuleIds.Count > 0
                ? allRules.Where(r => job.RuleIds.Contains(r.Id)).ToList()
                : allRules;

            if (rules.Count == 0 && job.ColumnMappings.Count > 0)
            {
                // Fall back to exact-match rules generated from selected column mappings.
                rules = BuildAutoRules(job.ColumnMappings);
            }

            if (rules.Count == 0)
            {
                throw new InvalidOperationException("No active reconciliation rules found. Configure rules or map columns before processing.");
            }

            var sourceRowCount = await ResolveRowCountAsync("source-files", sourceFile);
            var targetRowCount = await ResolveRowCountAsync("target-files", targetFile);

            using var targetStream = await _blobStorage.DownloadAsync("target-files", targetFile.BlobPath);
            var targetRecords = await _parser.ParseChunkAsync(targetStream, targetFile.FileType, 0, targetRowCount);

            job.TotalSourceRecords = sourceRowCount;
            job.TotalTargetRecords = targetRecords.Count;

            var totalChunks = Math.Max(1, (int)Math.Ceiling((double)Math.Max(sourceRowCount, 1) / ChunkSize));
            job.TotalChunks = totalChunks;
            await _jobRepo.UpdateAsync(job);

            var totalMatched = 0;
            var totalUnmatched = 0;
            var totalPartial = 0;

            for (var chunkIndex = 0; chunkIndex < totalChunks; chunkIndex++)
            {
                var startRow = chunkIndex * ChunkSize;
                var endRow = Math.Min(startRow + ChunkSize, sourceRowCount);

                using var sourceStream = await _blobStorage.DownloadAsync("source-files", sourceFile.BlobPath);
                var sourceChunk = await _parser.ParseChunkAsync(sourceStream, sourceFile.FileType, startRow, endRow);

                if (sourceChunk.Count == 0)
                {
                    break;
                }

                _logger.LogInformation("Processing chunk {Chunk}/{Total} for job {JobId}",
                    chunkIndex + 1, totalChunks, jobId);

                // Reconcile chunk
                var result = _engine.ReconcileChunk(sourceChunk, targetRecords, rules, jobId);
                await _matchRepo.BulkInsertAsync(result.Matches);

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
            job.ProcessedChunks = job.TotalChunks;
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
                var job = await _jobRepo.GetAsync(tenantId, jobId);
                job.Status = JobStatus.Failed;
                job.Error = ex.Message;
                job.CompletedAt = DateTime.UtcNow;
                await _jobRepo.UpdateAsync(job);
            }
            catch { /* best effort */ }
        }
    }

    private static List<Domain.Entities.ReconciliationRule> BuildAutoRules(List<Domain.Entities.ColumnMapping> mappings)
    {
        return mappings
            .Where(m => !string.IsNullOrWhiteSpace(m.SourceColumn) && !string.IsNullOrWhiteSpace(m.TargetColumn))
            .Select((mapping, index) =>
            {
                var purpose = string.Equals(mapping.Purpose, "compare", StringComparison.OrdinalIgnoreCase)
                    ? "compare"
                    : "key";

                return new Domain.Entities.ReconciliationRule
                {
                    Name = $"Auto ({purpose}): {mapping.SourceColumn} -> {mapping.TargetColumn}",
                    SourceField = mapping.SourceColumn,
                    TargetField = mapping.TargetColumn,
                    MatchType = Conciliator.Domain.ValueObjects.MatchType.Exact,
                    Priority = purpose == "key" ? 2000 - index : 500 - index,
                    IsActive = true,
                    Purpose = purpose,
                };
            })
            .ToList();
    }

    private async Task<int> ResolveRowCountAsync(string containerName, Domain.Entities.FileUpload file)
    {
        if (file.RowCount > 0)
        {
            return file.RowCount;
        }

        using var stream = await _blobStorage.DownloadAsync(containerName, file.BlobPath);
        var (rowCount, _) = await _parser.GetMetadataAsync(stream, file.FileType);
        return rowCount;
    }
}
