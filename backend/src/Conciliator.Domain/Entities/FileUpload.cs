using Newtonsoft.Json;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Entities;

public class FileUpload
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonProperty("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [JsonProperty("jobId")]
    public string JobId { get; set; } = string.Empty;

    [JsonProperty("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonProperty("blobPath")]
    public string BlobPath { get; set; } = string.Empty;

    [JsonProperty("fileType")]
    public string FileType { get; set; } = string.Empty;

    [JsonProperty("fileSizeBytes")]
    public long FileSizeBytes { get; set; }

    [JsonProperty("rowCount")]
    public int RowCount { get; set; }

    [JsonProperty("columns")]
    public List<ColumnInfo> Columns { get; set; } = [];

    [JsonProperty("uploadedAt")]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

public class ColumnInfo
{
    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("detectedType")]
    public DataType DetectedType { get; set; }

    [JsonProperty("sampleValues")]
    public List<string> SampleValues { get; set; } = [];

    [JsonProperty("nullCount")]
    public int NullCount { get; set; }
}
