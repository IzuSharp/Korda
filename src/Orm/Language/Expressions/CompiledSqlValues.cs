using System.Collections.Immutable;
using System.ComponentModel;

namespace Korda.Orm.Compilation;

/// <summary>Replays frozen operands produced by generated SQL callers.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class CompiledSqlValues
{
    /// <summary>Builds a parameter expression over the captured snapshot with a fresh slot.</summary>
    public static Field<T> FromCaptured<T>(in CapturedParameter<T> value)
    {
        if (!value.IsInitialized)
            throw Diagnostics.Missing();
        var slot = new Param<T>("value", value.Type);
        return new(value.Type, SqlSemanticBuilder.Parameter(slot.Id, value.Type.Descriptor),
            ParameterValues.FromCaptured(slot, value));
    }

    /// <summary>Tests membership against an ordered collection of frozen elements.</summary>
    public static Condition In<T>(Field<T> value, ImmutableArray<CapturedParameter<T>> elements) =>
        ReplayList(value, elements, false);

    /// <summary>Tests nonmembership against an ordered collection of frozen elements.</summary>
    public static Condition NotIn<T>(Field<T> value, ImmutableArray<CapturedParameter<T>> elements) =>
        ReplayList(value, elements, true);

    private static Condition ReplayList<T>(Field<T> value, ImmutableArray<CapturedParameter<T>> elements, bool negated)
    {
        var slot = new ListParam<T>("list", value.Type);
        return FieldOperations.List(value, slot, ParameterValues.FromCaptured(slot, elements), negated);
    }
}
