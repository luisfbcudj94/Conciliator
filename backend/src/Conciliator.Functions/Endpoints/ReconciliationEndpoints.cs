using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using MediatR;
using Conciliator.Application.Features.Reconciliation;

namespace Conciliator.Functions.Endpoints;

public class ReconciliationEndpoints
{
    private readonly IMediator _mediator;
    private readonly ILogger<ReconciliationEndpoints> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public ReconciliationEndpoints(IMediator mediator, ILogger<ReconciliationEndpoints> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    [Function("StartReconciliation")]
    public async Task<HttpResponseData> StartReconciliation(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "reconciliation/start")] HttpRequestData req)
    {
        var command = await JsonSerializer.DeserializeAsync<StartReconciliationCommand>(req.Body, JsonOptions);
        if (command is null)
        {
            var badReq = req.CreateResponse(HttpStatusCode.BadRequest);
            await badReq.WriteAsJsonAsync(new { message = "Invalid request body" });
            return badReq;
        }

        var job = await _mediator.Send(command);

        var response = req.CreateResponse(HttpStatusCode.Accepted);
        await response.WriteAsJsonAsync(job);
        return response;
    }

    [Function("GetJobStatus")]
    public async Task<HttpResponseData> GetJobStatus(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "reconciliation/{jobId}/status")] HttpRequestData req,
        string jobId)
    {
        var job = await _mediator.Send(new GetJobStatusQuery(jobId));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            jobId = job.Id,
            state = job.Status.ToString(),
            progress = job.Progress,
            totalChunks = job.TotalChunks,
            processedChunks = job.ProcessedChunks,
            totalSourceRecords = job.TotalSourceRecords,
            totalTargetRecords = job.TotalTargetRecords,
            matchedCount = job.MatchedCount,
            unmatchedCount = job.UnmatchedCount,
            partialMatchCount = job.PartialMatchCount,
            error = job.Error,
            createdAt = job.CreatedAt,
            updatedAt = job.UpdatedAt,
            completedAt = job.CompletedAt,
        });
        return response;
    }

    [Function("GetMatches")]
    public async Task<HttpResponseData> GetMatches(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "reconciliation/{jobId}/matches")] HttpRequestData req,
        string jobId)
    {
        var queryParams = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
        var page = int.TryParse(queryParams["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(queryParams["pageSize"], out var ps) ? ps : 50;
        var statusFilter = queryParams["status"];

        var result = await _mediator.Send(new GetMatchesQuery(jobId, statusFilter, page, pageSize));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(result);
        return response;
    }

    [Function("GetRecentJobs")]
    public async Task<HttpResponseData> GetRecentJobs(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "reconciliation/jobs")] HttpRequestData req)
    {
        var jobs = await _mediator.Send(new GetRecentJobsQuery());

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(jobs);
        return response;
    }
}
