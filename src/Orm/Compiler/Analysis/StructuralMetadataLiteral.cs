using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record StructuralMetadataLiteral(object Value, ImmutableArray<MethodBinding> Bindings)
{
    internal static StructuralMetadataLiteral? Read(IOperation operand, KnownMethodMatcher matcher, out string? diagnostic)
    {
        if (ConnectiveText.Read(operand, matcher, out diagnostic) is { } spelling)
            return new(spelling.Text, spelling.Bindings);
        if (diagnostic is not null) return null;
        if (DocumentDataLiteral.Read(operand, matcher, out diagnostic) is { } document) return document;
        if (diagnostic is not null) return null;
        if (TypeInspectionLiteral.Read(operand, matcher, out diagnostic) is { } inspection)
            return new(inspection.Value, inspection.Bindings);
        return diagnostic is null ? NameInspectionLiteral.Read(operand, matcher, out diagnostic) : null;
    }
}
