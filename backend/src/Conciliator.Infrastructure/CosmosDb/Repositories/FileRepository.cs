using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Infrastructure.CosmosDb.Repositories;

public class FileRepository : IFileRepository
{
    private readonly CosmosDbContext _context;
    private readonly ILogger<FileRepository> _logger;

    public FileRepository(CosmosDbContext context, ILogger<FileRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task CreateAsync(FileUpload file, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("file-metadata");
        await container.CreateItemAsync(file, new PartitionKey(file.TenantId), cancellationToken: ct);
    }

    public async Task<FileUpload?> GetAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("file-metadata");
        var query = container.GetItemLinqQueryable<FileUpload>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(tenantId) })
            .Where(f => f.Id == id && f.TenantId == tenantId);

        var iterator = query.ToFeedIterator();
        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            var result = response.FirstOrDefault();
            if (result is not null) return result;
        }

        return null;
    }

    public async Task<List<FileUpload>> GetByJobIdAsync(string tenantId, string jobId, CancellationToken ct = default)
    {
        var container = await _context.GetContainerAsync("file-metadata");
        var query = container.GetItemLinqQueryable<FileUpload>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(tenantId) })
            .Where(f => f.JobId == jobId && f.TenantId == tenantId);

        var iterator = query.ToFeedIterator();
        var results = new List<FileUpload>();

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(ct);
            results.AddRange(response);
        }

        return results;
    }
}
