using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace Korda.Orm.Schema;

internal sealed class WireError : Exception
{
    internal WireError(string pointer) : base("Invalid schema JSON field.") => Pointer = pointer;
    internal string Pointer { get; }
}

internal readonly struct WireValue
{
    private readonly JsonElement element;
    private readonly string path;
    internal WireValue(JsonElement element, string path) => (this.element, this.path) = (element, path);
    internal bool IsNull => element.ValueKind == JsonValueKind.Null;
    internal WireError Invalid() => new(path);

    internal void CheckObject(params string[] fields)
    {
        if (element.ValueKind != JsonValueKind.Object) throw Invalid();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            string name;
            try { name = property.Name; }
            catch (InvalidOperationException) { throw Invalid(); }
            if (Array.IndexOf(fields, name) < 0) throw Invalid();
            if (!seen.Add(name)) throw new WireError(path + "/" + name);
        }
        if (seen.Count != fields.Length)
            foreach (var field in fields)
                if (!seen.Contains(field)) throw new WireError(path + "/" + field);
    }

    internal WireValue this[string name] => new(element.GetProperty(name), path + "/" + name);

    internal string Text()
    {
        if (element.ValueKind != JsonValueKind.String) throw Invalid();
        try { return element.GetString()!; }
        catch (InvalidOperationException) { throw Invalid(); }
    }

    internal int Integer() => element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value)
        ? value : throw Invalid();

    internal bool Boolean() => element.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw Invalid()
    };

    internal ImmutableArray<T> Items<T>(Func<WireValue, T> read)
    {
        if (element.ValueKind != JsonValueKind.Array) throw Invalid();
        var items = ImmutableArray.CreateBuilder<T>(element.GetArrayLength());
        foreach (var item in element.EnumerateArray())
            items.Add(read(new WireValue(item, path + "/" + items.Count.ToString(CultureInfo.InvariantCulture))));
        return items.MoveToImmutable();
    }
}

internal static class SchemaReader
{
    private static SchemaQualifiedName ReadQualifiedName(WireValue value)
    {
        value.CheckObject("catalog", "schema", "name");
        return new SchemaQualifiedName(
            value["catalog"].IsNull ? null : value["catalog"].Text(),
            value["schema"].IsNull ? null : value["schema"].Text(),
            value["name"].Text());
    }

    private static SchemaSetting ReadSetting(WireValue value)
    {
        value.CheckObject("name", "value");
        return new SchemaSetting(
            value["name"].Text(),
            value["value"].Text());
    }

    private static SchemaProfile ReadProfile(WireValue value)
    {
        value.CheckObject("id", "family", "serverVersion", "settings");
        return new SchemaProfile(
            value["id"].Text(),
            value["family"].Text(),
            value["serverVersion"].Text(),
            value["settings"].Items(static item => ReadSetting(item)));
    }

    private static SchemaGenerationOptions ReadGenerationOptions(WireValue value)
    {
        value.CheckObject("namespace", "generateRows", "generateMappings");
        return new SchemaGenerationOptions(
            value["namespace"].Text(),
            value["generateRows"].Boolean(),
            value["generateMappings"].Boolean());
    }

    private static SchemaTypeBinding ReadTypeBinding(WireValue value)
    {
        value.CheckObject("clrTypeName", "sqlTypeMember", "codecId");
        return new SchemaTypeBinding(
            value["clrTypeName"].Text(),
            value["sqlTypeMember"].Text(),
            value["codecId"].IsNull ? null : value["codecId"].Text());
    }

    private static SchemaOverride ReadOverride(WireValue value)
    {
        value.CheckObject("target", "clrName", "typeBinding");
        return new SchemaOverride(
            new SchemaId(value["target"].Text()),
            value["clrName"].IsNull ? null : value["clrName"].Text(),
            value["typeBinding"].IsNull ? null : ReadTypeBinding(value["typeBinding"]));
    }

    private static SchemaTypeFacets ReadTypeFacets(WireValue value)
    {
        value.CheckObject("length", "precision", "scale", "unsigned", "fractionalSeconds", "characterSet", "collation");
        return new SchemaTypeFacets(
            value["length"].IsNull ? null : value["length"].Integer(),
            value["precision"].IsNull ? null : value["precision"].Integer(),
            value["scale"].IsNull ? null : value["scale"].Integer(),
            value["unsigned"].IsNull ? null : value["unsigned"].Boolean(),
            value["fractionalSeconds"].IsNull ? null : value["fractionalSeconds"].Integer(),
            value["characterSet"].IsNull ? null : value["characterSet"].Text(),
            value["collation"].IsNull ? null : ReadQualifiedName(value["collation"]));
    }

