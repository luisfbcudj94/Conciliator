using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Conciliator.Infrastructure.Metering;

/// <summary>
/// Tracks and enforces usage limits per tenant based on their plan tier.
/// All increments are atomic via Cosmos upsert with optimistic concurrency.
/// </summary>
public sealed class UsageMeteringService
{
    private readonly IUsageRepository _usageRepo;
    private readonly ITenantRepository _tenantRepo;
    private readonly ILogger<UsageMeteringService> _logger;

    public UsageMeteringService(
        IUsageRepository usageRepo,
        ITenantRepository tenantRepo,
        ILogger<UsageMeteringService> logger)
    {
        _usageRepo = usageRepo;
        _tenantRepo = tenantRepo;
        _logger = logger;
    }

    public async Task<UsageCheckResult> CheckFileUploadAsync(string tenantId, long fileSizeBytes, CancellationToken ct = default)
    {
        var limits = await GetLimitsAsync(tenantId, ct);

        if (fileSizeBytes > limits.MaxFileSizeBytes)
        {
            return UsageCheckResult.Denied(
                $"File size ({fileSizeBytes / (1024 * 1024):F1} MB) exceeds plan limit ({limits.MaxFileSizeBytes / (1024 * 1024)} MB). Upgrade your plan.");
        }

        return UsageCheckResult.Allowed();
    }

    public async Task<UsageCheckResult> CheckJobStartAsync(string tenantId, int sourceRowCount, CancellationToken ct = default)
    {
        var limits = await GetLimitsAsync(tenantId, ct);
        var usage = await GetOrCreateUsageAsync(tenantId, ct);

        if (usage.RowsProcessed + sourceRowCount > limits.MaxRowsPerMonth)
        {
            return UsageCheckResult.Denied(
                $"Processing {sourceRowCount:N0} rows would exceed monthly limit ({limits.MaxRowsPerMonth:N0} rows). You've used {usage.RowsProcessed:N0}. Upgrade your plan.");
        }

        if (usage.ActiveJobCount >= limits.MaxConcurrentJobs)
        {
            return UsageCheckResult.Denied(
                $"Maximum concurrent jobs reached ({limits.MaxConcurrentJobs}). Wait for a job to complete or upgrade your plan.");
        }

        return UsageCheckResult.Allowed();
    }

    public async Task<UsageCheckResult> CheckExportAsync(string tenantId, CancellationToken ct = default)
    {
        var limits = await GetLimitsAsync(tenantId, ct);

        if (!limits.HasExport)
        {
            return UsageCheckResult.Denied("Export is not available on your plan. Upgrade to Pro or higher.");
        }

        return UsageCheckResult.Allowed();
    }

    public async Task IncrementFileUploadAsync(string tenantId, long fileSizeBytes, CancellationToken ct = default)
    {
        var usage = await GetOrCreateUsageAsync(tenantId, ct);
        usage.FilesUploaded++;
        usage.StorageBytesUsed += fileSizeBytes;
        await _usageRepo.UpsertAsync(usage, ct);
    }

    public async Task IncrementJobStartAsync(string tenantId, CancellationToken ct = default)
    {
        var usage = await GetOrCreateUsageAsync(tenantId, ct);
        usage.JobsRun++;
        usage.ActiveJobCount++;
        await _usageRepo.UpsertAsync(usage, ct);
    }

    public async Task IncrementRowsProcessedAsync(string tenantId, long rows, CancellationToken ct = default)
    {
        var usage = await GetOrCreateUsageAsync(tenantId, ct);
        usage.RowsProcessed += rows;
        await _usageRepo.UpsertAsync(usage, ct);
    }

    public async Task DecrementActiveJobAsync(string tenantId, CancellationToken ct = default)
    {
        var usage = await GetOrCreateUsageAsync(tenantId, ct);
        usage.ActiveJobCount = Math.Max(0, usage.ActiveJobCount - 1);
        await _usageRepo.UpsertAsync(usage, ct);
    }

    private async Task<PlanLimits> GetLimitsAsync(string tenantId, CancellationToken ct)
    {
        var tenant = await _tenantRepo.GetAsync(tenantId, ct);
        return PlanDefinition.GetLimits(tenant?.Plan ?? PlanTier.Starter);
    }

    private async Task<UsageRecord> GetOrCreateUsageAsync(string tenantId, CancellationToken ct)
    {
        var period = UsageRecord.CurrentPeriod();
        var usage = await _usageRepo.GetAsync(tenantId, period, ct);

        if (usage is not null) return usage;

        return new UsageRecord
        {
            TenantId = tenantId,
            Period = period,
        };
    }
}

public class UsageCheckResult
{
    public bool IsAllowed { get; init; }
    public string? DenialReason { get; init; }

    public static UsageCheckResult Allowed() => new() { IsAllowed = true };
    public static UsageCheckResult Denied(string reason) => new() { IsAllowed = false, DenialReason = reason };
}
