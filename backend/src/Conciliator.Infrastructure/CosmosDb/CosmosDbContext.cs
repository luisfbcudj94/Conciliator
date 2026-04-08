using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Conciliator.Infrastructure.CosmosDb;

public class CosmosDbContext
{
    private readonly CosmosClient _client;
    private readonly string _databaseId;
    private readonly ILogger<CosmosDbContext> _logger;
    private Database? _database;

    public CosmosDbContext(CosmosClient client, IOptions<CosmosDbSettings> settings, ILogger<CosmosDbContext> logger)
    {
        _client = client;
        _databaseId = settings.Value.DatabaseId;
        _logger = logger;
    }

    public async Task<Container> GetContainerAsync(string containerName)
    {
        _database ??= await _client.CreateDatabaseIfNotExistsAsync(_databaseId);
        return _database.GetContainer(containerName);
    }

    public async Task InitializeAsync()
    {
        _logger.LogInformation("Initializing Cosmos DB database: {DatabaseId}", _databaseId);

        _database = await _client.CreateDatabaseIfNotExistsAsync(_databaseId);

        await _database.CreateContainerIfNotExistsAsync(
            new ContainerProperties("reconciliation-jobs", "/id") { DefaultTimeToLive = -1 });

        await _database.CreateContainerIfNotExistsAsync(
            new ContainerProperties("matches", "/jobId") { DefaultTimeToLive = -1 });

        await _database.CreateContainerIfNotExistsAsync(
            new ContainerProperties("rules", "/id") { DefaultTimeToLive = -1 });

        await _database.CreateContainerIfNotExistsAsync(
            new ContainerProperties("file-metadata", "/jobId") { DefaultTimeToLive = -1 });

        _logger.LogInformation("Cosmos DB initialization complete");
    }
}
