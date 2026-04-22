using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Intelligence;

/// <summary>
/// Generates trend analytics by comparing reconciliation results over time.
/// This is the #1 feature enterprise customers request — shows whether
/// data quality is improving or degrading month-over-month.
/// </summary>
public static class TrendAnalyzer
{
    public static TrendReport Analyze(List<ReconciliationJob> jobs)
    {
        if (jobs.Count == 0)
            return new TrendReport();

        var completed = jobs
            .Where(j => j.Status == JobStatus.Completed && j.CompletedAt.HasValue)
            .OrderBy(j => j.CompletedAt)
            .ToList();

        if (completed.Count == 0)
            return new TrendReport();

        var dataPoints = completed.Select(j =>
        {
            var total = j.MatchedCount + j.UnmatchedCount + j.PartialMatchCount;
            return new TrendDataPoint
            {
                JobId = j.Id,
                Date = j.CompletedAt!.Value,
                SourceFile = j.SourceFileName,
                TargetFile = j.TargetFileName,
                TotalRecords = total,
                MatchedCount = j.MatchedCount,
                UnmatchedCount = j.UnmatchedCount,
                PartialMatchCount = j.PartialMatchCount,
                MatchRate = total > 0 ? Math.Round((double)(j.MatchedCount + j.PartialMatchCount) / total * 100, 1) : 0,
                ProcessingTimeMs = j.ProcessingTimeMs,
            };
        }).ToList();

        var matchRates = dataPoints.Select(d => d.MatchRate).ToList();
        var avgMatchRate = matchRates.Average();
        var latestRate = matchRates.Last();
        var previousRate = matchRates.Count > 1 ? matchRates[^2] : latestRate;

        return new TrendReport
        {
            DataPoints = dataPoints,
            Summary = new TrendSummary
            {
                TotalJobs = completed.Count,
                AverageMatchRate = Math.Round(avgMatchRate, 1),
                LatestMatchRate = latestRate,
                MatchRateTrend = latestRate - previousRate,
                TrendDirection = latestRate > previousRate ? "improving" : latestRate < previousRate ? "declining" : "stable",
                BestMatchRate = matchRates.Max(),
                WorstMatchRate = matchRates.Min(),
                TotalRowsProcessed = dataPoints.Sum(d => (long)d.TotalRecords),
                AverageProcessingTimeMs = (long)dataPoints.Average(d => d.ProcessingTimeMs),
                FirstJobDate = dataPoints.First().Date,
                LastJobDate = dataPoints.Last().Date,
            },
            // Group by month for chart data
            MonthlyAggregates = dataPoints
                .GroupBy(d => new { d.Date.Year, d.Date.Month })
                .Select(g => new MonthlyAggregate
                {
                    Period = $"{g.Key.Year}-{g.Key.Month:D2}",
                    JobCount = g.Count(),
                    AverageMatchRate = Math.Round(g.Average(d => d.MatchRate), 1),
                    TotalRowsProcessed = g.Sum(d => (long)d.TotalRecords),
                    TotalUnmatched = g.Sum(d => d.UnmatchedCount),
                })
                .OrderBy(m => m.Period)
                .ToList(),
        };
    }
}

public class TrendReport
{
    public List<TrendDataPoint> DataPoints { get; set; } = [];
    public TrendSummary Summary { get; set; } = new();
    public List<MonthlyAggregate> MonthlyAggregates { get; set; } = [];
}

public class TrendDataPoint
{
    public string JobId { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string SourceFile { get; set; } = string.Empty;
    public string TargetFile { get; set; } = string.Empty;
    public int TotalRecords { get; set; }
    public int MatchedCount { get; set; }
    public int UnmatchedCount { get; set; }
    public int PartialMatchCount { get; set; }
    public double MatchRate { get; set; }
    public long ProcessingTimeMs { get; set; }
}

public class TrendSummary
{
    public int TotalJobs { get; set; }
    public double AverageMatchRate { get; set; }
    public double LatestMatchRate { get; set; }
    public double MatchRateTrend { get; set; }
    public string TrendDirection { get; set; } = "stable";
    public double BestMatchRate { get; set; }
    public double WorstMatchRate { get; set; }
    public long TotalRowsProcessed { get; set; }
    public long AverageProcessingTimeMs { get; set; }
    public DateTime FirstJobDate { get; set; }
    public DateTime LastJobDate { get; set; }
}

public class MonthlyAggregate
{
    public string Period { get; set; } = string.Empty;
    public int JobCount { get; set; }
    public double AverageMatchRate { get; set; }
    public long TotalRowsProcessed { get; set; }
    public int TotalUnmatched { get; set; }
}
