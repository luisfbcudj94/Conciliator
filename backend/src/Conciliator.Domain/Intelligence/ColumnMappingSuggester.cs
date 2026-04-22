using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Intelligence;

/// <summary>
/// Analyzes source and target file columns to suggest optimal mappings.
/// Uses header similarity (Levenshtein), data type compatibility, and sample value overlap.
/// No external AI service needed — pure algorithmic approach.
/// </summary>
public static class ColumnMappingSuggester
{
    public static List<MappingSuggestion> SuggestMappings(
        List<ColumnInfo> sourceColumns,
        List<ColumnInfo> targetColumns)
    {
        var suggestions = new List<MappingSuggestion>();
        var usedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Pass 1: Exact name matches (case-insensitive)
        foreach (var src in sourceColumns)
        {
            var exactMatch = targetColumns.FirstOrDefault(t =>
                !usedTargets.Contains(t.Name) &&
                NormalizeName(src.Name) == NormalizeName(t.Name));

            if (exactMatch is not null)
            {
                suggestions.Add(new MappingSuggestion
                {
                    SourceColumn = src.Name,
                    TargetColumn = exactMatch.Name,
                    Confidence = 1.0,
                    Reason = "Exact name match",
                    SuggestedPurpose = GuessPurpose(src.Name),
                });
                usedTargets.Add(exactMatch.Name);
            }
        }

        // Pass 2: Fuzzy name matching + type compatibility for remaining columns
        foreach (var src in sourceColumns.Where(s => !suggestions.Any(sg => sg.SourceColumn == s.Name)))
        {
            var candidates = targetColumns
                .Where(t => !usedTargets.Contains(t.Name))
                .Select(t => new
                {
                    Target = t,
                    NameScore = ComputeNameSimilarity(src.Name, t.Name),
                    TypeScore = src.DetectedType == t.DetectedType ? 0.3 : 0.0,
                    SampleOverlap = ComputeSampleOverlap(src.SampleValues, t.SampleValues),
                })
                .Select(c => new
                {
                    c.Target,
                    TotalScore = c.NameScore * 0.5 + c.TypeScore + c.SampleOverlap * 0.2,
                    c.NameScore,
                    c.SampleOverlap,
                })
                .Where(c => c.TotalScore >= 0.4)
                .OrderByDescending(c => c.TotalScore)
                .ToList();

            var best = candidates.FirstOrDefault();
            if (best is not null)
            {
                var reason = best.NameScore >= 0.8
                    ? "Similar column names"
                    : best.SampleOverlap >= 0.5
                        ? "Sample value overlap detected"
                        : "Name + type similarity";

                suggestions.Add(new MappingSuggestion
                {
                    SourceColumn = src.Name,
                    TargetColumn = best.Target.Name,
                    Confidence = Math.Round(best.TotalScore, 2),
                    Reason = reason,
                    SuggestedPurpose = GuessPurpose(src.Name),
                });
                usedTargets.Add(best.Target.Name);
            }
        }

        return suggestions.OrderByDescending(s => s.Confidence).ToList();
    }

    private static string NormalizeName(string name)
    {
        return name
            .Replace(" ", "").Replace("_", "").Replace("-", "")
            .Replace("(", "").Replace(")", "")
            .ToLowerInvariant();
    }

    private static double ComputeNameSimilarity(string a, string b)
    {
        var na = NormalizeName(a);
        var nb = NormalizeName(b);

        if (na == nb) return 1.0;

        // Check if one contains the other
        if (na.Contains(nb) || nb.Contains(na))
            return 0.85;

        // Levenshtein distance
        var distance = LevenshteinDistance(na, nb);
        var maxLen = Math.Max(na.Length, nb.Length);
        if (maxLen == 0) return 0;

        return Math.Max(0, 1.0 - (double)distance / maxLen);
    }

    private static double ComputeSampleOverlap(List<string> samplesA, List<string> samplesB)
    {
        if (samplesA.Count == 0 || samplesB.Count == 0) return 0;

        var setB = new HashSet<string>(samplesB, StringComparer.OrdinalIgnoreCase);
        var overlap = samplesA.Count(s => setB.Contains(s));
        return (double)overlap / Math.Max(samplesA.Count, 1);
    }

    private static string GuessPurpose(string columnName)
    {
        var lower = columnName.ToLowerInvariant();

        // Common key field patterns
        var keyPatterns = new[] { "id", "number", "reference", "ref", "code", "key", "sku", "transaction" };
        if (keyPatterns.Any(p => lower.Contains(p)))
            return "key";

        return "compare";
    }

    private static int LevenshteinDistance(string s, string t)
    {
        var n = s.Length;
        var m = t.Length;
        var d = new int[n + 1, m + 1];

        for (var i = 0; i <= n; i++) d[i, 0] = i;
        for (var j = 0; j <= m; j++) d[0, j] = j;

        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                var cost = s[i - 1] == t[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);
            }
        }

        return d[n, m];
    }
}

public class MappingSuggestion
{
    public string SourceColumn { get; set; } = string.Empty;
    public string TargetColumn { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string SuggestedPurpose { get; set; } = "compare";
}
