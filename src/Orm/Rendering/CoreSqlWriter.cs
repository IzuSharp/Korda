using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

// Independent emitter based on the visit and SELECT clause ordering of jOOQ 3.21.10
// AbstractContext, SelectQueryImpl and SortFieldImpl (3c58109e7ab69772de75e640852935ee7e284177).
internal static class CoreSqlWriter
{
    internal static void Write(SqlNode node, RenderContext w, DialectCapabilitySet capabilities, int parent)
    {
        // The ordinary comparison is deliberately unwrapped at the top level. The parent owns
        // precedence. Null-safe comparisons delegate their dialect-specific spelling.
        if (node is CompareNode { Comparison: not (ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom),
                Left: not (RowValueNode or PhysicalLocatorNode), Right: not (RowValueNode or PhysicalLocatorNode or QueryNode) } comparison)
        {
            if (parent >= 40) w.Write("(");
            w.Visit(comparison.Left, 40);
            w.Write(ScalarPredicateWriter.ComparisonToken(comparison.Comparison));
            w.Visit(comparison.Right, 40);
            if (parent >= 40) w.Write(")");
            return;
        }
        if (node is InNode list && w.RequireList(list.ListSlot, list.ElementType).Count == 0)
        {
            w.Write(list.Negated ? "TRUE" : "FALSE");
            return;
        }
        if (AdvancedSqlWriter.TryWrite(node, w) || ExpansionSqlWriter.TryWrite(node, w, parent, capabilities)) return;
        switch (node)
        {
            case ParameterNode slot:
                w.Write(w.NextParameter(slot.Slot, -1, slot.Type, slot.Constraint));
                break;
            case LiteralNode literal:
                WriteLiteral(literal, w);
                break;
            case ColumnNode column:
                string? ordinalType = (column.DocumentOrdinality, w.Profile.Family) switch
                {
                    (DocumentOrdinalitySource.XmlTable, DatabaseFamily.PostgreSql) => "bigint",
                    (DocumentOrdinalitySource.JsonTable, DatabaseFamily.MariaDb) => "SIGNED",
                    _ => null
                };
                if (ordinalType != null) w.Write("CAST(");
                if (w.Scope.UnqualifiedTarget != column.Relation)
                {
                    w.Write(w.Identifier(w.Scope.Relation(column.Relation)));
                    w.Write(".");
                }
                w.Write(w.Identifier(column.Name));
                if (ordinalType != null) w.Write(" AS " + ordinalType + ")");
                break;
            case TableNode table:
                w.Write(w.Identifier(table.Name));
                if (table.Alias is not null) As(table.Alias, w);
                break;
            case DerivedTableNode derived:
                w.Write("(");
                w.Visit(derived.Query, 0);
                w.Write(")");
                As(derived.Alias, w);
                break;
            case CteReferenceNode reference:
                var name = w.Scope.Cte(reference.Cte);
                w.Write(w.Quote(new([name])));
                if (name != reference.Alias) As(reference.Alias, w);
                break;
            case CteDefinitionNode cte:
                CteClauseWriter.Definitions([cte], w);
                break;
            case SelectNode select:
                WriteSelect(select, w);
                break;
            case AliasNode alias:
                w.Visit(alias.Expression, parent);
                break;
            case ReturningProjectionNode returning:
                WriteProjection(returning.Items, w);
                break;
            case OverNode window:
                w.Visit(window.Function, 100);
                w.Write(" OVER ");
                if (window.WindowName is not null) w.Write(w.Quote(new([window.WindowName])));
                else if (window.InlineWindow is { } inline)
                {
                    w.Write("(");
                    w.Visit(inline, 0);
                    w.Write(")");
                }
                else throw Unknown(node);
                break;
            case FunctionNode { Function: FunctionId.Count or FunctionId.Sum or FunctionId.Min or FunctionId.Max or
                    FunctionId.Avg or FunctionId.RowNumber or FunctionId.Rank or FunctionId.DenseRank } function:
                var functionName = function.Function switch
                {
                    FunctionId.Count => "COUNT", FunctionId.Sum => "SUM", FunctionId.Min => "MIN", FunctionId.Max => "MAX",
                    FunctionId.Avg => "AVG", FunctionId.RowNumber => "ROW_NUMBER", FunctionId.Rank => "RANK", _ => "DENSE_RANK"
                };
                w.Write(functionName + "(");
                if (function.Distinct) w.Write("DISTINCT ");
                if (function.Function == FunctionId.Count && function.Arguments.IsEmpty) w.Write("*");
                Sequence(function.Arguments, a => w.Visit(a, 0), w);
                w.Write(")");
                break;
            default:
                throw Unknown(node);
        }
    }

