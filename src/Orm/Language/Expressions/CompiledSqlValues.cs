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
        var slot = new Param<T>("value", value.Type) { IsNamed = false };
        return new(value.Type, SqlSemanticBuilder.Parameter(slot),
            ParameterValues.FromCaptured(slot, value));
    }

    /// <summary>Replays a frozen PostgreSQL value with its declared binding and result codec.</summary>
    internal static Field<T> FromCaptured<T>(PostgresTypeDeclaration<T> declaration, in CapturedParameter<T> value)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        if (!value.IsInitialized) throw Diagnostics.Missing();
        SqlSemanticBuilder.RequireMatch(declaration.Type.Descriptor, value.Type.Descriptor, "PostgresType.Parameter");
        return declaration.WithCodec(FromCaptured(in value));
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
