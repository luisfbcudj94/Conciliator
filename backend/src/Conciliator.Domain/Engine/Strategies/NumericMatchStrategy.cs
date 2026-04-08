using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Engine.Strategies;

public class NumericMatchStrategy : IMatchingStrategy
{
    public MatchResult Match(DataRecord source, DataRecord target, ReconciliationRule rule, ITransformationEngine transformer)
    {
        var sourceRaw = transformer.Transform(source.GetValue(rule.SourceField), rule.Transformations);
        var targetRaw = transformer.Transform(target.GetValue(rule.TargetField), rule.Transformations);

        var sourceParsed = TryParseDecimal(sourceRaw);
        var targetParsed = TryParseDecimal(targetRaw);

        if (!sourceParsed.HasValue || !targetParsed.HasValue)
        {
            return new MatchResult
            {
                IsMatch = false,
                Score = 0.0m,
                FieldMatches =
                [
                    new FieldMatch
                    {
                        FieldName = rule.SourceField,
                        SourceValue = sourceRaw,
                        TargetValue = targetRaw,
                        IsMatch = false,
                        Confidence = 0.0m,
                        TransformationApplied = "NumericParseFailed"
                    }
                ]
            };
        }

        var tolerance = rule.Tolerance ?? 0.0m;
        var difference = Math.Abs(sourceParsed.Value - targetParsed.Value);
        var isMatch = difference <= tolerance;

        decimal score;
        if (tolerance == 0)
        {
            score = isMatch ? 1.0m : 0.0m;
        }
        else
        {
            score = Math.Max(0, 1.0m - difference / tolerance);
        }

        return new MatchResult
        {
            IsMatch = isMatch,
            Score = score,
            FieldMatches =
            [
                new FieldMatch
                {
                    FieldName = rule.SourceField,
                    SourceValue = sourceParsed.Value,
                    TargetValue = targetParsed.Value,
                    IsMatch = isMatch,
                    Confidence = score,
                    TransformationApplied = $"NumericTolerance:{tolerance}"
                }
            ]
        };
    }

    private static decimal? TryParseDecimal(object? value)
    {
        if (value is decimal d) return d;
        if (value is double dbl) return (decimal)dbl;
        if (value is float f) return (decimal)f;
        if (value is int i) return i;
        if (value is long l) return l;
        if (decimal.TryParse(value?.ToString(), out var parsed)) return parsed;
        return null;
    }
}