    private static void WriteSelect(SelectNode select, RenderContext w)
    {
        if (select.Qualify is not null || select.Seek is not null || select.LimitPercent)
            throw ExpansionSelect.Unsupported(w.Profile, "select.requires-lowering");
        w.Write("SELECT ");
        if (select.Distinct.Kind == SelectDistinctKind.On)
        {
            if (w.Profile.Family != DatabaseFamily.PostgreSql) throw ExpansionSelect.Unsupported(w.Profile, "distinct-on.needs-lowering");
            w.Write("DISTINCT ON (");
            Sequence(select.Distinct.Keys, item => w.Visit(item, 0), w);
            w.Write(") ");
        }
        else if (select.Distinct.Kind == SelectDistinctKind.Distinct) w.Write("DISTINCT ");
        WriteProjection(select.Projection, w);
        Clause(" FROM ", select.From);
        foreach (var join in select.Joins) w.Visit(join, 0);
        Clause(" WHERE ", select.Where);
        if (!select.GroupBy.IsEmpty)
        {
            w.Write(" ");
            GroupingRenderer.WriteClause(select.GroupBy, w, select.GroupByDistinct);
        }
        Clause(" HAVING ", select.Having);
        WindowSpecificationWriter.WriteDefinitions(select.Windows, w);
        if (!select.OrderBy.IsEmpty)
        {
            w.Write(" ORDER BY ");
            Sequence(select.OrderBy, sort => WindowSpecificationWriter.QuerySort(sort, select, w), w);
        }
        QueryTailWriter.Write(select.Limit, select.Offset, select.LimitWithTies, w);
        ExpansionSqlWriter.WriteLock(select, w);

        void Clause(string keyword, SqlNode? child)
        {
            if (child is null) return;
            w.Write(keyword);
            w.Visit(child, 0);
        }
    }

