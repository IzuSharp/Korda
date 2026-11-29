using System.Collections.Immutable;

namespace Korda.Orm.Compilation;

public static class CompiledSqlValues
{
    public static Field<T> FromCaptured<T>(in CapturedParameter<T> value) => throw null!;
    public static Condition In<T>(Field<T> value,
        ImmutableArray<CapturedParameter<T>> elements) => throw null!;
    public static Condition NotIn<T>(Field<T> value,
        ImmutableArray<CapturedParameter<T>> elements) => throw null!;
}
public static class CompiledSqlReplay
{
    public static Query<TRow> Limit<TRow>(Query<TRow> query,
        in CapturedParameter<int> count) => throw null!;
    public static Query<TRow> Offset<TRow>(Query<TRow> query,
        in CapturedParameter<int> count) => throw null!;
}
