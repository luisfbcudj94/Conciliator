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

        var containers = new (string Name, string PartitionKey)[]
        {
            ("reconciliation-jobs", "/tenantId"),
            ("rules", "/tenantId"),
            ("file-metadata", "/tenantId"),
            ("matches", "/jobId"),
            ("tenants", "/tenantId"),
            ("tenant-users", "/tenantId"),
            ("usage", "/tenantId"),
            ("audit-log", "/tenantId"),
            ("api-keys", "/tenantId"),
            ("scheduled-jobs", "/tenantId"),
            ("playbooks", "/tenantId"),
        };

        foreach (var (name, pk) in containers)
        {
            try
            {
                await _database.CreateContainerIfNotExistsAsync(
                    new ContainerProperties(name, pk) { DefaultTimeToLive = -1 });
            }
            catch (ArgumentException ex) when (ex.Message.Contains("partition key path"))
            {
                // Container exists with different partition key — drop and recreate
                _logger.LogWarning("Container '{Container}' has incompatible partition key. Recreating...", name);
                try { await _database.GetContainer(name).DeleteContainerAsync(); } catch { }
                await _database.CreateContainerIfNotExistsAsync(
                    new ContainerProperties(name, pk) { DefaultTimeToLive = -1 });
            }
        }

        _logger.LogInformation("Cosmos DB initialization complete ({Count} containers)", containers.Length);
    }
}
