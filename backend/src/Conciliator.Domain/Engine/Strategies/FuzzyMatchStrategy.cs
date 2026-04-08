using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Engine.Strategies;

public class FuzzyMatchStrategy : IMatchingStrategy
{
    public MatchResult Match(DataRecord source, DataRecord target, ReconciliationRule rule, ITransformationEngine transformer)
    {
        var sourceValue = transformer.Transform(source.GetValue(rule.SourceField), rule.Transformations)?.ToString() ?? string.Empty;
        var targetValue = transformer.Transform(target.GetValue(rule.TargetField), rule.Transformations)?.ToString() ?? string.Empty;

        var similarity = CalculateSimilarity(sourceValue, targetValue);
        var threshold = rule.Tolerance.HasValue ? rule.Tolerance.Value : 0.85m;
        var isMatch = similarity >= threshold;

        return new MatchResult
        {
            IsMatch = isMatch,
            Score = similarity,
            FieldMatches =
            [
                new FieldMatch
                {
                    FieldName = rule.SourceField,
                    SourceValue = sourceValue,
                    TargetValue = targetValue,
                    IsMatch = isMatch,
                    Confidence = similarity,
                    TransformationApplied = "Levenshtein"
                }
            ]
        };
    }

    private static decimal CalculateSimilarity(string s1, string s2)
    {
        if (string.IsNullOrEmpty(s1) && string.IsNullOrEmpty(s2)) return 1.0m;
        if (string.IsNullOrEmpty(s1) || string.IsNullOrEmpty(s2)) return 0.0m;

        var distance = LevenshteinDistance(s1, s2);
        var maxLength = Math.Max(s1.Length, s2.Length);
        return 1.0m - (decimal)distance / maxLength;
    }

    private static int LevenshteinDistance(string s1, string s2)
    {
        var n = s1.Length;
        var m = s2.Length;
        var d = new int[n + 1, m + 1];

        for (var i = 0; i <= n; i++) d[i, 0] = i;
        for (var j = 0; j <= m; j++) d[0, j] = j;

        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                var cost = s1[i - 1] == s2[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);
            }
        }

        return d[n, m];
    }
}