    private static SchemaType ReadType(WireValue value)
    {
        value.CheckObject("id", "storeName", "kind", "baseTypeId", "elementTypeId", "rangeSubtypeId", "enumLabels", "dimensions", "facets", "binding");
        return new SchemaType(
            new SchemaId(value["id"].Text()),
            ReadQualifiedName(value["storeName"]),
            SchemaTypeKindFrom(value["kind"]),
            value["baseTypeId"].IsNull ? null : new SchemaId(value["baseTypeId"].Text()),
            value["elementTypeId"].IsNull ? null : new SchemaId(value["elementTypeId"].Text()),
            value["rangeSubtypeId"].IsNull ? null : new SchemaId(value["rangeSubtypeId"].Text()),
            value["enumLabels"].Items(static item => item.Text()),
            value["dimensions"].Items<int?>(static item => item.IsNull ? null : item.Integer()),
            ReadTypeFacets(value["facets"]),
            value["binding"].IsNull ? null : ReadTypeBinding(value["binding"]));
    }

    private static SchemaIdentityOptions ReadIdentityOptions(WireValue value)
    {
        value.CheckObject("start", "increment", "minimum", "maximum", "cache", "cycle");
        return new SchemaIdentityOptions(
            value["start"].IsNull ? null : value["start"].Text(),
            value["increment"].IsNull ? null : value["increment"].Text(),
            value["minimum"].IsNull ? null : value["minimum"].Text(),
            value["maximum"].IsNull ? null : value["maximum"].Text(),
            value["cache"].IsNull ? null : value["cache"].Text(),
            value["cycle"].IsNull ? null : value["cycle"].Boolean());
    }

    private static SchemaColumnGeneration ReadColumnGeneration(WireValue value)
    {
        value.CheckObject("kind", "expression", "identity");
        return new SchemaColumnGeneration(
            SchemaColumnGenerationKindFrom(value["kind"]),
            value["expression"].IsNull ? null : value["expression"].Text(),
            value["identity"].IsNull ? null : ReadIdentityOptions(value["identity"]));
    }

    private static SchemaColumnOptions ReadColumnOptions(WireValue value)
    {
        value.CheckObject("sqliteRowIdAlias", "sqliteAutoIncrement");
        return new SchemaColumnOptions(
            value["sqliteRowIdAlias"].IsNull ? null : value["sqliteRowIdAlias"].Boolean(),
            value["sqliteAutoIncrement"].IsNull ? null : value["sqliteAutoIncrement"].Boolean());
    }

    private static SchemaColumn ReadColumn(WireValue value)
    {
        value.CheckObject("id", "ordinal", "name", "typeId", "nullable", "facets", "dimensions", "generation", "hidden", "options", "clrName");
        return new SchemaColumn(
            new SchemaId(value["id"].Text()),
            value["ordinal"].Integer(),
            value["name"].Text(),
            new SchemaId(value["typeId"].Text()),
            value["nullable"].Boolean(),
            ReadTypeFacets(value["facets"]),
            value["dimensions"].Items<int?>(static item => item.IsNull ? null : item.Integer()),
            ReadColumnGeneration(value["generation"]),
            value["hidden"].Boolean(),
            ReadColumnOptions(value["options"]),
            value["clrName"].IsNull ? null : value["clrName"].Text());
    }

    private static SchemaKey ReadKey(WireValue value)
    {
        value.CheckObject("id", "name", "kind", "columns");
        return new SchemaKey(
            new SchemaId(value["id"].Text()),
            value["name"].IsNull ? null : value["name"].Text(),
            SchemaKeyKindFrom(value["kind"]),
            value["columns"].Items(static item => new SchemaId(item.Text())));
    }

    private static SchemaForeignKeyTargetColumn ReadForeignKeyTargetColumn(WireValue value)
    {
        value.CheckObject("id", "name", "typeId", "facets", "dimensions");
        return new SchemaForeignKeyTargetColumn(
            new SchemaId(value["id"].Text()),
            value["name"].Text(),
            new SchemaId(value["typeId"].Text()),
            ReadTypeFacets(value["facets"]),
            value["dimensions"].Items<int?>(static item => item.IsNull ? null : item.Integer()));
    }

