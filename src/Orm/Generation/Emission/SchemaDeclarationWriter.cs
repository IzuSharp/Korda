using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Korda.Orm.Schema;

namespace Korda.Orm.Generation.Emission;

// Generate immutable constructor data once, including filtered foreign-key targets and hidden columns.
internal static class SchemaDeclarationWriter
{
    internal static string Relation(SchemaRelation relation) =>
        $"new({Id(relation.Id)}, global::Korda.Orm.Schema.SchemaRelationKind.{relation.Kind}, {Name(relation.Name)}, " +
        $"{List(relation.Columns.OrderBy(c => c.Ordinal), Column)}, {List(relation.Keys.OrderBy(k => k.Id.Value, StringComparer.Ordinal), Key)}, " +
        $"{List(relation.ForeignKeys.OrderBy(f => f.Id.Value, StringComparer.Ordinal), Foreign)}, " +
        $"new({Bool(relation.Options.WithoutRowId)}, {Bool(relation.Options.Strict)}))";

    private static string Column(SchemaColumn c) =>
        $"new({Id(c.Id)}, {Number(c.Ordinal)}, {Literal(c.Name)}, {Id(c.TypeId)}, {Bool(c.Nullable)}, {Facets(c.Facets)}, " +
        $"{List(c.Dimensions, Number)}, new(global::Korda.Orm.Schema.SchemaColumnGenerationKind.{c.Generation.Kind}, " +
        $"{Literal(c.Generation.Expression)}, {Identity(c.Generation.Identity)}), {Bool(c.Hidden)}, " +
        $"new({Bool(c.Options.SqliteRowIdAlias)}, {Bool(c.Options.SqliteAutoIncrement)}), {Literal(c.ClrName)})";

    private static string Identity(SchemaIdentityOptions? i) => i == null ? "null" :
        $"new({Literal(i.Start)}, {Literal(i.Increment)}, {Literal(i.Minimum)}, {Literal(i.Maximum)}, {Literal(i.Cache)}, {Bool(i.Cycle)})";

    private static string Key(SchemaKey key) =>
        $"new({Id(key.Id)}, {Literal(key.Name)}, global::Korda.Orm.Schema.SchemaKeyKind.{key.Kind}, {List(key.Columns, Id)})";

    private static string Foreign(SchemaForeignKey fk) =>
        $"new({Id(fk.Id)}, {Literal(fk.Name)}, {List(fk.SourceColumns, Id)}, {Id(fk.TargetRelationId)}, {Name(fk.TargetRelationName)}, " +
        $"{List(fk.TargetColumns, TargetColumn)}, {(fk.TargetKeyId is {} key ? Id(key) : "null")}, {Bool(fk.ExternalTarget)}, " +
        $"global::Korda.Orm.Schema.SchemaReferentialAction.{fk.OnUpdate}, global::Korda.Orm.Schema.SchemaReferentialAction.{fk.OnDelete}, " +
        $"global::Korda.Orm.Schema.SchemaForeignKeyMatch.{fk.Match}, {Bool(fk.Deferrable)}, {Bool(fk.InitiallyDeferred)})";

    private static string TargetColumn(SchemaForeignKeyTargetColumn c) =>
        $"new({Id(c.Id)}, {Literal(c.Name)}, {Id(c.TypeId)}, {Facets(c.Facets)}, {List(c.Dimensions, Number)})";

    private static string Facets(SchemaTypeFacets f) =>
        $"new({Number(f.Length)}, {Number(f.Precision)}, {Number(f.Scale)}, {Bool(f.Unsigned)}, " +
        $"{Number(f.FractionalSeconds)}, {Literal(f.CharacterSet)}, {(f.Collation == null ? "null" : Name(f.Collation))})";

    private static string Name(SchemaQualifiedName n) => $"new({Literal(n.Catalog)}, {Literal(n.Schema)}, {Literal(n.Name)})";
    private static string Id(SchemaId id) => "new global::Korda.Orm.Schema.SchemaId(" + Literal(id.Value) + ")";
    internal static string Number(int? number) => number?.ToString(CultureInfo.InvariantCulture) ?? "null";
    internal static string Bool(bool? value) => value switch { true => "true", false => "false", _ => "null" };
    internal static string List<T>(IEnumerable<T> items, Func<T,string> format) => "[" + string.Join(", ", items.Select(format)) + "]";

    // Escaping each UTF-16 code unit preserves even non-BMP characters in chunked assembly attributes.
    internal static string Literal(string? value)
    {
        if (value == null) return "null";
        var text = new StringBuilder("\"");
        foreach (char c in value)
        {
            if (c == '"' || c == '\\') text.Append('\\').Append(c);
            else if (c < ' ' || c > '~') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else text.Append(c);
        }
        return text.Append('"').ToString();
    }
}
