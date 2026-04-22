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

        // For large datasets, use exact rules as anchors to drastically reduce candidate scans.
        var exactRules = activeRules.Where(IsAnchorRule).ToList();
        var anchorRule = exactRules.FirstOrDefault();
        Dictionary<string, List<DataRecord>>? targetIndex = null;
        if (anchorRule is not null)
        {
            targetIndex = BuildTargetIndex(filteredTarget, anchorRule);
        }

        foreach (var source in filteredSource)
        {
            var candidates = targetIndex is null || anchorRule is null
                ? filteredTarget
                : GetAnchorCandidates(source, anchorRule, exactRules, targetIndex);

            var bestMatch = FindBestMatch(source, candidates, activeRules, matchedTargetIds);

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

    private static bool IsAnchorRule(ReconciliationRule rule)
    {
        return rule.MatchType == Conciliator.Domain.ValueObjects.MatchType.Exact
            && !string.IsNullOrWhiteSpace(rule.SourceField)
            && !string.IsNullOrWhiteSpace(rule.TargetField);
    }

    private Dictionary<string, List<DataRecord>> BuildTargetIndex(List<DataRecord> targets, ReconciliationRule anchorRule)
    {
        var comparer = anchorRule.CaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var index = new Dictionary<string, List<DataRecord>>(comparer);

        foreach (var target in targets)
        {
            var transformed = _transformer.Transform(target.GetValue(anchorRule.TargetField), anchorRule.Transformations);
            var key = transformed?.ToString() ?? string.Empty;

            // Empty keys often create huge low-signal buckets; treat them as no-candidate.
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            if (!index.TryGetValue(key, out var bucket))
            {
                bucket = [];
                index[key] = bucket;
            }

            bucket.Add(target);
        }

        return index;
    }

    private List<DataRecord> GetAnchorCandidates(
        DataRecord source,
        ReconciliationRule anchorRule,
        List<ReconciliationRule> exactRules,
        Dictionary<string, List<DataRecord>> targetIndex)
    {
        var transformed = _transformer.Transform(source.GetValue(anchorRule.SourceField), anchorRule.Transformations);
        var key = transformed?.ToString() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(key))
        {
            return [];
        }

        if (!targetIndex.TryGetValue(key, out var bucket))
        {
            return [];
        }

        if (exactRules.Count <= 1)
        {
            return bucket;
        }

        return FilterByAdditionalExactRules(source, bucket, exactRules.Skip(1).ToList());
    }

    private List<DataRecord> FilterByAdditionalExactRules(
        DataRecord source,
        List<DataRecord> candidates,
        List<ReconciliationRule> additionalExactRules)
    {
        var sourceValuesByRuleId = additionalExactRules.ToDictionary(
            rule => rule.Id,
            rule => _transformer.Transform(source.GetValue(rule.SourceField), rule.Transformations)?.ToString() ?? string.Empty,
            StringComparer.Ordinal);

        return candidates.Where(target =>
        {
            foreach (var rule in additionalExactRules)
            {
                var targetValue = _transformer.Transform(target.GetValue(rule.TargetField), rule.Transformations)?.ToString() ?? string.Empty;
                if (!string.Equals(sourceValuesByRuleId[rule.Id], targetValue, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }).ToList();
    }

    private MatchRecord? FindBestMatch(
        DataRecord source,
        List<DataRecord> targets,
        List<ReconciliationRule> rules,
        HashSet<string> alreadyMatched)
    {
        // Split rules into key (join) and compare (field-level diff) tiers.
        var keyRules = rules.Where(r => !string.Equals(r.Purpose, "compare", StringComparison.OrdinalIgnoreCase)).ToList();
        var compareRules = rules.Where(r => string.Equals(r.Purpose, "compare", StringComparison.OrdinalIgnoreCase)).ToList();

        // If no key rules, treat all rules as key rules (backward compat).
        if (keyRules.Count == 0)
        {
            keyRules = rules;
            compareRules = [];
        }

        MatchRecord? bestRecord = null;
        decimal bestScore = 0;

        foreach (var target in targets)
        {
            if (alreadyMatched.Contains(target.Id))
                continue;

            // --- Tier 1: Key rules must ALL match for this target to be a candidate ---
            var keyFieldMatches = new List<FieldMatch>();
            bool allKeysMatch = true;
            decimal keyScore = 0;

            foreach (var rule in keyRules)
            {
                var strategy = _strategyFactory.GetStrategy(rule.MatchType);
                var matchResult = strategy.Match(source, target, rule, _transformer);
                keyFieldMatches.AddRange(matchResult.FieldMatches);
                keyScore += matchResult.Score;
                if (!matchResult.IsMatch)
                    allKeysMatch = false;
            }

            if (!allKeysMatch)
                continue; // Keys don't match — skip this candidate entirely

            // --- Tier 2: Compare rules evaluated only on key-matched records ---
            var compareFieldMatches = new List<FieldMatch>();
            bool allComparesMatch = true;
            decimal compareScore = 0;

            foreach (var rule in compareRules)
            {
                var strategy = _strategyFactory.GetStrategy(rule.MatchType);
                var matchResult = strategy.Match(source, target, rule, _transformer);
                compareFieldMatches.AddRange(matchResult.FieldMatches);
                compareScore += matchResult.Score;
                if (!matchResult.IsMatch)
                    allComparesMatch = false;
            }

            var totalRuleCount = keyRules.Count + compareRules.Count;
            var totalScore = totalRuleCount > 0 ? (keyScore + compareScore) / totalRuleCount : 1m;

            if (totalScore > bestScore || bestRecord is null)
            {
                bestScore = totalScore;

                // Exact = all keys match AND all comparisons match
                // Partial = keys match but some comparisons differ
                var status = allComparesMatch
                    ? MatchStatus.Exact
                    : MatchStatus.Partial;

                bestRecord = new MatchRecord
                {
                    SourceRecordId = source.Id,
                    TargetRecordId = target.Id,
                    Status = status,
                    Score = totalScore,
                    FieldMatches = [.. keyFieldMatches, .. compareFieldMatches],
                    AppliedRules = rules.Select(r => r.Id).ToList(),
                    TargetRecord = target.Fields,
                };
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
