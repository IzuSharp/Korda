using Microsoft.CodeAnalysis;

namespace Korda.Orm.Generation;

public sealed partial class RowGenerator
{
    static partial void InitializeRaw(IncrementalGeneratorInitializationContext context)
        => Raw.RawBindingPipeline.Initialize(context);
}
