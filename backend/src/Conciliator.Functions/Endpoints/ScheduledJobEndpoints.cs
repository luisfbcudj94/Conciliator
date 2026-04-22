using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.Audit;
using Conciliator.Infrastructure.CosmosDb;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;

namespace Conciliator.Functions.Endpoints;

public class ScheduledJobEndpoints
{
    private readonly CosmosDbContext _cosmos;
    private readonly AuditService _audit;
    private readonly TenantContext _tenant;
    private readonly ILogger<ScheduledJobEndpoints> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public ScheduledJobEndpoints(CosmosDbContext cosmos, AuditService audit, TenantContext tenant, ILogger<ScheduledJobEndpoints> logger)
    {
        _cosmos = cosmos;
        _audit = audit;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("ListScheduledJobs")]
    public async Task<HttpResponseData> ListScheduledJobs(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "scheduled-jobs")] HttpRequestData req)
    {
        var container = await _cosmos.GetContainerAsync("scheduled-jobs");
        var query = container.GetItemLinqQueryable<ScheduledJob>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(_tenant.TenantId) })
            .Where(s => s.TenantId == _tenant.TenantId)
            .OrderByDescending(s => s.CreatedAt);

        var iterator = query.ToFeedIterator();
        var results = new List<ScheduledJob>();
        while (iterator.HasMoreResults)
        {
            var resp = await iterator.ReadNextAsync();
            results.AddRange(resp);
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(results);
        return response;
    }

    [Function("CreateScheduledJob")]
    public async Task<HttpResponseData> CreateScheduledJob(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "scheduled-jobs")] HttpRequestData req)
    {
        var job = await JsonSerializer.DeserializeAsync<ScheduledJob>(req.Body, JsonOptions);
        if (job is null || string.IsNullOrWhiteSpace(job.CronExpression))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Name and cron expression are required" });
            return bad;
        }

        job.TenantId = _tenant.TenantId;
        job.CreatedBy = _tenant.Email;

        var container = await _cosmos.GetContainerAsync("scheduled-jobs");
        await container.CreateItemAsync(job, new PartitionKey(job.TenantId));

        _audit.Record(_tenant, "schedule.created", "ScheduledJob", job.Id, $"Name: {job.Name}, Cron: {job.CronExpression}");

        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(job);
        return response;
    }

    [Function("UpdateScheduledJob")]
    public async Task<HttpResponseData> UpdateScheduledJob(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "scheduled-jobs/{id}")] HttpRequestData req,
        string id)
    {
        var updates = await JsonSerializer.DeserializeAsync<ScheduledJob>(req.Body, JsonOptions);
        if (updates is null)
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Invalid request" });
            return bad;
        }

        updates.Id = id;
        updates.TenantId = _tenant.TenantId;
        updates.UpdatedAt = DateTime.UtcNow;

        var container = await _cosmos.GetContainerAsync("scheduled-jobs");
        await container.UpsertItemAsync(updates, new PartitionKey(_tenant.TenantId));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(updates);
        return response;
    }

    [Function("DeleteScheduledJob")]
    public async Task<HttpResponseData> DeleteScheduledJob(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "scheduled-jobs/{id}")] HttpRequestData req,
        string id)
    {
        var container = await _cosmos.GetContainerAsync("scheduled-jobs");
        await container.DeleteItemAsync<ScheduledJob>(id, new PartitionKey(_tenant.TenantId));
        return req.CreateResponse(HttpStatusCode.NoContent);
    }
}

/// <summary>Job management: cancel and retry operations.</summary>
public class JobManagementEndpoints
{
    private readonly IJobRepository _jobRepo;
    private readonly AuditService _audit;
    private readonly TenantContext _tenant;
    private readonly ILogger<JobManagementEndpoints> _logger;

    public JobManagementEndpoints(IJobRepository jobRepo, AuditService audit, TenantContext tenant, ILogger<JobManagementEndpoints> logger)
    {
        _jobRepo = jobRepo;
        _audit = audit;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("CancelJob")]
    public async Task<HttpResponseData> CancelJob(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "reconciliation/{jobId}/cancel")] HttpRequestData req,
        string jobId)
    {
        var job = await _jobRepo.GetAsync(_tenant.TenantId, jobId);

        if (job.Status is not (JobStatus.Queued or JobStatus.Processing))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = $"Cannot cancel job in '{job.Status}' state." });
            return bad;
        }

        job.Status = JobStatus.Canceled;
        job.CompletedAt = DateTime.UtcNow;
        job.Error = "Canceled by user";
        await _jobRepo.UpdateAsync(job);

        _audit.Record(_tenant, AuditEntry.Actions.JobCanceled, "Job", jobId);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { jobId, status = "Canceled" });
        return response;
    }

    [Function("RetryJob")]
    public async Task<HttpResponseData> RetryJob(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "reconciliation/{jobId}/retry")] HttpRequestData req,
        string jobId)
    {
        var original = await _jobRepo.GetAsync(_tenant.TenantId, jobId);

        if (original.Status is not (JobStatus.Failed or JobStatus.Canceled))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = $"Can only retry jobs in 'Failed' or 'Canceled' state." });
            return bad;
        }

        // Reset job for re-processing
        original.Status = JobStatus.Queued;
        original.Progress = 0;
        original.ProcessedChunks = 0;
        original.MatchedCount = 0;
        original.UnmatchedCount = 0;
        original.PartialMatchCount = 0;
        original.Error = null;
        original.CompletedAt = null;
        original.MatchResultRunId = $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
        await _jobRepo.UpdateAsync(original);

        _audit.Record(_tenant, "job.retried", "Job", jobId);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { jobId, status = "Queued", message = "Job queued for retry" });
        return response;
    }
}
