using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Engine;

public class ChunkReconciliationResult
{
    public int MatchedCount { get; set; }
    public int UnmatchedCount { get; set; }
    public int PartialMatchCount { get; set; }
    public List<MatchRecord> Matches { get; set; } = [];
}

public interface IReconciliationEngine
{
    ChunkReconciliationResult ReconcileChunk(
        List<DataRecord> sourceRecords,
        List<DataRecord> targetRecords,
        List<ReconciliationRule> rules,
        string jobId);
}
