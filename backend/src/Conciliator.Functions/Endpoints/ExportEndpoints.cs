using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using MediatR;
using Conciliator.Application.Features.Export;
using Conciliator.Infrastructure.Auth;

namespace Conciliator.Functions.Endpoints;

public class ExportEndpoints
{
    private readonly IMediator _mediator;
    private readonly TenantContext _tenant;
    private readonly ILogger<ExportEndpoints> _logger;

    public ExportEndpoints(IMediator mediator, TenantContext tenant, ILogger<ExportEndpoints> logger)
    {
        _mediator = mediator;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("ExportMatches")]
    public async Task<HttpResponseData> ExportMatches(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "reconciliation/{jobId}/export")] HttpRequestData req,
        string jobId)
    {
        var queryParams = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
        var format = queryParams["format"] ?? "csv";
        var statusFilter = queryParams["status"];

        _logger.LogInformation("Exporting matches for job {JobId} as {Format}", jobId, format);

        var result = await _mediator.Send(new ExportMatchesQuery(_tenant.TenantId, jobId, format, statusFilter));

        var response = req.CreateResponse(HttpStatusCode.OK);
        response.Headers.Add("Content-Type", result.ContentType);
        response.Headers.Add("Content-Disposition", $"attachment; filename=\"{result.FileName}\"");
        await response.Body.WriteAsync(result.Content);

        return response;
    }
}
