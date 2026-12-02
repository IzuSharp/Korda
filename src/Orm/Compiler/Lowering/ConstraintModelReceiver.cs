namespace Korda.Orm.Compiler.Lowering;

internal static class ConstraintModelReceiver
{
    internal static string Kind(SqlConstraint value) => value.Node.Kind switch
    {
        DdlConstraintKind.Check => "check",
        DdlConstraintKind.ForeignKey => "foreignkey",
        DdlConstraintKind.PrimaryKey => "primarykey",
        DdlConstraintKind.Unique => "uniquekey",
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
}
