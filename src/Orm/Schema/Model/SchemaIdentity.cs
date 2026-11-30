using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Korda.Orm.Schema;

/// <summary>Constructs portable identities from exact SQL name segments and declared column order.</summary>
public static class SchemaIdentity
{
    internal static readonly UTF8Encoding Utf8 = new(false, true);

    /// <summary>Identifies a physical SQL type.</summary>
    public static SchemaId Type(SchemaQualifiedName name) => Qualified("type", name);

    /// <summary>Identifies a table or view independently of its generated name.</summary>
    public static SchemaId Relation(SchemaRelationKind kind, SchemaQualifiedName name) =>
        Qualified(kind switch
        {
            SchemaRelationKind.Table => "table",
            SchemaRelationKind.View => "view",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        }, name);

    /// <summary>Identifies a column in its owning relation.</summary>
    public static SchemaId Column(SchemaId relation, string name) => Parts("column", relation.Value, name);

    /// <summary>Identifies an enum label within its owning SQL type for generated-name allocation.</summary>
    public static SchemaId EnumLabel(SchemaId type, string label) => Parts("enum-label", type.Value, label);

    /// <summary>Identifies an ordered primary or unique key.</summary>
    public static SchemaId Key(SchemaId relation, SchemaKeyKind kind, string? name, ImmutableArray<SchemaId> columns)
    {
        var parts = new List<string?> { relation.Value, kind switch
        {
            SchemaKeyKind.Primary => "primary",
            SchemaKeyKind.Unique => "unique",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        }, name };
        AddColumns(parts, columns);
        return Encode("key", parts);
    }

    /// <summary>Identifies a foreign key including both ordered column sequences.</summary>
    public static SchemaId ForeignKey(SchemaId relation, string? name, ImmutableArray<SchemaId> sourceColumns,
        SchemaId targetRelation, ImmutableArray<SchemaId> targetColumns)
    {
        var parts = new List<string?> { relation.Value, name };
        AddColumns(parts, sourceColumns);
        parts.Add(targetRelation.Value);
        AddColumns(parts, targetColumns);
        return Encode("foreign-key", parts);
    }

    private static void AddColumns(List<string?> parts, ImmutableArray<SchemaId> columns)
    {
        parts.Add(columns.Length.ToString(CultureInfo.InvariantCulture));
        foreach (var id in columns) parts.Add(id.Value);
    }

    private static SchemaId Qualified(string token, SchemaQualifiedName name) => Parts(token, name.Catalog, name.Schema, name.Name);
    internal static SchemaId Parts(string token, params string?[] parts) => Encode(token, parts);

    private static SchemaId Encode(string kind, IEnumerable<string?> parts)
    {
        var result = new StringBuilder(kind).Append('|');
        foreach (var part in parts)
        {
            if (part is null) result.Append("-1:");
            else result.Append(Utf8.GetByteCount(part).ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
        }
        return new SchemaId(result.ToString());
    }
}
