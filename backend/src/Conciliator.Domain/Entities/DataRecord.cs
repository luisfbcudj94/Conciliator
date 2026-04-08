namespace Conciliator.Domain.Entities;

public class DataRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public int RowIndex { get; set; }
    public Dictionary<string, object?> Fields { get; set; } = new();

    public object? GetValue(string fieldName)
    {
        Fields.TryGetValue(fieldName, out var value);
        return value;
    }
}
