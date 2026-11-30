using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Korda.Orm;

// Independent adaptation of JSONTable.acceptPostgres/acceptDefault and XMLTable.accept,
// jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177).
internal static class DocumentTableWriter
{
    internal static void Write(JsonTableNode table, ISqlWriter writer)
    {
        var family = writer.Profile.Family;
        if (family == DatabaseFamily.Sqlite)
            throw Unsupported(writer, "json-table.sqlite", "This profile lacks the required typed path-coercion semantics.");
        bool pg = family == DatabaseFamily.PostgreSql;
        if (!pg && SqlSemanticBuilder.RelationalFieldType(table.Input)?.Id.Value == "pg.jsonb")
            throw Unsupported(writer, "json-table.jsonb", "JSONB requires its PostgreSQL identity.");
        if (pg)
        {
            var fresh = new ExpansionNames(table);
            var source = fresh.Take("json_table_rows"); var item = fresh.Take("json_table_item"); var ord = fresh.Take("json_table_ordinal");
            writer.Write("LATERAL (SELECT ");
            for (int i = 0; i < table.Columns.Length; i++)
            {
                if (i != 0) writer.Write(", ");
                var column = table.Columns[i];
                if (column.Ordinality) writer.Write(writer.Quote(new([source, ord])));
                else
                {
                    writer.Write("JSON_VALUE("); writer.Write(writer.Quote(new([source, item]))); writer.Write(", ");
                    Literal(writer, ColumnPath(column)); writer.Write(" RETURNING " + TypeName(column.Type, writer));
                    JsonOutcome(column.OnEmpty, " ON EMPTY", writer); JsonOutcome(column.OnError, " ON ERROR", writer);
                    writer.Write(")");
                }
                writer.Write(" AS " + writer.Quote(new([column.Name])));
            }
            writer.Write(" FROM jsonb_path_query(CAST("); writer.Visit(table.Input, 0); writer.Write(" AS jsonb), CAST(");
            Literal(writer, table.Path); writer.Write(" AS jsonpath)) WITH ORDINALITY AS " + writer.Quote(new([source])) + "(" +
                writer.Quote(new([item])) + ", " + writer.Quote(new([ord])) + "))");
        }
        else
        {
            writer.Write("JSON_TABLE("); writer.Visit(table.Input, 0); writer.Write(", "); Literal(writer, table.Path); writer.Write(" COLUMNS (");
            Columns(table.Columns, writer, column =>
            {
                writer.Write(TypeName(column.Type, writer) + " PATH "); Literal(writer, ColumnPath(column));
                JsonOutcome(column.OnEmpty, " ON EMPTY", writer); JsonOutcome(column.OnError, " ON ERROR", writer);
            });
            writer.Write("))");
        }
        writer.Write(" AS " + writer.Quote(new([table.Alias])));
    }

    internal static void Write(XmlTableNode table, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw Unsupported(writer, "xml-table.profile", "This profile has no declared typed XMLTABLE operation.");
        writer.Write("XMLTABLE("); Literal(writer, table.Path);
        writer.Write(table.Passing switch { XmlPassing.Default => " PASSING ", XmlPassing.ByValue => " PASSING BY VALUE ",
            XmlPassing.ByReference => " PASSING BY REF ", _ => throw Unsupported(writer, "xml-table.passing", "Unknown passing mode.") });
        writer.Visit(table.Input, 0); writer.Write(" COLUMNS ");
        Columns(table.Columns, writer, column =>
        {
            if (column.OnError.Policy is not (DocumentOnOutcome.Default or DocumentOnOutcome.Error) ||
                column.OnEmpty.Policy == DocumentOnOutcome.Error && column.Type.Nullability != SqlNullability.NonNull ||
                column.OnEmpty.Policy == DocumentOnOutcome.Null && column.Type.Nullability == SqlNullability.NonNull)
                throw Unsupported(writer, "xml-table.outcome", "The XMLTABLE column cannot preserve that outcome policy.");
            writer.Write(TypeName(column.Type, writer));
            if (column.Path is not null) { writer.Write(" PATH "); Literal(writer, column.Path); }
            if (column.OnEmpty.Policy == DocumentOnOutcome.Value) { writer.Write(" DEFAULT "); writer.Visit(column.OnEmpty.DefaultValue!, 0); }
            if (column.Type.Nullability == SqlNullability.NonNull) writer.Write(" NOT NULL");
        });
        writer.Write(") AS " + writer.Quote(new([table.Alias])));
    }