    private static SchemaForeignKey ReadForeignKey(WireValue value)
    {
        value.CheckObject("id", "name", "sourceColumns", "targetRelationId", "targetRelationName", "targetColumns", "targetKeyId", "externalTarget", "onUpdate", "onDelete", "match", "deferrable", "initiallyDeferred");
        return new SchemaForeignKey(
            new SchemaId(value["id"].Text()),
            value["name"].IsNull ? null : value["name"].Text(),
            value["sourceColumns"].Items(static item => new SchemaId(item.Text())),
            new SchemaId(value["targetRelationId"].Text()),
            ReadQualifiedName(value["targetRelationName"]),
            value["targetColumns"].Items(static item => ReadForeignKeyTargetColumn(item)),
            value["targetKeyId"].IsNull ? null : new SchemaId(value["targetKeyId"].Text()),
            value["externalTarget"].Boolean(),
            SchemaReferentialActionFrom(value["onUpdate"]),
            SchemaReferentialActionFrom(value["onDelete"]),
            SchemaForeignKeyMatchFrom(value["match"]),
            value["deferrable"].IsNull ? null : value["deferrable"].Boolean(),
            value["initiallyDeferred"].IsNull ? null : value["initiallyDeferred"].Boolean());
    }

    private static SchemaRelationOptions ReadRelationOptions(WireValue value)
    {
        value.CheckObject("withoutRowId", "strict");
        return new SchemaRelationOptions(
            value["withoutRowId"].IsNull ? null : value["withoutRowId"].Boolean(),
            value["strict"].IsNull ? null : value["strict"].Boolean());
    }

    private static SchemaRelation ReadRelation(WireValue value)
    {
        value.CheckObject("id", "kind", "name", "columns", "keys", "foreignKeys", "options");
        return new SchemaRelation(
            new SchemaId(value["id"].Text()),
            SchemaRelationKindFrom(value["kind"]),
            ReadQualifiedName(value["name"]),
            value["columns"].Items(static item => ReadColumn(item)),
            value["keys"].Items(static item => ReadKey(item)),
            value["foreignKeys"].Items(static item => ReadForeignKey(item)),
            ReadRelationOptions(value["options"]));
    }

    internal static SchemaSnapshot ReadSnapshot(WireValue value)
    {
        value.CheckObject("formatVersion", "profile", "generation", "types", "relations", "overrides");
        return new SchemaSnapshot(
            value["formatVersion"].Integer(),
            ReadProfile(value["profile"]),
            ReadGenerationOptions(value["generation"]),
            value["types"].Items(static item => ReadType(item)),
            value["relations"].Items(static item => ReadRelation(item)),
            value["overrides"].Items(static item => ReadOverride(item)));
    }

    private static SchemaTypeKind SchemaTypeKindFrom(WireValue value) => value.Text() switch
    {
        "scalar" => SchemaTypeKind.Scalar,
        "array" => SchemaTypeKind.Array,
        "domain" => SchemaTypeKind.Domain,
        "enum" => SchemaTypeKind.Enum,
        "range" => SchemaTypeKind.Range,
        "unresolved" => SchemaTypeKind.Unresolved,
        _ => throw value.Invalid()
    };

    private static SchemaRelationKind SchemaRelationKindFrom(WireValue value) => value.Text() switch
    {
        "table" => SchemaRelationKind.Table,
        "view" => SchemaRelationKind.View,
        _ => throw value.Invalid()
    };

    private static SchemaColumnGenerationKind SchemaColumnGenerationKindFrom(WireValue value) => value.Text() switch
    {
        "none" => SchemaColumnGenerationKind.None,
        "default" => SchemaColumnGenerationKind.Default,
        "identityAlways" => SchemaColumnGenerationKind.IdentityAlways,
        "identityByDefault" => SchemaColumnGenerationKind.IdentityByDefault,
        "computedStored" => SchemaColumnGenerationKind.ComputedStored,
        "computedVirtual" => SchemaColumnGenerationKind.ComputedVirtual,
        _ => throw value.Invalid()
    };

    private static SchemaKeyKind SchemaKeyKindFrom(WireValue value) => value.Text() switch
    {
        "primary" => SchemaKeyKind.Primary,
        "unique" => SchemaKeyKind.Unique,
        _ => throw value.Invalid()
    };

    private static SchemaReferentialAction SchemaReferentialActionFrom(WireValue value) => value.Text() switch
    {
        "noAction" => SchemaReferentialAction.NoAction,
        "restrict" => SchemaReferentialAction.Restrict,
        "cascade" => SchemaReferentialAction.Cascade,
        "setNull" => SchemaReferentialAction.SetNull,
        "setDefault" => SchemaReferentialAction.SetDefault,
        _ => throw value.Invalid()
    };

    private static SchemaForeignKeyMatch SchemaForeignKeyMatchFrom(WireValue value) => value.Text() switch
    {
        "unspecified" => SchemaForeignKeyMatch.Unspecified,
        "simple" => SchemaForeignKeyMatch.Simple,
        "full" => SchemaForeignKeyMatch.Full,
        "partial" => SchemaForeignKeyMatch.Partial,
        _ => throw value.Invalid()
    };
}
