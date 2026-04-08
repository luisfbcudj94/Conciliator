using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using MediatR;
using Conciliator.Application.Features.Rules;
using Conciliator.Domain.Entities;

namespace Conciliator.Functions.Endpoints;

public class RuleEndpoints
{
    private readonly IMediator _mediator;
    private readonly ILogger<RuleEndpoints> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public RuleEndpoints(IMediator mediator, ILogger<RuleEndpoints> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    [Function("GetRules")]
    public async Task<HttpResponseData> GetRules(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "rules")] HttpRequestData req)
    {
        var rules = await _mediator.Send(new GetRulesQuery());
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

        var result = await _mediator.Send(new CreateRuleCommand(rule));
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
        var result = await _mediator.Send(new UpdateRuleCommand(rule));
        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(result);
        return response;
    }

    [Function("DeleteRule")]
    public async Task<HttpResponseData> DeleteRule(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "rules/{id}")] HttpRequestData req,
        string id)
    {
        await _mediator.Send(new DeleteRuleCommand(id));
        return req.CreateResponse(HttpStatusCode.NoContent);
    }
}
