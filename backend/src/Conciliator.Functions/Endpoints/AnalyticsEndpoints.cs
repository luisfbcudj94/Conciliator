using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Intelligence;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.CosmosDb;
using Conciliator.Infrastructure.Notifications;
using Microsoft.Azure.Cosmos;

namespace Conciliator.Functions.Endpoints;

public class AnalyticsEndpoints
{
    private readonly IJobRepository _jobRepo;
    private readonly TenantContext _tenant;
    private readonly ILogger<AnalyticsEndpoints> _logger;

    public AnalyticsEndpoints(IJobRepository jobRepo, TenantContext tenant, ILogger<AnalyticsEndpoints> logger)
    {
        _jobRepo = jobRepo;
        _tenant = tenant;
        _logger = logger;
    }

    /// <summary>
    /// Trend analytics across all reconciliation jobs.
    /// Shows match rate over time, monthly aggregates, and trend direction.
    /// This is the premium dashboard feature that justifies Pro+ pricing.
    /// </summary>
    [Function("GetTrends")]
    public async Task<HttpResponseData> GetTrends(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "analytics/trends")] HttpRequestData req)
    {
        var jobs = await _jobRepo.GetRecentAsync(_tenant.TenantId, 100);
        var report = TrendAnalyzer.Analyze(jobs);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(report);
        return response;
    }

    /// <summary>
    /// Executive summary — KPIs for the dashboard homepage.
    /// Total jobs, match rate, rows processed, storage used this month.
    /// </summary>
    [Function("GetDashboardStats")]
    public async Task<HttpResponseData> GetDashboardStats(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "analytics/dashboard")] HttpRequestData req)
    {
        var jobs = await _jobRepo.GetRecentAsync(_tenant.TenantId, 50);
        var completed = jobs.Where(j => j.Status == Domain.ValueObjects.JobStatus.Completed).ToList();

        var thisMonth = DateTime.UtcNow.ToString("yyyy-MM");
        var monthJobs = completed.Where(j => j.CompletedAt?.ToString("yyyy-MM") == thisMonth).ToList();

        var totalRows = monthJobs.Sum(j => (long)j.TotalSourceRecords);
        var totalMatched = monthJobs.Sum(j => j.MatchedCount);
        var totalUnmatched = monthJobs.Sum(j => j.UnmatchedCount);
        var totalPartial = monthJobs.Sum(j => j.PartialMatchCount);
        var totalAll = totalMatched + totalUnmatched + totalPartial;
        var avgMatchRate = totalAll > 0 ? Math.Round((double)(totalMatched + totalPartial) / totalAll * 100, 1) : 0;

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            period = thisMonth,
            jobsThisMonth = monthJobs.Count,
            totalJobsAllTime = completed.Count,
            rowsProcessedThisMonth = totalRows,
            matchRateThisMonth = avgMatchRate,
            matchedThisMonth = totalMatched,
            unmatchedThisMonth = totalUnmatched,
            partialThisMonth = totalPartial,
            // Recent jobs for quick access
            recentJobs = jobs.Take(5).Select(j => new
            {
                j.Id,
                j.SourceFileName,
                j.TargetFileName,
                state = j.Status.ToString(),
                matchRate = (j.MatchedCount + j.UnmatchedCount + j.PartialMatchCount) > 0
                    ? Math.Round((double)(j.MatchedCount + j.PartialMatchCount) / (j.MatchedCount + j.UnmatchedCount + j.PartialMatchCount) * 100, 1)
                    : 0,
                j.CompletedAt,
            }),
        });
        return response;
    }
}

