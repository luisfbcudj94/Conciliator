using Conciliator.Domain.Entities;

namespace Conciliator.Application.Interfaces;

public interface IBlobStorageService
{
    Task<string> UploadAsync(string containerName, string fileName, Stream content, CancellationToken ct = default);
    Task<Stream> DownloadAsync(string containerName, string blobPath, CancellationToken ct = default);
    Task DeleteAsync(string containerName, string blobPath, CancellationToken ct = default);
}

public interface IQueueService
{
    Task EnqueueAsync<T>(string queueName, T message, CancellationToken ct = default);
}

public interface IFileStreamParser
{
    Task<List<DataRecord>> ParseChunkAsync(Stream fileStream, string fileType, int startRow, int endRow, CancellationToken ct = default);
    Task<(int RowCount, List<ColumnInfo> Columns)> GetMetadataAsync(Stream fileStream, string fileType, CancellationToken ct = default);
    Task<List<DataRecord>> ParsePreviewAsync(Stream fileStream, string fileType, int maxRows = 100, CancellationToken ct = default);
}