    private static void WriteProjection(ImmutableArray<ProjectionItem> projection, RenderContext w) =>
        Sequence(projection, item =>
        {
            var value = SqlSemanticBuilder.Unalias(item.Expression);
            if (value is ParameterNode parameter && w.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
                WriteMySqlProjectedParameter(parameter, w);
            else w.Visit(value, 0);
            As(item.Alias, w);
        }, w);

    private static void WriteMySqlProjectedParameter(ParameterNode input, RenderContext writer)
    {
        var type = input.Type;
        if (type == SqlTypes.Float32.Descriptor || type == SqlTypes.NullableFloat32.Descriptor)
        {
            ValuesSqlWriter.WriteSingle(input, writer);
            return;
        }
        // Without a SQL type context the connector can return DECIMAL for a Double or DATETIME for a DateOnly.
        var target = type == SqlTypes.Float64.Descriptor || type == SqlTypes.NullableFloat64.Descriptor ? "DOUBLE" :
            type == SqlTypes.Date.Descriptor || type == SqlTypes.NullableDate.Descriptor ? "DATE" : null;
        if (target is not null) writer.Write("CAST(");
        writer.Visit(input, 0);
        if (target is not null) writer.Write(" AS " + target + ")");
    }

    private static void Sequence<T>(ImmutableArray<T> items, Action<T> write, RenderContext w)
    {
        for (int i = 0; i < items.Length; i++)
        {
            if (i != 0) w.Write(", ");
            write(items[i]);
        }
    }

    private static void As(string alias, RenderContext w) => w.Write(" AS " + w.Quote(new([alias])));

    private static void WriteLiteral(LiteralNode node, RenderContext w)
    {
        if (node.Type.Id.Value == "postgresql.tid")
        {
            if (w.Profile.Family != DatabaseFamily.PostgreSql)
                throw ExpansionSelect.Unsupported(w.Profile, "postgresql.tid.literal-profile");
            w.Write(node.Value switch
            {
                TypedLiteral.NullValue => "CAST(NULL AS pg_catalog.tid)",
                TypedLiteral.TupleIdValue tuple => FormattableString.Invariant(
                    $"CAST('({tuple.Value.BlockNumber},{tuple.Value.OffsetNumber})' AS pg_catalog.tid)"),
                _ => throw new KordaOrmException("KORM-TYPE-005", "TupleId", "The literal does not have the declared tuple identifier carrier.")
            });
            return;
        }
        string token = node.Value switch
        {
            TypedLiteral.NullValue when node.Type.Id.Value == "float32" &&
                w.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb => "CAST(NULL AS DOUBLE)",
            TypedLiteral.NullValue => "NULL",
            TypedLiteral.BooleanValue value => value.Value ? "TRUE" : "FALSE",
            TypedLiteral.IntegerValue value => value.Value.ToString(CultureInfo.InvariantCulture),
            TypedLiteral.UnsignedValue value => value.Value.ToString(CultureInfo.InvariantCulture),
            TypedLiteral.DecimalValue value when w.Profile.Family != DatabaseFamily.Sqlite => value.Value.ToString(CultureInfo.InvariantCulture),
            // These providers carry the literal as binary64. Print the promoted value so an exact reader can narrow it again.
            TypedLiteral.FloatValue value when float.IsFinite(value.Value) => RealToken(w.Profile.Family is DatabaseFamily.Sqlite or DatabaseFamily.MySql or DatabaseFamily.MariaDb
                ? ((double)value.Value).ToString("R", CultureInfo.InvariantCulture)
                : value.Value.ToString("R", CultureInfo.InvariantCulture), w.Profile.Family),
            TypedLiteral.DoubleValue value when double.IsFinite(value.Value) => RealToken(value.Value.ToString("R", CultureInfo.InvariantCulture), w.Profile.Family),
            TypedLiteral.TextValue value when !value.Value.Contains('\0') =>
                "'" + value.Value.Replace("'", "''", StringComparison.Ordinal) + "'",
            _ => throw ExpansionSelect.Unsupported(w.Profile, "literal.requires-dialect-encoder")
        };
        w.Write(token);
    }

    private static string RealToken(string token, DatabaseFamily family)
    {
        // SQLite assigns INTEGER storage to an unadorned integral token. A real literal
        // must also stay REAL when nested in a function such as ABS.
        if (family == DatabaseFamily.Sqlite && !token.Contains('.') && !token.Contains('E')) return token + ".0";
        // MySQL and MariaDB return an integer or DECIMAL for an exact numeric token.
        if (family is (DatabaseFamily.MySql or DatabaseFamily.MariaDb) && !token.Contains('E')) return token + "E0";
        return token;
    }

    private static KordaOrmException Unknown(SqlNode node) =>
        new("KORM-MODEL-001", "Render", $"No common SQL writer accepts node {node.Kind}.");
}

// jOOQ 3.21.10, org.jooq.impl.{JSONValue,JSONExists,JSONArray}, Apache-2.0,
// 3c58109e7ab69772de75e640852935ee7e284177. These narrow path operations additionally
// distinguish a missing value from JSON null and restrict scalar text to primitive tokens.
internal static class AdvancedSqlWriter
{
    internal static bool TryWrite(SqlNode node, ISqlWriter writer)
    {
        switch (node)
        {
            case JsonValueNode value: Json(value.Document, value.Path, value.Kind, writer); return true;
            case JsonTextNode text: Json(text.Document, text.Path, text.Kind, writer); return true;
            case JsonExistsNode exists: Json(exists.Document, exists.Path, exists.Kind, writer); return true;
            case ArrayElementNode element:
                RequirePostgres(writer, "Arrays.Element");
                Duplicable(element.Array, "Arrays.Element", writer);
                Duplicable(element.Index, "Arrays.Element", writer);
                // Check cardinality first. Even a valid int32 position beyond the end must return NULL
                // when adding it to a positive database lower bound would overflow an int32 subscript.
                writer.Write("(CASE WHEN ");
                writer.Visit(element.Index, 0);
                writer.Write(" BETWEEN 1 AND cardinality(");
                writer.Visit(element.Array, 0);
                writer.Write(") THEN (");
                writer.Visit(element.Array, 0);
                writer.Write(")[array_lower(");
                writer.Visit(element.Array, 0);
                writer.Write(", 1) + (");
                writer.Visit(element.Index, 0);
                writer.Write(" - 1)] END)");
                return true;
            case ArrayContainsNode contains:
                RequirePostgres(writer, "Arrays.Contains");
                writer.Write("((");
                writer.Visit(contains.Value, 0);
                writer.Write(") = ANY(");
                writer.Visit(contains.Array, 0);
                writer.Write("))");
                return true;
            case RangeContainsNode range:
                PostgresTypeWriter.Write(range, writer);
                return true;
            default: return false;
        }
    }