/// <summary>Integrations management — Slack, Teams, masking config.</summary>
public class IntegrationEndpoints
{
    private readonly CosmosDbContext _cosmos;
    private readonly TenantContext _tenant;
    private readonly ILogger<IntegrationEndpoints> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public IntegrationEndpoints(CosmosDbContext cosmos, TenantContext tenant, ILogger<IntegrationEndpoints> logger)
    {
        _cosmos = cosmos;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("GetChatIntegration")]
    public async Task<HttpResponseData> GetChatIntegration(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "integrations/chat")] HttpRequestData req)
    {
        var container = await _cosmos.GetContainerAsync("tenants");
        try
        {
            var id = $"chat-config:{_tenant.TenantId}";
            var resp = await container.ReadItemAsync<ChatConfigDocument>(id, new PartitionKey(_tenant.TenantId));
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(resp.Resource.Config);
            return response;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new ChatIntegrationConfig());
            return response;
        }
    }

    [Function("UpdateChatIntegration")]
    public async Task<HttpResponseData> UpdateChatIntegration(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "integrations/chat")] HttpRequestData req)
    {
        var config = await JsonSerializer.DeserializeAsync<ChatIntegrationConfig>(req.Body, JsonOptions);
        if (config is null)
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Invalid config" });
            return bad;
        }

        var doc = new ChatConfigDocument
        {
            Id = $"chat-config:{_tenant.TenantId}",
            TenantId = _tenant.TenantId,
            Config = config,
        };

        var container = await _cosmos.GetContainerAsync("tenants");
        await container.UpsertItemAsync(doc, new PartitionKey(_tenant.TenantId));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(config);
        return response;
    }

    [Function("GetMaskingConfig")]
    public async Task<HttpResponseData> GetMaskingConfig(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "integrations/masking")] HttpRequestData req)
    {
        var container = await _cosmos.GetContainerAsync("tenants");
        try
        {
            var id = $"masking-config:{_tenant.TenantId}";
            var resp = await container.ReadItemAsync<MaskingConfigDocument>(id, new PartitionKey(_tenant.TenantId));
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(resp.Resource.Config);
            return response;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new MaskingConfig());
            return response;
        }
    }

    [Function("UpdateMaskingConfig")]
    public async Task<HttpResponseData> UpdateMaskingConfig(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "integrations/masking")] HttpRequestData req)
    {
        var config = await JsonSerializer.DeserializeAsync<MaskingConfig>(req.Body, JsonOptions);
        if (config is null)
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Invalid config" });
            return bad;
        }

        var doc = new MaskingConfigDocument
        {
            Id = $"masking-config:{_tenant.TenantId}",
            TenantId = _tenant.TenantId,
            Config = config,
        };

        var container = await _cosmos.GetContainerAsync("tenants");
        await container.UpsertItemAsync(doc, new PartitionKey(_tenant.TenantId));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(config);
        return response;
    }

    /// <summary>Test a Slack/Teams webhook connection.</summary>
    [Function("TestChatWebhook")]
    public async Task<HttpResponseData> TestChatWebhook(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "integrations/chat/test")] HttpRequestData req)
    {
        var body = await JsonSerializer.DeserializeAsync<TestWebhookRequest>(req.Body, JsonOptions);
        if (body is null || string.IsNullOrWhiteSpace(body.Url))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "URL is required" });
            return bad;
        }

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var testPayload = body.Type == "teams"
                ? JsonSerializer.Serialize(new { type = "MessageCard", summary = "Conciliator Test", themeColor = "2563eb",
                    sections = new[] { new { activityTitle = "Test Connection", activitySubtitle = "Conciliator is connected!" } } })
                : JsonSerializer.Serialize(new { text = ":white_check_mark: *Conciliator* is connected! Test message sent successfully." });

            var result = await http.PostAsync(body.Url, new System.Net.Http.StringContent(testPayload, System.Text.Encoding.UTF8, "application/json"));

            var response = req.CreateResponse(result.IsSuccessStatusCode ? HttpStatusCode.OK : HttpStatusCode.BadGateway);
            await response.WriteAsJsonAsync(new
            {
                success = result.IsSuccessStatusCode,
                statusCode = (int)result.StatusCode,
                message = result.IsSuccessStatusCode ? "Test message sent!" : "Webhook returned an error",
            });
            return response;
        }
        catch (Exception ex)
        {
            var response = req.CreateResponse(HttpStatusCode.BadGateway);
            await response.WriteAsJsonAsync(new { success = false, message = $"Connection failed: {ex.Message}" });
            return response;
        }
    }
}

// Cosmos wrapper documents
public class ChatConfigDocument
{
    [Newtonsoft.Json.JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [Newtonsoft.Json.JsonProperty("tenantId")] public string TenantId { get; set; } = string.Empty;
    [Newtonsoft.Json.JsonProperty("config")] public ChatIntegrationConfig Config { get; set; } = new();
}

public class MaskingConfigDocument
{
    [Newtonsoft.Json.JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [Newtonsoft.Json.JsonProperty("tenantId")] public string TenantId { get; set; } = string.Empty;
    [Newtonsoft.Json.JsonProperty("config")] public MaskingConfig Config { get; set; } = new();
}

public class TestWebhookRequest
{
    public string Url { get; set; } = string.Empty;
    public string Type { get; set; } = "slack"; // "slack" or "teams"
}
