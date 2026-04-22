using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Entities;

public static class PlanDefinition
{
    public static PlanLimits GetLimits(PlanTier plan) => plan switch
    {
        PlanTier.Starter => new PlanLimits
        {
            MaxRowsPerMonth = 100_000,
            MaxFileSizeBytes = 50L * 1024 * 1024,
            MaxConcurrentJobs = 1,
            MaxUsers = 1,
            DataRetentionDays = 30,
            AllowedMatchTypes = [ValueObjects.MatchType.Exact],
            HasApiAccess = false,
            HasExport = false,
            HasScheduledJobs = false,
        },
        PlanTier.Pro => new PlanLimits
        {
            MaxRowsPerMonth = 1_000_000,
            MaxFileSizeBytes = 250L * 1024 * 1024,
            MaxConcurrentJobs = 3,
            MaxUsers = 5,
            DataRetentionDays = 90,
            AllowedMatchTypes = [ValueObjects.MatchType.Exact, ValueObjects.MatchType.Fuzzy, ValueObjects.MatchType.Numeric, ValueObjects.MatchType.Pattern],
            HasApiAccess = false,
            HasExport = true,
            HasScheduledJobs = false,
        },
        PlanTier.Business => new PlanLimits
        {
            MaxRowsPerMonth = 10_000_000,
            MaxFileSizeBytes = 1L * 1024 * 1024 * 1024,
            MaxConcurrentJobs = 10,
            MaxUsers = 25,
            DataRetentionDays = 365,
            AllowedMatchTypes = [ValueObjects.MatchType.Exact, ValueObjects.MatchType.Fuzzy, ValueObjects.MatchType.Numeric, ValueObjects.MatchType.Pattern],
            HasApiAccess = true,
            HasExport = true,
            HasScheduledJobs = true,
        },
        PlanTier.Enterprise => new PlanLimits
        {
            MaxRowsPerMonth = long.MaxValue,
            MaxFileSizeBytes = 5L * 1024 * 1024 * 1024,
            MaxConcurrentJobs = int.MaxValue,
            MaxUsers = int.MaxValue,
            DataRetentionDays = int.MaxValue,
            AllowedMatchTypes = [ValueObjects.MatchType.Exact, ValueObjects.MatchType.Fuzzy, ValueObjects.MatchType.Numeric, ValueObjects.MatchType.Pattern],
            HasApiAccess = true,
            HasExport = true,
            HasScheduledJobs = true,
        },
        _ => GetLimits(PlanTier.Starter),
    };
}

public class PlanLimits
{
    public long MaxRowsPerMonth { get; init; }
    public long MaxFileSizeBytes { get; init; }
    public int MaxConcurrentJobs { get; init; }
    public int MaxUsers { get; init; }
    public int DataRetentionDays { get; init; }
    public ValueObjects.MatchType[] AllowedMatchTypes { get; init; } = [];
    public bool HasApiAccess { get; init; }
    public bool HasExport { get; init; }
    public bool HasScheduledJobs { get; init; }
}
