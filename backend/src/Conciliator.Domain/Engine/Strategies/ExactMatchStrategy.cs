using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Engine.Strategies;

public class ExactMatchStrategy : IMatchingStrategy
{
    public MatchResult Match(DataRecord source, DataRecord target, ReconciliationRule rule, ITransformationEngine transformer)
    {
        var sourceValue = transformer.Transform(source.GetValue(rule.SourceField), rule.Transformations);
        var targetValue = transformer.Transform(target.GetValue(rule.TargetField), rule.Transformations);

        var sourceStr = sourceValue?.ToString() ?? string.Empty;
        var targetStr = targetValue?.ToString() ?? string.Empty;

        var comparison = rule.CaseInsensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var isMatch = string.Equals(sourceStr, targetStr, comparison);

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
                    Confidence = isMatch ? 1.0m : 0.0m
                }
            ]
        };
    }
}
