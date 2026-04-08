using Conciliator.Domain.Entities;

namespace Conciliator.Domain.Engine;

public interface ITransformationEngine
{
    object? Transform(object? value, List<TransformationConfig> transformations);
}
