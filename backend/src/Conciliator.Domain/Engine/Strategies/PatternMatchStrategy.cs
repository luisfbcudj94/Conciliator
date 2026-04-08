using System.Text.RegularExpressions;
using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Engine.Strategies;

public class PatternMatchStrategy : IMatchingStrategy
{
    public MatchResult Match(DataRecord source, DataRecord target, ReconciliationRule rule, ITransformationEngine transformer)
    {
        var sourceValue = transformer.Transform(source.GetValue(rule.SourceField), rule.Transformations)?.ToString() ?? string.Empty;
        var targetValue = transformer.Transform(target.GetValue(rule.TargetField), rule.Transformations)?.ToString() ?? string.Empty;

        bool isMatch;

        if (!string.IsNullOrEmpty(rule.Pattern))
        {
            // Both values must match the provided regex pattern
            var regex = new Regex(rule.Pattern, RegexOptions.Compiled | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));
            var sourceMatch = regex.Match(sourceValue);
            var targetMatch = regex.Match(targetValue);

            isMatch = sourceMatch.Success && targetMatch.Success
                      && string.Equals(sourceMatch.Value, targetMatch.Value, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            // Fallback: case-insensitive equality
            isMatch = string.Equals(sourceValue, targetValue, StringComparison.OrdinalIgnoreCase);
        }

        return new MatchResult
        {
            IsMatch = isMatch,
            Score = isMatch ? 1.0m : 0.0m,
            FieldMatches =
            [
                new FieldMatch
                {
                    FieldName = rule.SourceField,
                    SourceValue = sourceValue,
                    TargetValue = targetValue,
                    IsMatch = isMatch,
                    Confidence = isMatch ? 1.0m : 0.0m,
                    TransformationApplied = $"Pattern:{rule.Pattern ?? "CaseInsensitive"}"
                }
            ]
        };
    }
}
