using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Functions.Orchestrators;

public class ReconciliationOrchestrator
{
    private const int ChunkSize = 10_000;

    [Function(nameof(ReconciliationOrchestration))]
    public async Task<string> ReconciliationOrchestration(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var logger = context.CreateReplaySafeLogger<ReconciliationOrchestrator>();
        var input = context.GetInput<ReconciliationQueueMessage>()!;

        logger.LogInformation("Starting reconciliation orchestration for job {JobId}", input.JobId);

        try
        {
            // Update job status to Processing
            await context.CallActivityAsync(nameof(Activities.UpdateJobStatusActivity),
                new Activities.UpdateJobStatusInput(input.JobId, JobStatus.Processing));

            // Calculate chunks for source file
            var sourceChunks = CalculateChunks(input.SourceRowCount, ChunkSize);
            var totalChunks = sourceChunks.Count;

            // Update total chunks
            await context.CallActivityAsync(nameof(Activities.UpdateJobChunksActivity),
                new Activities.UpdateJobChunksInput(input.JobId, totalChunks));

            // Fan-out: reconcile each source chunk against the entire target
            var tasks = new List<Task<ReconcileChunkResult>>();
            for (var i = 0; i < sourceChunks.Count; i++)
            {
                var chunk = sourceChunks[i];
                var reconcileInput = new ReconcileChunkInput
                {
                    JobId = input.JobId,
                    SourceBlobPath = input.SourceBlobPath,
                    TargetBlobPath = input.TargetBlobPath,
                    SourceFileType = input.SourceFileType,
                    TargetFileType = input.TargetFileType,
                    SourceStartRow = chunk.Start,
                    SourceEndRow = chunk.End,
                    TargetStartRow = 0,
                    TargetEndRow = input.TargetRowCount,
                    ChunkIndex = i,
                    RuleIds = input.RuleIds,
                };

                tasks.Add(context.CallActivityAsync<ReconcileChunkResult>(
                    nameof(Activities.ReconcileChunkActivity), reconcileInput));
            }

            // Fan-in: wait for all chunks
            var results = await Task.WhenAll(tasks);

            // Aggregate results
            var totalMatched = results.Sum(r => r.MatchedCount);
            var totalUnmatched = results.Sum(r => r.UnmatchedCount);
            var totalPartial = results.Sum(r => r.PartialMatchCount);

            await context.CallActivityAsync(nameof(Activities.CompleteJobActivity),
                new Activities.CompleteJobInput(
                    input.JobId, totalMatched, totalUnmatched, totalPartial));

            logger.LogInformation("Reconciliation complete for job {JobId}: {Matched} matched, {Unmatched} unmatched",
                input.JobId, totalMatched, totalUnmatched);

            return input.JobId;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Reconciliation failed for job {JobId}", input.JobId);

            await context.CallActivityAsync(nameof(Activities.FailJobActivity),
                new Activities.FailJobInput(input.JobId, ex.Message));

            throw;
        }
    }

    private static List<(int Start, int End)> CalculateChunks(int totalRows, int chunkSize)
    {
        var chunks = new List<(int Start, int End)>();
        for (var i = 0; i < totalRows; i += chunkSize)
        {
            chunks.Add((i, Math.Min(i + chunkSize, totalRows)));
        }
        return chunks;
    }
}
