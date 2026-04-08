namespace Conciliator.Domain.ValueObjects;

public enum MatchStatus
{
    Exact = 0,
    Partial = 1,
    Unmatched = 2
}

public enum MatchType
{
    Exact = 0,
    Fuzzy = 1,
    Numeric = 2,
    Pattern = 3
}

public enum TransformationType
{
    Trim = 0,
    UpperCase = 1,
    LowerCase = 2,
    Replace = 3,
    Remove = 4,
    Regex = 5
}

public enum JobStatus
{
    Queued = 0,
    Processing = 1,
    Completed = 2,
    Failed = 3
}

public enum DataType
{
    String = 0,
    Number = 1,
    Date = 2,
    Boolean = 3
}
