using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.Intelligence;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.CosmosDb;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;

namespace Conciliator.Functions.Endpoints;

/// <summary>Intelligence endpoints — AI-powered suggestions, anomaly detection, data quality.</summary>
public class IntelligenceEndpoints
{
    private readonly IFileRepository _fileRepo;
    private readonly IMatchRepository _matchRepo;
    private readonly IJobRepository _jobRepo;
    private readonly IRuleRepository _ruleRepo;
    private readonly TenantContext _tenant;
    private readonly ILogger<IntelligenceEndpoints> _logger;

    public IntelligenceEndpoints(
        IFileRepository fileRepo, IMatchRepository matchRepo,
        IJobRepository jobRepo, IRuleRepository ruleRepo,
        TenantContext tenant, ILogger<IntelligenceEndpoints> logger)
    {
        _fileRepo = fileRepo;
        _matchRepo = matchRepo;
        _jobRepo = jobRepo;
        _ruleRepo = ruleRepo;
        _tenant = tenant;
        _logger = logger;
    }

    /// <summary>Suggest column mappings between source and target files.</summary>
    [Function("SuggestMappings")]
    public async Task<HttpResponseData> SuggestMappings(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "intelligence/suggest-mappings")] HttpRequestData req)
    {
        var body = await JsonSerializer.DeserializeAsync<SuggestMappingsRequest>(req.Body, JsonOpts);
        if (body is null)
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Provide sourceFileId and targetFileId" });
            return bad;
        }

        var sourceFile = await _fileRepo.GetAsync(_tenant.TenantId, body.SourceFileId);
        var targetFile = await _fileRepo.GetAsync(_tenant.TenantId, body.TargetFileId);

        if (sourceFile is null || targetFile is null)
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { message = "File(s) not found" });
            return notFound;
        }

        var suggestions = ColumnMappingSuggester.SuggestMappings(sourceFile.Columns, targetFile.Columns);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            sourceFile = sourceFile.FileName,
            targetFile = targetFile.FileName,
            suggestions = suggestions.Select(s => new
            {
                s.SourceColumn, s.TargetColumn, s.Confidence, s.Reason, s.SuggestedPurpose,
            }),
        });
        return response;
    }

    /// <summary>Analyze reconciliation results for anomalies and patterns.</summary>
    [Function("AnalyzeResults")]
    public async Task<HttpResponseData> AnalyzeResults(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "intelligence/analyze/{jobId}")] HttpRequestData req,
        string jobId)
    {
        // Load sample of matches for analysis (up to 2000 records)
        var allMatches = new List<MatchRecord>();
        for (var page = 1; page <= 4; page++)
        {
            var (items, _) = await _matchRepo.GetByJobIdAsync(jobId, null, page, 500);
            if (items.Count == 0) break;
            allMatches.AddRange(items);
        }

        var rules = await _ruleRepo.GetAllAsync(_tenant.TenantId);
        var report = AnomalyDetector.Analyze(allMatches, rules);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(report);
        return response;
    }

    /// <summary>Get data quality report for an uploaded file.</summary>
    [Function("DataQuality")]
    public async Task<HttpResponseData> DataQuality(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "intelligence/data-quality/{fileId}")] HttpRequestData req,
        string fileId)
    {
        var file = await _fileRepo.GetAsync(_tenant.TenantId, fileId);
        if (file is null)
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { message = "File not found" });
            return notFound;
        }

        var report = DataQualityAnalyzer.Analyze(file.Columns, file.RowCount);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            fileName = file.FileName,
            rowCount = file.RowCount,
            report,
        });
        return response;
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
    };
}

public class SuggestMappingsRequest
{
    public string SourceFileId { get; set; } = string.Empty;
    public string TargetFileId { get; set; } = string.Empty;
}

/// <summary>Playbook CRUD endpoints — save and reuse reconciliation configurations.</summary>
public class PlaybookEndpoints
{
    private readonly CosmosDbContext _cosmos;
    private readonly TenantContext _tenant;
    private readonly ILogger<PlaybookEndpoints> _logger;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public PlaybookEndpoints(CosmosDbContext cosmos, TenantContext tenant, ILogger<PlaybookEndpoints> logger)
    {
        _cosmos = cosmos;
        _tenant = tenant;
        _logger = logger;
    }

    [Function("ListPlaybooks")]
    public async Task<HttpResponseData> ListPlaybooks(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "playbooks")] HttpRequestData req)
    {
        var container = await _cosmos.GetContainerAsync("playbooks");
        var query = container.GetItemLinqQueryable<Playbook>(
                requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(_tenant.TenantId) })
            .Where(p => p.TenantId == _tenant.TenantId)
            .OrderByDescending(p => p.CreatedAt);

        var iterator = query.ToFeedIterator();
        var results = new List<Playbook>();
        while (iterator.HasMoreResults)
        {
            var resp = await iterator.ReadNextAsync();
            results.AddRange(resp);
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(results);
        return response;
    }

    [Function("CreatePlaybook")]
    public async Task<HttpResponseData> CreatePlaybook(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "playbooks")] HttpRequestData req)
    {
        var playbook = await JsonSerializer.DeserializeAsync<Playbook>(req.Body, JsonOpts);
        if (playbook is null || string.IsNullOrWhiteSpace(playbook.Name))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Name is required" });
            return bad;
        }

        playbook.TenantId = _tenant.TenantId;
        playbook.CreatedBy = _tenant.Email;

        var container = await _cosmos.GetContainerAsync("playbooks");
        await container.CreateItemAsync(playbook, new PartitionKey(playbook.TenantId));

        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(playbook);
        return response;
    }

    [Function("UpdatePlaybook")]
    public async Task<HttpResponseData> UpdatePlaybook(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "playbooks/{id}")] HttpRequestData req,
        string id)
    {
        var updates = await JsonSerializer.DeserializeAsync<Playbook>(req.Body, JsonOpts);
        if (updates is null) return req.CreateResponse(HttpStatusCode.BadRequest);

        updates.Id = id;
        updates.TenantId = _tenant.TenantId;
        updates.UpdatedAt = DateTime.UtcNow;

        var container = await _cosmos.GetContainerAsync("playbooks");
        await container.UpsertItemAsync(updates, new PartitionKey(_tenant.TenantId));

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(updates);
        return response;
    }

    [Function("DeletePlaybook")]
    public async Task<HttpResponseData> DeletePlaybook(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "playbooks/{id}")] HttpRequestData req,
        string id)
    {
        var container = await _cosmos.GetContainerAsync("playbooks");
        await container.DeleteItemAsync<Playbook>(id, new PartitionKey(_tenant.TenantId));
        return req.CreateResponse(HttpStatusCode.NoContent);
    }
}
