using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Templates;
using Conciliator.Infrastructure.Auth;

namespace Conciliator.Functions.Endpoints;

public class TemplateEndpoints
{
    private readonly IRuleRepository _ruleRepo;
    private readonly TenantContext _tenant;
    private readonly ILogger<TemplateEndpoints> _logger;

    public TemplateEndpoints(IRuleRepository ruleRepo, TenantContext tenant, ILogger<TemplateEndpoints> logger)
    {
        _ruleRepo = ruleRepo;
        _tenant = tenant;
        _logger = logger;
    }

    /// <summary>Get all available rule templates.</summary>
    [Function("GetRuleTemplates")]
    public async Task<HttpResponseData> GetRuleTemplates(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "templates")] HttpRequestData req)
    {
        var templates = RuleTemplateLibrary.GetAll().Select(t => new
        {
            t.Id,
            t.Name,
            t.Description,
            t.Category,
            t.Icon,
            ruleCount = t.Rules.Count,
            rules = t.Rules.Select(r => new { r.Name, r.SourceField, r.TargetField, matchType = r.MatchType.ToString(), r.Purpose }),
        });

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(templates);
        return response;
    }

    /// <summary>
    /// Apply a template — creates all its rules for the current tenant.
    /// Fields can be remapped via the optional fieldMappings body.
    /// </summary>
    [Function("ApplyRuleTemplate")]
    public async Task<HttpResponseData> ApplyRuleTemplate(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "templates/{templateId}/apply")] HttpRequestData req,
        string templateId)
    {
        var template = RuleTemplateLibrary.GetById(templateId);
        if (template is null)
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { message = $"Template '{templateId}' not found." });
            return notFound;
        }

        var rules = RuleTemplateLibrary.GenerateRules(templateId, _tenant.TenantId);

        // Apply optional field remapping from request body
        var body = await TryReadBody(req);
        if (body?.FieldMappings is { Count: > 0 })
        {
            foreach (var rule in rules)
            {
                if (body.FieldMappings.TryGetValue(rule.SourceField, out var newSource))
                    rule.SourceField = newSource;
                if (body.FieldMappings.TryGetValue(rule.TargetField, out var newTarget))
                    rule.TargetField = newTarget;
            }
        }

        foreach (var rule in rules)
        {
            await _ruleRepo.CreateAsync(rule);
        }

        _logger.LogInformation("Applied template '{TemplateId}' with {Count} rules for tenant {TenantId}",
            templateId, rules.Count, _tenant.TenantId);

        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(new
        {
            templateId,
            templateName = template.Name,
            rulesCreated = rules.Count,
            rules = rules.Select(r => new { r.Id, r.Name, r.SourceField, r.TargetField }),
        });
        return response;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static async Task<ApplyTemplateRequest?> TryReadBody(HttpRequestData req)
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<ApplyTemplateRequest>(req.Body, JsonOptions);
        }
        catch
        {
            return null;
        }
    }
}

public class ApplyTemplateRequest
{
    public Dictionary<string, string>? FieldMappings { get; set; }
}
