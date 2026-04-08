using Azure.Storage.Blobs;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;

namespace Conciliator.Infrastructure.BlobStorage;

public class BlobStorageService : IBlobStorageService
{
    private readonly BlobServiceClient _client;
    private readonly ILogger<BlobStorageService> _logger;

    public BlobStorageService(BlobServiceClient client, ILogger<BlobStorageService> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<string> UploadAsync(string containerName, string fileName, Stream content, CancellationToken ct = default)
    {
        var container = _client.GetBlobContainerClient(containerName);
        await container.CreateIfNotExistsAsync(cancellationToken: ct);

        var blobName = $"{Guid.NewGuid()}/{fileName}";
        var blobClient = container.GetBlobClient(blobName);

        await blobClient.UploadAsync(content, overwrite: true, cancellationToken: ct);
        _logger.LogInformation("Uploaded blob: {Container}/{BlobName}", containerName, blobName);

        return blobName;
    }

    public async Task<Stream> DownloadAsync(string containerName, string blobPath, CancellationToken ct = default)
    {
        var container = _client.GetBlobContainerClient(containerName);
        var blobClient = container.GetBlobClient(blobPath);

        var response = await blobClient.DownloadStreamingAsync(cancellationToken: ct);
        return response.Value.Content;
    }

    public async Task DeleteAsync(string containerName, string blobPath, CancellationToken ct = default)
    {
        var container = _client.GetBlobContainerClient(containerName);
        var blobClient = container.GetBlobClient(blobPath);
        await blobClient.DeleteIfExistsAsync(cancellationToken: ct);
    }
}
