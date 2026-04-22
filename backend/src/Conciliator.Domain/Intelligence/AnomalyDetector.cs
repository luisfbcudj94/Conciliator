using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Intelligence;

/// <summary>
/// Analyzes reconciliation results to detect anomalies and patterns.
/// Uses statistical methods (mean, std deviation, z-score) — no external AI needed.
/// </summary>
public static class AnomalyDetector
{
    /// <summary>
    /// Analyzes match results and returns anomaly findings.
    /// Detects: outlier amounts, systematic offsets, missing patterns.
    /// </summary>
    public static AnalysisReport Analyze(List<MatchRecord> matches, List<ReconciliationRule> rules)
    {
        var report = new AnalysisReport();

        var exactMatches = matches.Where(m => m.Status == ValueObjects.MatchStatus.Exact).ToList();
        var partialMatches = matches.Where(m => m.Status == ValueObjects.MatchStatus.Partial).ToList();
        var unmatched = matches.Where(m => m.Status == ValueObjects.MatchStatus.Unmatched).ToList();

        // 1. Detect amount outliers in mismatches
        foreach (var rule in rules.Where(r => r.Purpose == "compare"))
        {
            var diffs = partialMatches
                .SelectMany(m => m.FieldMatches
                    .Where(fm => fm.FieldName == rule.SourceField && !fm.IsMatch)
                    .Select(fm => TryComputeDiff(fm.SourceValue, fm.TargetValue)))
                .Where(d => d.HasValue)
                .Select(d => d!.Value)
                .ToList();

            if (diffs.Count < 3) continue;

            var mean = diffs.Average();
            var stdDev = Math.Sqrt(diffs.Sum(d => Math.Pow(d - mean, 2)) / diffs.Count);

            // Outliers: values beyond 3 standard deviations
            var outlierThreshold = mean + 3 * stdDev;
            var outliers = partialMatches
                .Where(m => m.FieldMatches.Any(fm =>
                    fm.FieldName == rule.SourceField && !fm.IsMatch &&
                    Math.Abs(TryComputeDiff(fm.SourceValue, fm.TargetValue) ?? 0) > outlierThreshold))
                .Take(10)
                .ToList();

            if (outliers.Count > 0)
            {
                report.Findings.Add(new AnomalyFinding
                {
                    Type = "amount_outlier",
                    Severity = "high",
                    Field = rule.SourceField,
                    Description = $"{outliers.Count} records have {rule.SourceField} differences beyond 3σ (>{outlierThreshold:F2})",
                    AffectedCount = outliers.Count,
                    Details = new Dictionary<string, object>
                    {
                        ["mean_diff"] = Math.Round(mean, 4),
                        ["std_dev"] = Math.Round(stdDev, 4),
                        ["threshold"] = Math.Round(outlierThreshold, 4),
                        ["sample_ids"] = outliers.Select(o => o.Id).Take(5).ToList(),
                    },
                });
            }

            // 2. Detect systematic offset (all diffs cluster around same value)
            if (stdDev < Math.Abs(mean) * 0.1 && Math.Abs(mean) > 0.001)
            {
                report.Findings.Add(new AnomalyFinding
                {
                    Type = "systematic_offset",
                    Severity = "medium",
                    Field = rule.SourceField,
                    Description = $"Systematic offset detected in {rule.SourceField}: all differences cluster around {mean:F4}",
                    AffectedCount = diffs.Count,
                    Details = new Dictionary<string, object>
                    {
                        ["mean_offset"] = Math.Round(mean, 4),
                        ["std_dev"] = Math.Round(stdDev, 4),
                    },
                });
            }
        }

        // 3. Detect unmatched record patterns (e.g., all from specific source value)
        if (unmatched.Count > 10)
        {
            foreach (var field in new[] { "Advertiser Name", "AdvertiserName", "MID", "AdvertiserId", "Currency" })
            {
                var values = unmatched
                    .Where(m => m.SourceRecord.ContainsKey(field))
                    .GroupBy(m => m.SourceRecord[field]?.ToString() ?? "")
                    .Where(g => g.Count() >= unmatched.Count * 0.2 && g.Key != "")
                    .OrderByDescending(g => g.Count())
                    .Take(3)
                    .ToList();

                foreach (var group in values)
                {
                    report.Findings.Add(new AnomalyFinding
                    {
                        Type = "unmatched_concentration",
                        Severity = "medium",
                        Field = field,
                        Description = $"{group.Count()} unmatched records ({(double)group.Count() / unmatched.Count * 100:F0}%) have {field}=\"{group.Key}\"",
                        AffectedCount = group.Count(),
                        Details = new Dictionary<string, object>
                        {
                            ["value"] = group.Key,
                            ["percentage"] = Math.Round((double)group.Count() / unmatched.Count * 100, 1),
                        },
                    });
                }
            }
        }

        // 4. Overall health score
        var total = matches.Count;
        if (total > 0)
        {
            var matchRate = (double)(exactMatches.Count + partialMatches.Count) / total;
            report.HealthScore = Math.Round(matchRate * 100, 1);
            report.Summary = matchRate switch
            {
                >= 0.99 => "Excellent — near-perfect reconciliation",
                >= 0.95 => "Good — minor discrepancies to review",
                >= 0.80 => "Fair — significant unmatched records need attention",
                >= 0.50 => "Poor — many records unmatched, check data sources",
                _ => "Critical — majority of records unmatched, verify file compatibility",
            };
        }

        return report;
    }

    private static double? TryComputeDiff(object? sourceVal, object? targetVal)
    {
        var sourceStr = sourceVal?.ToString();
        var targetStr = targetVal?.ToString();
        if (sourceStr is null || targetStr is null) return null;

        if (double.TryParse(sourceStr, out var s) && double.TryParse(targetStr, out var t))
            return s - t;

        return null;
    }
}

public class AnalysisReport
{
    public double HealthScore { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<AnomalyFinding> Findings { get; set; } = [];
}

public class AnomalyFinding
{
    public string Type { get; set; } = string.Empty;
    public string Severity { get; set; } = "info";
    public string Field { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int AffectedCount { get; set; }
    public Dictionary<string, object> Details { get; set; } = [];
}