    private static void Columns(ImmutableArray<DocumentTableColumn> columns, ISqlWriter writer, Action<DocumentTableColumn> data)
    {
        for (int i = 0; i < columns.Length; i++)
        {
            if (i != 0) writer.Write(", ");
            var column = columns[i];
            writer.Write(writer.Quote(new([column.Name])) + " ");
            if (column.Ordinality) writer.Write("FOR ORDINALITY"); else data(column);
        }
    }

    private static string ColumnPath(DocumentTableColumn column) => column.Path ?? "$.\"" + JsonEncodedText.Encode(column.Name) + "\"";

    private static void JsonOutcome(DocumentOutcome outcome, string role, ISqlWriter writer)
    {
        if (outcome.Policy == DocumentOnOutcome.Default) return;
        switch (outcome.Policy)
        {
            case DocumentOnOutcome.Error: writer.Write(" ERROR"); break;
            case DocumentOnOutcome.Null: writer.Write(" NULL"); break;
            case DocumentOnOutcome.Value:
                writer.Write(" DEFAULT ");
                if (writer.Profile.Family == DatabaseFamily.PostgreSql) writer.Visit(outcome.DefaultValue!, 0);
                else if (outcome.DefaultValue is LiteralNode literal) Literal(writer, DefaultText(literal, writer));
                else throw Unsupported(writer, "json-table.default-literal", "This profile requires a structural literal for a column default.");
                break;
            default: throw Unsupported(writer, "json-table.outcome", "This column outcome is unavailable.");
        }
        writer.Write(role);
    }

    private static string DefaultText(LiteralNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family == DatabaseFamily.MariaDb && node.Value is TypedLiteral.TextValue mariaText) return mariaText.Value;
        return node.Value switch
        {
            TypedLiteral.NullValue => "null", TypedLiteral.BooleanValue b => b.Value ? "true" : "false",
            TypedLiteral.IntegerValue n => n.Value.ToString(CultureInfo.InvariantCulture),
            TypedLiteral.DecimalValue n => n.Value.ToString(CultureInfo.InvariantCulture),
            TypedLiteral.TextValue text => "\"" + JsonEncodedText.Encode(text.Value) + "\"",
            _ => throw Unsupported(writer, "json-table.default-type", "This default has no lossless literal encoding for the selected profile.")
        };
    }

    private static string TypeName(SqlTypeDescriptor type, ISqlWriter writer)
    {
        bool pg = writer.Profile.Family == DatabaseFamily.PostgreSql;
        if (type.Facets.Domain is not null || type.Facets.ElementType is not null)
            throw Unsupported(writer, "document-table.column-type", "Domain and array document columns require a reviewed conversion.");
        return type.Id.Value switch
        {
            "int16" => "smallint", "int32" => "integer", "int64" => "bigint", "boolean" => "boolean",
            "text" when type.Facets.Length is int length => "varchar(" + length.ToString(CultureInfo.InvariantCulture) + ")",
            "text" => "text", "float64" => pg ? "double precision" : "double",
            "decimal" when type.Facets.Precision is int precision =>
                "decimal(" + precision.ToString(CultureInfo.InvariantCulture) + "," + (type.Facets.Scale ?? 0).ToString(CultureInfo.InvariantCulture) + ")",
            "date" => "date", "xml" when pg => "xml",
            _ => throw Unsupported(writer, "document-table.column-type", "No verified document-column conversion exists for this SQL type.")
        };
    }

    private static void Literal(ISqlWriter writer, string text) => writer.Visit(SqlSemanticBuilder.Literal(new TypedLiteral.TextValue(text), SqlTypes.Text.Descriptor), 0);
    private static KordaOrmException Unsupported(ISqlWriter writer, string role, string detail) => new("KORM-DIALECT-001", role, detail) { Profile = writer.Profile };
}
