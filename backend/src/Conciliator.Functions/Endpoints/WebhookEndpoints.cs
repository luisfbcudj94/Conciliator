using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.CosmosDb;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;

namespace Conciliator.Functions.Endpoints;

public class WebhookEndpoints
{
    private readonly CosmosDbContext _cosmos;
    private readonly TenantContext _tenant;
    private readonly ILogger<WebhookEndpoints> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public WebhookEndpoints(CosmosDbContext cosmos, TenantContext tenant, ILogger<WebhookEndpoints> logger)
    {
        _cosmos = cosmos;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("GetWebhooks")]
    public async Task<HttpResponseData> GetWebhooks(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "webhooks")] HttpRequestData req)
    {
        var container = await _cosmos.GetContainerAsync("tenants");
        var query = container.GetItemLinqQueryable<WebhookConfig>()
            .Where(w => w.TenantId == _tenant.TenantId);

        var iterator = query.ToFeedIterator();
        var results = new List<WebhookConfig>();
        while (iterator.HasMoreResults)
        {
            var resp = await iterator.ReadNextAsync();
            results.AddRange(resp);
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(results);
        return response;
    }

    [Function("CreateWebhook")]
    public async Task<HttpResponseData> CreateWebhook(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "webhooks")] HttpRequestData req)
    {
        var webhook = await JsonSerializer.DeserializeAsync<WebhookConfig>(req.Body, JsonOptions);
        if (webhook is null || string.IsNullOrWhiteSpace(webhook.Url))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "URL is required" });
            return bad;
        }

        webhook.TenantId = _tenant.TenantId;
        webhook.Id = Guid.NewGuid().ToString();

        var container = await _cosmos.GetContainerAsync("tenants");
        await container.CreateItemAsync(webhook, new PartitionKey(webhook.TenantId));

        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(webhook);
        return response;
    }

    [Function("DeleteWebhook")]
    public async Task<HttpResponseData> DeleteWebhook(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "webhooks/{id}")] HttpRequestData req,
        string id)
    {
        var container = await _cosmos.GetContainerAsync("tenants");
        await container.DeleteItemAsync<WebhookConfig>(id, new PartitionKey(_tenant.TenantId));
        return req.CreateResponse(HttpStatusCode.NoContent);
    }

    [Function("GetNotificationPreferences")]
    public async Task<HttpResponseData> GetNotificationPreferences(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "notifications/preferences")] HttpRequestData req)
    {
        var container = await _cosmos.GetContainerAsync("tenants");
        try
        {
            var prefId = $"notif-prefs:{_tenant.TenantId}";
            var resp = await container.ReadItemAsync<NotificationPreferences>(prefId, new PartitionKey(_tenant.TenantId));
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(resp.Resource);
            return response;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            var defaults = new NotificationPreferences
            {
                Id = $"notif-prefs:{_tenant.TenantId}",
                TenantId = _tenant.TenantId,
            };
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(defaults);
            return response;
        }
    }

    [Function("UpdateNotificationPreferences")]
    public async Task<HttpResponseData> UpdateNotificationPreferences(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "notifications/preferences")] HttpRequestData req)
    {
        var prefs = await JsonSerializer.DeserializeAsync<NotificationPreferences>(req.Body, JsonOptions);
        if (prefs is null)
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Invalid preferences" });
            return bad;
        }

        prefs.Id = $"notif-prefs:{_tenant.TenantId}";
        prefs.TenantId = _tenant.TenantId;
        prefs.UpdatedAt = DateTime.UtcNow;

        var container = await _cosmos.GetContainerAsync("tenants");
        await container.UpsertItemAsync(prefs, new PartitionKey(prefs.TenantId));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(prefs);
        return response;
    }
}