    private static void Json(SqlNode document, JsonPathNode path, NodeKind operation, ISqlWriter w)
    {
        var family = w.Profile.Family;
        var id = SqlSemanticBuilder.RelationalFieldType(document)?.Id.Value;
        if (id is not ("json" or "pg.jsonb")) throw Subset("Json.Document", w);
        if (id == "pg.jsonb") RequirePostgres(w, "Json.Jsonb");
        // Validate structural segments before interpolating them into a dialect path literal.
        SqlSemanticBuilder.JsonPath(path.Segments);
        if (operation == NodeKind.JsonText || (operation == NodeKind.JsonValue && family == DatabaseFamily.Sqlite))
            Duplicable(document, operation.ToString(), w);
        string lookup = Path(path, family);
        if (family == DatabaseFamily.PostgreSql)
        {
            if (operation == NodeKind.JsonText)
            {
                w.Write(id == "pg.jsonb" ? "(CASE jsonb_typeof(" : "(CASE json_typeof(");
                PostgresLookup(" #> ");
                w.Write(") WHEN 'object' THEN NULL WHEN 'array' THEN NULL ELSE ");
                PostgresLookup(" #>> ");
                w.Write(" END)");
            }
            else
            {
                if (operation == NodeKind.JsonExists) w.Write("(");
                PostgresLookup(" #> ");
                if (operation == NodeKind.JsonExists) w.Write(" IS NOT NULL)");
            }
            return;
        }
        if (family == DatabaseFamily.Sqlite)
        {
            if (operation == NodeKind.JsonExists)
            {
                w.Write("("); Call("json_type"); w.Write(" IS NOT NULL)");
                return;
            }
            w.Write("(CASE "); Call("json_type");
            w.Write(" WHEN 'true' THEN 'true' WHEN 'false' THEN 'false'");
            if (operation == NodeKind.JsonText)
            {
                w.Write(" WHEN 'array' THEN NULL WHEN 'object' THEN NULL ELSE CAST(");
                Call("json_extract"); w.Write(" AS TEXT) END)");
            }
            else
            {
                // SQLite's -> yields JSON text directly. This also preserves a large JSON number
                // that json_extract followed by json_quote would round through binary floating point.
                w.Write(" ELSE (("); w.Visit(document, 0); w.Write(") -> " + lookup + ") END)");
            }
            return;
        }
        if (family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb)) throw Subset("Json.Profile", w);
        if (operation == NodeKind.JsonExists)
        {
            w.Write("(COALESCE(JSON_CONTAINS_PATH("); w.Visit(document, 0);
            w.Write(", 'one', " + lookup + "), 0) = 1)");
        }
        else if (operation == NodeKind.JsonText)
        {
            w.Write("(CASE JSON_TYPE("); Call("JSON_EXTRACT");
            w.Write(") WHEN 'NULL' THEN NULL WHEN 'OBJECT' THEN NULL WHEN 'ARRAY' THEN NULL ELSE JSON_UNQUOTE(");
            Call("JSON_EXTRACT"); w.Write(") END)");
        }
        else Call("JSON_EXTRACT");

        void PostgresLookup(string op)
        {
            w.Write("(("); w.Visit(document, 0); w.Write(")" + op + lookup + ")");
        }

        void Call(string fn)
        {
            w.Write(fn + "("); w.Visit(document, 0); w.Write(", " + lookup + ")");
        }
    }

    private static string Path(JsonPathNode path, DatabaseFamily family)
    {
        if (family == DatabaseFamily.PostgreSql)
            return "ARRAY[" + string.Join(", ", path.Segments.Select(s => "'" + Segment(s) + "'")) + "]::text[]";
        return "'$" + string.Concat(path.Segments.Select(s => s is JsonPathSegment.Property ?
            "." + Segment(s) : "[" + Segment(s) + "]")) + "'";

        static string Segment(JsonPathSegment s) => s switch
        {
            JsonPathSegment.Property p => p.Name,
            JsonPathSegment.Index i => i.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => throw new InvalidOperationException("Unexpected JSON path segment.")
        };
    }

    private static void RequirePostgres(ISqlWriter writer, string operation)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", operation, $"'{operation}' requires PostgreSQL.")
                { Profile = writer.Profile };
    }

    private static void Duplicable(SqlNode value, string operation, ISqlWriter writer)
    {
        if (!SqlSemanticBuilder.Effects(value).CanDuplicate) throw Subset(operation, writer);
    }

    private static KordaOrmException Subset(string operation, ISqlWriter writer) =>
        new("KORM-TYPE-006", operation, $"Advanced operation '{operation}' is outside the declared type/path/rank subset.")
            { Profile = writer.Profile };
}
