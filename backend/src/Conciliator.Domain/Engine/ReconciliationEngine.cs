using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Engine;

public class ReconciliationEngine : IReconciliationEngine
{
    private readonly IMatchingStrategyFactory _strategyFactory;
    private readonly ITransformationEngine _transformer;

    public ReconciliationEngine(IMatchingStrategyFactory strategyFactory, ITransformationEngine transformer)
    {
        _strategyFactory = strategyFactory;
        _transformer = transformer;
    }

    public ChunkReconciliationResult ReconcileChunk(
        List<DataRecord> sourceRecords,
        List<DataRecord> targetRecords,
        List<ReconciliationRule> rules,
        string jobId)
    {
        var result = new ChunkReconciliationResult();
        var activeRules = rules.Where(r => r.IsActive).OrderByDescending(r => r.Priority).ToList();

        if (activeRules.Count == 0)
            return result;

        var matchedTargetIds = new HashSet<string>();
        var matchedSourceIds = new HashSet<string>();

        // Filter out excluded records
        var filteredSource = FilterExclusions(sourceRecords, activeRules);
        var filteredTarget = FilterExclusions(targetRecords, activeRules);

        foreach (var source in filteredSource)
        {
            var bestMatch = FindBestMatch(source, filteredTarget, activeRules, matchedTargetIds);

            if (bestMatch is not null)
            {
                matchedSourceIds.Add(source.Id);
                matchedTargetIds.Add(bestMatch.TargetRecordId!);

                bestMatch.JobId = jobId;
                bestMatch.SourceRecord = source.Fields;
                result.Matches.Add(bestMatch);

                if (bestMatch.Status == MatchStatus.Exact)
                    result.MatchedCount++;
                else
                    result.PartialMatchCount++;
            }
            else
            {
                result.UnmatchedCount++;
                result.Matches.Add(new MatchRecord
                {
                    JobId = jobId,
                    SourceRecordId = source.Id,
                    Status = MatchStatus.Unmatched,
                    Score = 0,
                    SourceRecord = source.Fields,
                });
            }
        }

        return result;
    }

    private MatchRecord? FindBestMatch(
        DataRecord source,
        List<DataRecord> targets,
        List<ReconciliationRule> rules,
        HashSet<string> alreadyMatched)
    {
        MatchRecord? bestRecord = null;
        decimal bestScore = 0;

        foreach (var target in targets)
        {
            if (alreadyMatched.Contains(target.Id))
                continue;

            var allFieldMatches = new List<FieldMatch>();
            decimal totalScore = 0;
            int ruleCount = 0;
            bool allRulesMatch = true;

            foreach (var rule in rules)
            {
                var strategy = _strategyFactory.GetStrategy(rule.MatchType);
                var matchResult = strategy.Match(source, target, rule, _transformer);

                allFieldMatches.AddRange(matchResult.FieldMatches);
                totalScore += matchResult.Score;
                ruleCount++;

                if (!matchResult.IsMatch)
                    allRulesMatch = false;
            }

            var avgScore = ruleCount > 0 ? totalScore / ruleCount : 0;

            if (avgScore > bestScore)
            {
                bestScore = avgScore;

                var status = allRulesMatch
                    ? MatchStatus.Exact
                    : avgScore >= 0.5m ? MatchStatus.Partial : MatchStatus.Unmatched;

                if (status != MatchStatus.Unmatched)
                {
                    bestRecord = new MatchRecord
                    {
                        SourceRecordId = source.Id,
                        TargetRecordId = target.Id,
                        Status = status,
                        Score = avgScore,
                        FieldMatches = allFieldMatches,
                        AppliedRules = rules.Select(r => r.Id).ToList(),
                        TargetRecord = target.Fields,
                    };
                }
            }
        }

        return bestRecord;
    }

    private static List<DataRecord> FilterExclusions(List<DataRecord> records, List<ReconciliationRule> rules)
    {
        var exclusions = rules.SelectMany(r => r.Exclusions).ToList();
        if (exclusions.Count == 0)
            return records;

        return records.Where(record =>
        {
            foreach (var exclusion in exclusions)
            {
                var value = record.GetValue(exclusion.Field)?.ToString();
                if (value is null) continue;

                if (exclusion.Values.Contains(value, StringComparer.OrdinalIgnoreCase))
                    return false;

                if (!string.IsNullOrEmpty(exclusion.Pattern))
                {
                    try
                    {
                        if (System.Text.RegularExpressions.Regex.IsMatch(value, exclusion.Pattern,
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase,
                            TimeSpan.FromSeconds(1)))
                            return false;
                    }
                    catch { /* skip invalid patterns */ }
                }
            }
            return true;
        }).ToList();
    }
}
