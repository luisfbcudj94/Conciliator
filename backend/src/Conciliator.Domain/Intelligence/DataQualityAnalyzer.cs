using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Intelligence;

/// <summary>
/// Evaluates data quality before reconciliation — detects issues that cause mismatches.
/// Gives users actionable insights before they waste processing time.
/// </summary>
public static class DataQualityAnalyzer
{
    public static DataQualityReport Analyze(List<ColumnInfo> columns, int rowCount)
    {
        var report = new DataQualityReport { TotalRows = rowCount, TotalColumns = columns.Count };
        var totalScore = 0.0;

        foreach (var col in columns)
        {
            var issue = new ColumnQualityIssue { ColumnName = col.Name, DetectedType = col.DetectedType.ToString() };

            // Null ratio
            var nullRatio = rowCount > 0 ? (double)col.NullCount / rowCount : 0;
            issue.NullPercentage = Math.Round(nullRatio * 100, 1);

            if (nullRatio > 0.5)
            {
                issue.Issues.Add($"High null ratio ({issue.NullPercentage}%) — most values are missing");
                issue.Severity = "high";
            }
            else if (nullRatio > 0.1)
            {
                issue.Issues.Add($"Moderate null ratio ({issue.NullPercentage}%) — some values missing");
                issue.Severity = "medium";
            }

            // Check sample value consistency
            if (col.SampleValues.Count > 0)
            {
                // Mixed types detection
                var numericCount = col.SampleValues.Count(v => double.TryParse(v, out _));
                var dateCount = col.SampleValues.Count(v => DateTime.TryParse(v, out _));
                var mixedTypes = numericCount > 0 && numericCount < col.SampleValues.Count && col.DetectedType == ValueObjects.DataType.String;

                if (mixedTypes)
                {
                    issue.Issues.Add("Mixed data types detected — some values are numeric, others are text");
                    issue.Severity = issue.Severity == "high" ? "high" : "medium";
                }

                // Leading/trailing whitespace
                var whitespaceCount = col.SampleValues.Count(v => v != v.Trim());
                if (whitespaceCount > 0)
                {
                    issue.Issues.Add($"Whitespace detected in {whitespaceCount} sample values — consider Trim transformation");
                    issue.Severity ??= "low";
                }

                // Case inconsistency
                var hasUpper = col.SampleValues.Any(v => v != v.ToLower() && v == v.ToUpper());
                var hasLower = col.SampleValues.Any(v => v != v.ToUpper() && v == v.ToLower());
                var hasMixed = col.SampleValues.Any(v => v != v.ToUpper() && v != v.ToLower());
                if ((hasUpper ? 1 : 0) + (hasLower ? 1 : 0) + (hasMixed ? 1 : 0) > 1)
                {
                    issue.Issues.Add("Inconsistent casing — consider UpperCase/LowerCase transformation or CaseInsensitive matching");
                    issue.Severity ??= "low";
                }

                // Uniqueness (for potential key columns)
                var uniqueRatio = (double)col.SampleValues.Distinct(StringComparer.Ordinal).Count() / col.SampleValues.Count;
                issue.UniquenessRatio = Math.Round(uniqueRatio, 2);

                if (uniqueRatio > 0.95)
                    issue.SuggestedRole = "Likely a key/ID column (high uniqueness)";
                else if (uniqueRatio < 0.1)
                    issue.SuggestedRole = "Likely a category column (low uniqueness)";
            }

            // Column quality score (0-100)
            var colScore = 100.0;
            colScore -= nullRatio * 50;
            colScore -= issue.Issues.Count * 10;
            issue.QualityScore = Math.Max(0, Math.Round(colScore, 0));
            totalScore += issue.QualityScore;

            if (issue.Issues.Count > 0 || issue.NullPercentage > 0)
                report.ColumnIssues.Add(issue);
        }

        report.OverallScore = columns.Count > 0
            ? Math.Round(totalScore / columns.Count, 0)
            : 100;

        report.Summary = report.OverallScore switch
        {
            >= 90 => "Excellent data quality — ready for reconciliation",
            >= 70 => "Good quality — minor issues that may affect match rates",
            >= 50 => "Fair quality — review issues before reconciliation",
            _ => "Poor quality — significant data issues need fixing first",
        };

        return report;
    }
}

public class DataQualityReport
{
    public int TotalRows { get; set; }
    public int TotalColumns { get; set; }
    public double OverallScore { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<ColumnQualityIssue> ColumnIssues { get; set; } = [];
}

public class ColumnQualityIssue
{
    public string ColumnName { get; set; } = string.Empty;
    public string DetectedType { get; set; } = string.Empty;
    public double NullPercentage { get; set; }
    public double UniquenessRatio { get; set; }
    public double QualityScore { get; set; }
    public string? Severity { get; set; }
    public string? SuggestedRole { get; set; }
    public List<string> Issues { get; set; } = [];
}
