using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.Audit;
using Conciliator.Domain.Entities;

namespace Conciliator.Functions.Endpoints;

public class ApiKeyEndpoints
{
    private readonly ApiKeyService _apiKeys;
    private readonly AuditService _audit;
    private readonly TenantContext _tenant;
    private readonly ILogger<ApiKeyEndpoints> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public ApiKeyEndpoints(ApiKeyService apiKeys, AuditService audit, TenantContext tenant, ILogger<ApiKeyEndpoints> logger)
    {
        _apiKeys = apiKeys;
        _audit = audit;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("ListApiKeys")]
    public async Task<HttpResponseData> ListApiKeys(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api-keys")] HttpRequestData req)
    {
        var keys = await _apiKeys.ListAsync(_tenant.TenantId);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(keys.Select(k => new
        {
            k.Id, k.Name, k.KeyPreview, k.Permissions,
            k.RateLimitPerMinute, k.LastUsedAt, k.ExpiresAt,
            k.IsActive, k.CreatedBy, k.CreatedAt,
        }));
        return response;
    }

    [Function("CreateApiKey")]
    public async Task<HttpResponseData> CreateApiKey(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "api-keys")] HttpRequestData req)
    {
        var body = await JsonSerializer.DeserializeAsync<CreateApiKeyRequest>(req.Body, JsonOptions);
        if (body is null || string.IsNullOrWhiteSpace(body.Name))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Name is required" });
            return bad;
        }

        var (entity, rawKey) = await _apiKeys.CreateAsync(
            _tenant.TenantId, body.Name, body.Permissions, _tenant.Email, body.ExpiresAt);

        _audit.Record(_tenant, AuditEntry.Actions.ApiKeyCreated, "ApiKey", entity.Id, $"Name: {body.Name}");

        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(new
        {
            entity.Id, entity.Name, entity.KeyPreview,
            entity.Permissions, entity.CreatedAt,
            key = rawKey, // Only returned once!
            warning = "Save this key securely — it will not be shown again.",
        });
        return response;
    }

    [Function("RevokeApiKey")]
    public async Task<HttpResponseData> RevokeApiKey(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "api-keys/{id}")] HttpRequestData req,
        string id)
    {
        await _apiKeys.RevokeAsync(_tenant.TenantId, id);
        _audit.Record(_tenant, AuditEntry.Actions.ApiKeyRevoked, "ApiKey", id);
        return req.CreateResponse(HttpStatusCode.NoContent);
    }
}

public class CreateApiKeyRequest
{
    public string Name { get; set; } = string.Empty;
    public List<string>? Permissions { get; set; }
    public DateTime? ExpiresAt { get; set; }
}
