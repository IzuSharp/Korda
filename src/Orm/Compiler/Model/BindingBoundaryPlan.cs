using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal enum ExplicitInputKind { Scalar, ListShape, ListElement }
internal enum BindingBoundaryKind { ExplicitBind, ExplicitRenderAndBind, TerminalInternalBind }
internal enum TokenSourceKind { CaptureSlot, ExplicitParameterInput }
internal enum OwnershipProof { SingleUseRegion }

internal sealed record ExplicitParameterInput(int InputId, int BindingBoundaryId, ExplicitInputKind SourceKind,
    int LogicalSlot, ITypeSymbol ValueType, SqlTypeDescriptor Descriptor, IOperation HandleOperation,
    TextSpan HandleSourceSpan, int HandleStepOrdinal, IOperation ValuesOperation, TextSpan ValuesSourceSpan,
    int ValuesStepOrdinal, int ElementIndex, int? ExpectedCount, int? ResultTokenOrdinal)
{
    public ExplicitInputKind SourceKind { get; } = ValidateShape(SourceKind, ElementIndex, ExpectedCount, ResultTokenOrdinal);

    private static ExplicitInputKind ValidateShape(ExplicitInputKind kind, int index, int? count, int? token)
    {
        bool valid = kind switch
        {
            ExplicitInputKind.Scalar => index == -1 && count is null && token >= 0,
            ExplicitInputKind.ListShape => index == -1 && count >= 0 && token is null,
            ExplicitInputKind.ListElement => index >= 0 && index < count && token >= 0,
            _ => false
        };
        return valid ? kind : throw new ArgumentException("Explicit input has an inconsistent element, count or result token.");
    }
}

internal sealed record OccurrenceTokenBinding(int OccurrenceOrdinal, int LogicalSlot, int ElementIndex,
    TokenSourceKind SourceKind, int SourceId, int ResultTokenOrdinal);

internal readonly record struct VariantProfile(int VariantIndex, string ProfileName);

internal sealed record BoundaryLayout(TemplateId TemplateId, ImmutableArray<int> ListShapeInputIds,
    ImmutableArray<OccurrenceTokenBinding> OccurrenceTokenMap)
{
    public ImmutableArray<int> ListShapeInputIds { get; } = [.. ListShapeInputIds];
    public ImmutableArray<OccurrenceTokenBinding> OccurrenceTokenMap { get; } = Freeze(OccurrenceTokenMap);

    private static ImmutableArray<OccurrenceTokenBinding> Freeze(ImmutableArray<OccurrenceTokenBinding> occurrences)
    {
        for (int i = 0; i < occurrences.Length; i++)
            if (occurrences[i].OccurrenceOrdinal != i)
                throw new ArgumentException("Token bindings must be in physical occurrence order.", nameof(occurrences));
        return [.. occurrences];
    }
}

internal sealed record BindingBoundaryPlan(int BoundaryId, BindingBoundaryKind Kind, BoundOperation Operation,
    TextSpan SourceSpan, ImmutableArray<int> InputStepOrdinals, int BindingStartStepOrdinal,
    int? ProfileInputStepOrdinal, int ValuesInputStepOrdinal, ImmutableArray<int> ExplicitInputIds,
    ImmutableDictionary<VariantProfile, BoundaryLayout> Layouts, int InvocationOriginId, TextSpan RegionSpan,
    string TerminalSiteId, OwnershipProof OwnershipProof, bool RequiresValidationMarker)
{
    public ImmutableArray<int> InputStepOrdinals { get; } = [.. InputStepOrdinals];
    public ImmutableArray<int> ExplicitInputIds { get; } = [.. ExplicitInputIds];
}
