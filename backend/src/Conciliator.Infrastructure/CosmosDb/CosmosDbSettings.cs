namespace Conciliator.Infrastructure.CosmosDb;

public class CosmosDbSettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string DatabaseId { get; set; } = "Conciliator";
}
