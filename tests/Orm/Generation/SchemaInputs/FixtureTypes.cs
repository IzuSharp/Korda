using Korda.Orm;

namespace SchemaFixture;

internal static class FixtureTypes
{
    internal static SqlType<long> Required => SqlTypes.Int64;
    private static SqlType<long> Inaccessible => SqlTypes.Int64;
}

public readonly record struct MutableCell(int[] Codes);

internal static class SnapshotTypes
{
    internal static int Copies { get; private set; }
    internal static readonly InvalidOperationException Failure = new("fixture snapshot");
    private static readonly SqlTypeDescriptor Cell = new(new("fixture.mutable-cell"), typeof(MutableCell), SqlNullability.NonNull, new());
    public static SqlType<MutableCell> Copied { get; } = SqlTypes.Define<MutableCell>(Cell, source =>
    {
        Copies++;
        return new((int[])source.Codes.Clone());
    });
    public static SqlType<MutableCell?> Optional { get; } = SqlTypes.Nullable(Copied);
    public static SqlType<MutableCell> NoSnapshot { get; } = SqlTypes.Define<MutableCell>(Cell);
    public static SqlType<MutableCell> Failing { get; } = SqlTypes.Define<MutableCell>(Cell, static _ => throw Failure);
}
