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

namespace Conciliator.Functions.Endpoints;

public class TenantEndpoints
{
    private readonly ITenantRepository _tenantRepo;
    private readonly ITenantUserRepository _userRepo;
    private readonly IUsageRepository _usageRepo;
    private readonly TenantContext _tenant;
    private readonly ILogger<TenantEndpoints> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public TenantEndpoints(
        ITenantRepository tenantRepo,
        ITenantUserRepository userRepo,
        IUsageRepository usageRepo,
        TenantContext tenant,
        ILogger<TenantEndpoints> logger)
    {
        _tenantRepo = tenantRepo;
        _userRepo = userRepo;
        _usageRepo = usageRepo;
        _tenant = tenant;
        _logger = logger;
    }

    /// <summary>
    /// Called after first login to provision a new tenant + owner user.
    /// Idempotent — returns existing tenant if already provisioned.
    /// </summary>
    [Function("ProvisionTenant")]
    public async Task<HttpResponseData> ProvisionTenant(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tenants/provision")] HttpRequestData req)
    {
        var existing = await _tenantRepo.GetAsync(_tenant.TenantId);
        if (existing is not null)
        {
            var okResp = req.CreateResponse(HttpStatusCode.OK);
            await okResp.WriteAsJsonAsync(existing);
            return okResp;
        }

        var tenant = new Tenant
        {
            Id = _tenant.TenantId,
            TenantId = _tenant.TenantId,
            Name = _tenant.Email.Split('@').FirstOrDefault() ?? "My Organization",
            Plan = PlanTier.Starter,
            SubscriptionStatus = SubscriptionStatus.Trialing,
            TrialEndsAt = DateTime.UtcNow.AddDays(14),
            OwnerUserId = _tenant.UserId,
            OwnerEmail = _tenant.Email,
        };

        await _tenantRepo.CreateAsync(tenant);

        var ownerUser = new TenantUser
        {
            TenantId = _tenant.TenantId,
            UserId = _tenant.UserId,
            Email = _tenant.Email,
            DisplayName = _tenant.Email.Split('@').FirstOrDefault() ?? "Owner",
            Role = UserRole.Owner,
        };

        await _userRepo.CreateAsync(ownerUser);

        _logger.LogInformation("Provisioned tenant {TenantId} for user {UserId}", tenant.TenantId, _tenant.UserId);

        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(tenant);
        return response;
    }

    [Function("GetCurrentTenant")]
    public async Task<HttpResponseData> GetCurrentTenant(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "tenants/me")] HttpRequestData req)
    {
        var tenant = await _tenantRepo.GetAsync(_tenant.TenantId);
        if (tenant is null)
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { message = "Tenant not found. Call POST /api/tenants/provision first." });
            return notFound;
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(tenant);
        return response;
    }

    [Function("GetTenantUsers")]
    public async Task<HttpResponseData> GetTenantUsers(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "tenants/users")] HttpRequestData req)
    {
        var users = await _userRepo.GetByTenantAsync(_tenant.TenantId);
        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(users);
        return response;
    }

    [Function("GetUsage")]
    public async Task<HttpResponseData> GetUsage(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "tenants/usage")] HttpRequestData req)
    {
        var period = UsageRecord.CurrentPeriod();
        var usage = await _usageRepo.GetAsync(_tenant.TenantId, period);

        var tenant = await _tenantRepo.GetAsync(_tenant.TenantId);
        var limits = PlanDefinition.GetLimits(tenant?.Plan ?? PlanTier.Starter);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            period,
            plan = tenant?.Plan.ToString() ?? "Starter",
            usage = new
            {
                rowsProcessed = usage?.RowsProcessed ?? 0,
                filesUploaded = usage?.FilesUploaded ?? 0,
                jobsRun = usage?.JobsRun ?? 0,
                storageBytesUsed = usage?.StorageBytesUsed ?? 0,
            },
            limits = new
            {
                maxRowsPerMonth = limits.MaxRowsPerMonth,
                maxFileSizeBytes = limits.MaxFileSizeBytes,
                maxConcurrentJobs = limits.MaxConcurrentJobs,
                maxUsers = limits.MaxUsers,
                hasExport = limits.HasExport,
                hasApiAccess = limits.HasApiAccess,
            },
        });
        return response;
    }
}
