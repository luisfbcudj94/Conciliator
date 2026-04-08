using System.Text.RegularExpressions;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Engine.Transformations;

public class TransformationEngine : ITransformationEngine
{
    public object? Transform(object? value, List<TransformationConfig> transformations)
    {
        if (value is null || transformations.Count == 0)
            return value;

        var result = value;

        foreach (var transformation in transformations)
        {
            result = ApplyTransformation(result, transformation);
        }

        return result;
    }

    private static object? ApplyTransformation(object? value, TransformationConfig config)
    {
        if (value is null) return null;

        var str = value.ToString() ?? string.Empty;

        return config.Type switch
        {
            TransformationType.Trim => str.Trim(),
            TransformationType.UpperCase => str.ToUpperInvariant(),
            TransformationType.LowerCase => str.ToLowerInvariant(),
            TransformationType.Replace => ApplyReplace(str, config.Parameters),
            TransformationType.Remove => ApplyRemove(str, config.Parameters),
            TransformationType.Regex => ApplyRegex(str, config.Parameters),
            _ => value
        };
    }

    private static string ApplyReplace(string value, Dictionary<string, string>? parameters)
    {
        if (parameters is null
            || !parameters.TryGetValue("find", out var find)
            || !parameters.TryGetValue("replace", out var replace))
            return value;

        return value.Replace(find, replace, StringComparison.Ordinal);
    }

    private static string ApplyRemove(string value, Dictionary<string, string>? parameters)
    {
        if (parameters is null || !parameters.TryGetValue("chars", out var chars))
            return value;

        foreach (var c in chars)
        {
            value = value.Replace(c.ToString(), string.Empty, StringComparison.Ordinal);
        }

        return value;
    }

    private static string ApplyRegex(string value, Dictionary<string, string>? parameters)
    {
        if (parameters is null
            || !parameters.TryGetValue("pattern", out var pattern))
            return value;

        var replacement = parameters.GetValueOrDefault("replacement", string.Empty);
        return Regex.Replace(value, pattern, replacement, RegexOptions.None, TimeSpan.FromSeconds(2));
    }
}
