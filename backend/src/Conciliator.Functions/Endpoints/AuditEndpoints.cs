using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Common;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.Audit;

namespace Conciliator.Functions.Endpoints;

public class AuditEndpoints
{
    private readonly AuditService _audit;
    private readonly TenantContext _tenant;
    private readonly ILogger<AuditEndpoints> _logger;

    public AuditEndpoints(AuditService audit, TenantContext tenant, ILogger<AuditEndpoints> logger)
    {
        _audit = audit;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("GetAuditLog")]
    public async Task<HttpResponseData> GetAuditLog(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "audit")] HttpRequestData req)
    {
        var queryParams = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
        var action = queryParams["action"];
        var resourceType = queryParams["resourceType"];
        var page = int.TryParse(queryParams["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(queryParams["pageSize"], out var ps) ? ps : 50;

        DateTime? from = DateTime.TryParse(queryParams["from"], out var f) ? f : null;
        DateTime? to = DateTime.TryParse(queryParams["to"], out var t) ? t : null;

        var entries = await _audit.SearchAsync(_tenant.TenantId, action, resourceType, from, to, page, pageSize);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            items = entries.Select(e => new
            {
                e.Id,
                e.Action,
                e.ResourceType,
                e.ResourceId,
                e.Details,
                e.UserEmail,
                e.Timestamp,
            }),
            page,
            pageSize,
        });
        return response;
    }
}
