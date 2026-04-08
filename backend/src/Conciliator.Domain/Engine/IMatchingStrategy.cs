using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Engine;

public class MatchResult
{
    public bool IsMatch { get; set; }
    public decimal Score { get; set; }
    public List<FieldMatch> FieldMatches { get; set; } = [];
}

public interface IMatchingStrategy
{
    MatchResult Match(DataRecord source, DataRecord target, ReconciliationRule rule, ITransformationEngine transformer);
}

public interface IMatchingStrategyFactory
{
    IMatchingStrategy GetStrategy(Domain.ValueObjects.MatchType matchType);
}
