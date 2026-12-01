using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal enum EvaluationStepKind { SchemaBarrier, Value, Capture, Binding, Guard, Selector, TerminalArgument }
internal enum EvaluationInputKind { RawValue, NestedResult, ExistingCapture, Barrier }

internal sealed record CaptureSlot(int Ordinal, ITypeSymbol ValueType, SqlTypeDescriptor Descriptor,
    IOperation Expression, BoundOperation Operation, int ParameterOrdinal, ISymbol SnapshotSymbol,
    string? CaptureGuard, int EvaluationStepOrdinal, int ResultOrdinal = 0);

internal sealed record EvaluationStep(int Ordinal, EvaluationStepKind Kind, TextSpan SourceSpan,
    ImmutableArray<int> Dependencies, ITypeSymbol? ResultType)
{
    public ImmutableArray<int> Dependencies { get; } = FreezeDependencies(Ordinal, Dependencies);

    private static ImmutableArray<int> FreezeDependencies(int ordinal, ImmutableArray<int> dependencies)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        foreach (var dependency in dependencies)
            if (dependency < 0 || dependency >= ordinal)
                throw new ArgumentException("A step may depend only on preceding evaluations.", nameof(dependencies));
        return [.. dependencies];
    }
}

internal sealed record EvaluationGroupInput(int InputIndex, int EvaluationStepOrdinal, EvaluationInputKind Kind,
    ITypeSymbol ParameterType, IOperation Expression, TextSpan SourceSpan, Conversion Conversion,
    int ParameterOrdinal, int? ExpandedElementIndex, int? NestedGroupId, int? CaptureOrdinal);

internal sealed record GroupResultSlot(int ResultOrdinal, int CaptureOrdinal,
    ITypeSymbol ValueType, SqlTypeDescriptor Descriptor);

internal sealed record GroupResult(int GroupId, string GeneratedTypeName, ImmutableArray<GroupResultSlot> Slots)
{
    public ImmutableArray<GroupResultSlot> Slots { get; } = FreezeSlots(Slots);

    private static ImmutableArray<GroupResultSlot> FreezeSlots(ImmutableArray<GroupResultSlot> slots)
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i].ResultOrdinal != i || slots[i].CaptureOrdinal < 0)
                throw new ArgumentException("Group results require dense result ordinals and existing capture slots.", nameof(slots));
        return [.. slots];
    }
}

internal sealed record EvaluationGroup(int GroupId, BoundOperation Operation, TextSpan SourceSpan,
    int? ParentGroupId, ImmutableArray<EvaluationGroupInput> Inputs, string EvaluationRecipeId,
    ImmutableArray<int> PostInputStepOrdinals, GroupResult Result)
{
    public ImmutableArray<EvaluationGroupInput> Inputs { get; } = [.. Inputs];
    public ImmutableArray<int> PostInputStepOrdinals { get; } = [.. PostInputStepOrdinals];
}
