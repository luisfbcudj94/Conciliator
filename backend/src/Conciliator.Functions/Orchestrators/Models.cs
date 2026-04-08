namespace Conciliator.Functions.Orchestrators;

public class ReconciliationQueueMessage
{
    public string JobId { get; set; } = string.Empty;
    public string SourceBlobPath { get; set; } = string.Empty;
    public string TargetBlobPath { get; set; } = string.Empty;
    public string SourceFileType { get; set; } = string.Empty;
    public string TargetFileType { get; set; } = string.Empty;
    public int SourceRowCount { get; set; }
    public int TargetRowCount { get; set; }
    public List<string> RuleIds { get; set; } = [];
}

public class ChunkDefinition
{
    public string JobId { get; set; } = string.Empty;
    public string BlobPath { get; set; } = string.Empty;
    public string ContainerName { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;
    public int StartRow { get; set; }
    public int EndRow { get; set; }
    public int ChunkIndex { get; set; }
    public bool IsSource { get; set; }
}

public class ChunkParseResult
{
    public int ChunkIndex { get; set; }
    public int RecordCount { get; set; }
    public bool IsSource { get; set; }
}

public class ReconcileChunkInput
{
    public string JobId { get; set; } = string.Empty;
    public string SourceBlobPath { get; set; } = string.Empty;
    public string TargetBlobPath { get; set; } = string.Empty;
    public string SourceFileType { get; set; } = string.Empty;
    public string TargetFileType { get; set; } = string.Empty;
    public int SourceStartRow { get; set; }
    public int SourceEndRow { get; set; }
    public int TargetStartRow { get; set; }
    public int TargetEndRow { get; set; }
    public int ChunkIndex { get; set; }
    public List<string> RuleIds { get; set; } = [];
}

public class ReconcileChunkResult
{
    public int ChunkIndex { get; set; }
    public int MatchedCount { get; set; }
    public int UnmatchedCount { get; set; }
    public int PartialMatchCount { get; set; }
    public int TotalProcessed { get; set; }
}
