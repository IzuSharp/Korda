namespace Korda.Orm;

internal static partial class AtomSqlWriter
{
    private static bool WriteConditional(SqlNode node, ISqlWriter writer)
    {
        switch (node)
        {
            case TruthNode truth:
                writer.Write(truth.Value switch { true => "TRUE", false => "FALSE", _ => "NULL" });
                return true;
            case NotNode negated:
                writer.Write("(NOT ("); writer.Visit(negated.Expression, 0); writer.Write("))");
                return true;
            case JunctionNode junction:
                writer.Write("("); writer.Visit(junction.Left, 0);
                writer.Write(junction.Operation == BooleanKind.And ? " AND " : " OR ");
                writer.Visit(junction.Right, 0); writer.Write(")");
                return true;
            case CaseNode choice:
                writer.Write("(CASE");
                if (choice.Operand is { } input) { writer.Write(" "); writer.Visit(input, 0); }
                foreach (var branch in choice.Branches)
                {
                    writer.Write(" WHEN "); writer.Visit(branch.Test, 0);
                    writer.Write(" THEN "); writer.Visit(branch.Result, 0);
                }
                if (choice.Else is { } fallback) { writer.Write(" ELSE "); writer.Visit(fallback, 0); }
                writer.Write(" END)");
                return true;
            case FunctionNode { Function: FunctionId.Coalesce or FunctionId.NullIf } fn:
                writer.Write(fn.Function == FunctionId.Coalesce ? "COALESCE(" : "NULLIF(");
                for (int i = 0; i < fn.Arguments.Length; i++)
                {
                    if (i > 0) writer.Write(", ");
                    writer.Visit(fn.Arguments[i], 0);
                }
                writer.Write(")");
                return true;
            case NullabilityNode coercion:
                writer.Write("("); writer.Visit(coercion.Value, 0); writer.Write(")");
                return true;
            case CastNode cast:
                return WriteCast(cast, writer);
            default:
                return false;
        }
    }

    private static bool WriteCast(CastNode cast, ISqlWriter writer)
    {
        var type = cast.ResultType;
        // Registered domains and provider extension types use their own type renderer.
        if (type.Facets.Domain is not null || type.Facets.ElementType is not null) return false;
        bool pg = writer.Profile.Family == DatabaseFamily.PostgreSql, sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        string? sql = type.Id.Value switch
        {
            "int16" or "int32" or "int64" or "uint64" or "float32" or "float64" or "decimal" =>
                NumericCastType.Name(type, writer.Profile.Family) ?? throw Unsupported(writer, "cast.numeric-target"),
            "text" when type.Facets.Length is null => mysql ? "CHAR" : "TEXT",
            "binary" when type.Facets.Length is null => pg ? "BYTEA" : sqlite ? "BLOB" : "BINARY",
            "boolean" when pg => "BOOLEAN",
            "boolean" when sqlite => "INTEGER",
            _ => null
        };
        if (sql is null) return false;
        writer.Write("CAST("); writer.Visit(cast.Value, 0); writer.Write(" AS " + sql + ")");
        return true;
    }
}
