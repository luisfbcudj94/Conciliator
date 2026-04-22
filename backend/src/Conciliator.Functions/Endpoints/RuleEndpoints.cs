using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using MediatR;
using Conciliator.Application.Features.Rules;
using Conciliator.Domain.Entities;
using Conciliator.Infrastructure.Auth;

namespace Conciliator.Functions.Endpoints;

public class RuleEndpoints
{
    private readonly IMediator _mediator;
    private readonly TenantContext _tenant;
    private readonly ILogger<RuleEndpoints> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public RuleEndpoints(IMediator mediator, TenantContext tenant, ILogger<RuleEndpoints> logger)
    {
        _mediator = mediator;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("GetRules")]
    public async Task<HttpResponseData> GetRules(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "rules")] HttpRequestData req)
    {
        var rules = await _mediator.Send(new GetRulesQuery(_tenant.TenantId));
        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(rules);
        return response;
    }

    [Function("CreateRule")]
    public async Task<HttpResponseData> CreateRule(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "rules")] HttpRequestData req)
    {
        var rule = await JsonSerializer.DeserializeAsync<ReconciliationRule>(req.Body, JsonOptions);
        if (rule is null)
        {
            var badReq = req.CreateResponse(HttpStatusCode.BadRequest);
            await badReq.WriteAsJsonAsync(new { message = "Invalid rule data" });
            return badReq;
        }

        var result = await _mediator.Send(new CreateRuleCommand(_tenant.TenantId, rule));
        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(result);
        return response;
    }

    [Function("UpdateRule")]
    public async Task<HttpResponseData> UpdateRule(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "rules/{id}")] HttpRequestData req,
        string id)
    {
        var rule = await JsonSerializer.DeserializeAsync<ReconciliationRule>(req.Body, JsonOptions);
        if (rule is null)
        {
            var badReq = req.CreateResponse(HttpStatusCode.BadRequest);
            await badReq.WriteAsJsonAsync(new { message = "Invalid rule data" });
            return badReq;
        }

        rule.Id = id;
        var result = await _mediator.Send(new UpdateRuleCommand(_tenant.TenantId, rule));
        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(result);
        return response;
    }

    [Function("DeleteRule")]
    public async Task<HttpResponseData> DeleteRule(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "rules/{id}")] HttpRequestData req,
        string id)
    {
        await _mediator.Send(new DeleteRuleCommand(_tenant.TenantId, id));
        return req.CreateResponse(HttpStatusCode.NoContent);
    }
}
