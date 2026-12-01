namespace Korda.Orm;

internal static partial class AtomSqlWriter
{
    private static bool WriteFunction(SqlNode node, ISqlWriter w)
    {
        if (node is not FunctionNode fn ||
            fn.Function is not (FunctionId.Decode or FunctionId.FieldPosition or FunctionId.Greatest or FunctionId.Least))
            return false;
        bool mysql = w.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (fn.Function == FunctionId.Decode)
        {
            if (fn.Arguments.Length > 4)
                SqlSemanticBuilder.RequireDuplicable(fn.Arguments[0], "decode.input.repeat", w.Profile);
            w.Write("CASE");
            for (int i = 1; i < fn.Arguments.Length - 1; i += 2)
            {
                w.Write(" WHEN ("); w.Visit(fn.Arguments[0], 0);
                w.Write(mysql ? " <=> " : " IS NOT DISTINCT FROM "); w.Visit(fn.Arguments[i], 0);
                w.Write(") THEN "); w.Visit(fn.Arguments[i + 1], 0);
            }
            w.Write(" ELSE "); w.Visit(fn.Arguments[^1], 0); w.Write(" END");
            return true;
        }
        if (fn.Function == FunctionId.FieldPosition && (!mysql || fn.Arguments.Length <= 2))
        {
            if (fn.Arguments.Length > 2)
                SqlSemanticBuilder.RequireDuplicable(fn.Arguments[0], "field.position.repeat", w.Profile);
            w.Write("CASE");
            for (int i = 1; i < fn.Arguments.Length; i++)
            {
                w.Write(" WHEN ("); w.Visit(fn.Arguments[0], 0);
                w.Write(mysql ? " <=> " : " IS NOT DISTINCT FROM "); w.Visit(fn.Arguments[i], 0);
                w.Write(") THEN " + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            w.Write(" ELSE 0 END");
            return true;
        }

        string name = fn.Function switch
        {
            FunctionId.FieldPosition => "FIELD",
            FunctionId.Greatest => w.Profile.Family == DatabaseFamily.Sqlite ? "MAX" : "GREATEST",
            _ => w.Profile.Family == DatabaseFamily.Sqlite ? "MIN" : "LEAST"
        };
        w.Write(name + "(");
        for (int i = 0; i < fn.Arguments.Length; i++)
        {
            if (i > 0) w.Write(", ");
            var argument = fn.Arguments[i];
            // MariaDB otherwise promotes a NULL parameter in an integer extremum to DOUBLE.
            bool signed = w.Profile.Family == DatabaseFamily.MariaDb && fn.Function is FunctionId.Greatest or FunctionId.Least &&
                argument is ParameterNode { Type.Id.Value: "int16" or "int32" or "int64" } or
                    LiteralNode { Value: TypedLiteral.NullValue, Type.Id.Value: "int16" or "int32" or "int64" };
            if (signed) w.Write("CAST(");
            w.Visit(argument, 0);
            if (signed) w.Write(" AS SIGNED)");
        }
        w.Write(")");
        return true;
    }
}
