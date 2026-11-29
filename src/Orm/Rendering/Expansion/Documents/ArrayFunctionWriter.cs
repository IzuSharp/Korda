namespace Korda.Orm;

// This writer is driven by closed SQL operation IDs. The normal SQL visitor emits
// every child so capture occurrence order, query grouping and quoting stay shared.
internal static class ArrayFunctionWriter
{
    internal static void Write(FunctionNode call, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", call.Function.ToString(), "A native SQL array is required.") { Profile = writer.Profile };
        switch (call.Function)
        {
            case FunctionId.Array when call.Arguments is [QueryNode query]:
                writer.Write("ARRAY(");
                writer.Visit(query, 0);
                writer.Write(")");
                return;
            case FunctionId.Array:
                writer.Write("ARRAY[");
                Arguments();
                writer.Write("]");
                if (call.Arguments.IsEmpty)
                {
                    var element = call.ResultType.Facets.ElementType?.Value;
                    var typeName = element switch
                    {
                        "int16" => "smallint", "int32" => "integer", "int64" => "bigint", "boolean" => "boolean",
                        "text" => "text", "binary" => "bytea", "date" => "date", "time" => "time",
                        "timestamp" => "timestamp", "timestamptz" => "timestamptz", "uuid" => "uuid",
                        "float32" => "real", "float64" => "double precision", "decimal" => "numeric",
                        "json" => "json", "pg.jsonb" => "jsonb", _ => null
                    };
                    if (typeName is null)
                        throw new KordaOrmException("KORM-DIALECT-001", "Array", "No profile cast exists for this empty array element type.");
                    writer.Write("::" + typeName + "[]");
                }
                return;
            case FunctionId.ArrayLength:
                writer.Write("array_length("); writer.Visit(call.Arguments[0], 0); writer.Write(", 1)");
                return;
            case FunctionId.ArrayGet:
                writer.Write("(");
                writer.Visit(call.Arguments[0], 0);
                writer.Write(")[");
                writer.Visit(call.Arguments[1], 0);
                writer.Write("]");
                return;
            case FunctionId.ArrayContains:
            case FunctionId.ArrayOverlap:
            case FunctionId.ArrayConcat:
                writer.Write("(");
                writer.Visit(call.Arguments[0], 0);
                writer.Write(call.Function switch { FunctionId.ArrayContains => " @> ARRAY[", FunctionId.ArrayOverlap => " && ", _ => " || " });
                writer.Visit(call.Arguments[1], 0);
                writer.Write(call.Function == FunctionId.ArrayContains ? "])" : ")");
                return;
        }
        writer.Write(call.Function switch
        {
            FunctionId.ArrayAppend => "array_append(", FunctionId.ArrayPrepend => "array_prepend(",
            FunctionId.ArrayRemove => "array_remove(", FunctionId.ArrayReplace => "array_replace(",
            FunctionId.ArrayReverse => "array_reverse(", FunctionId.ArrayToString => "array_to_string(",
            FunctionId.ArrayFill => "array_fill(", FunctionId.Cardinality => "cardinality(", FunctionId.StringToArray => "string_to_array(",
            _ => throw new KordaOrmException("KORM-MODEL-001", "Array", "The operation has no native array writer.")
        });
        Arguments();
        writer.Write(")");

        void Arguments()
        {
            for (int i = 0; i < call.Arguments.Length; ++i)
            {
                if (i != 0) writer.Write(", ");
                writer.Visit(call.Arguments[i], 0);
            }
        }
    }
}
