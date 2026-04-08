using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Engine.Strategies;

public class MatchingStrategyFactory : IMatchingStrategyFactory
{
    private readonly Dictionary<ValueObjects.MatchType, IMatchingStrategy> _strategies = new()
    {
        { ValueObjects.MatchType.Exact, new ExactMatchStrategy() },
        { ValueObjects.MatchType.Fuzzy, new FuzzyMatchStrategy() },
        { ValueObjects.MatchType.Numeric, new NumericMatchStrategy() },
        { ValueObjects.MatchType.Pattern, new PatternMatchStrategy() },
    };

    public IMatchingStrategy GetStrategy(ValueObjects.MatchType matchType)
    {
        if (_strategies.TryGetValue(matchType, out var strategy))
            return strategy;

        throw new ArgumentException($"No matching strategy found for type: {matchType}");
    }
}
