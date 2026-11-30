using System;
using System.Text.Json;

namespace Korda.Orm.Schema;

internal static class SchemaWriter
{
    private static void Write(Utf8JsonWriter writer, SchemaQualifiedName value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("catalog");
        writer.WriteStringValue(value.Catalog);
        writer.WritePropertyName("schema");
        writer.WriteStringValue(value.Schema);
        writer.WritePropertyName("name");
        writer.WriteStringValue(value.Name);
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaSetting value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("name");
        writer.WriteStringValue(value.Name);
        writer.WritePropertyName("value");
        writer.WriteStringValue(value.Value);
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaProfile value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        writer.WriteStringValue(value.Id);
        writer.WritePropertyName("family");
        writer.WriteStringValue(value.Family);
        writer.WritePropertyName("serverVersion");
        writer.WriteStringValue(value.ServerVersion);
        writer.WritePropertyName("settings");
        writer.WriteStartArray();
        foreach (var item in value.Settings)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaGenerationOptions value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("namespace");
        writer.WriteStringValue(value.Namespace);
        writer.WritePropertyName("generateRows");
        writer.WriteBooleanValue(value.GenerateRows);
        writer.WritePropertyName("generateMappings");
        writer.WriteBooleanValue(value.GenerateMappings);
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaTypeBinding value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("clrTypeName");
        writer.WriteStringValue(value.ClrTypeName);
        writer.WritePropertyName("sqlTypeMember");
        writer.WriteStringValue(value.SqlTypeMember);
        writer.WritePropertyName("codecId");
        writer.WriteStringValue(value.CodecId);
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaOverride value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("target");
        writer.WriteStringValue(value.Target.Value);
        writer.WritePropertyName("clrName");
        writer.WriteStringValue(value.ClrName);
        writer.WritePropertyName("typeBinding");
        if (value.TypeBinding is { } typeBinding)
            Write(writer, typeBinding);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaTypeFacets value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("length");
        if (value.Length is { } length)
            writer.WriteNumberValue(length);
        else writer.WriteNullValue();
        writer.WritePropertyName("precision");
        if (value.Precision is { } precision)
            writer.WriteNumberValue(precision);
        else writer.WriteNullValue();
        writer.WritePropertyName("scale");
        if (value.Scale is { } scale)
            writer.WriteNumberValue(scale);
        else writer.WriteNullValue();
        writer.WritePropertyName("unsigned");
        if (value.Unsigned is { } unsigned)
            writer.WriteBooleanValue(unsigned);
        else writer.WriteNullValue();
        writer.WritePropertyName("fractionalSeconds");
        if (value.FractionalSeconds is { } fractionalSeconds)
            writer.WriteNumberValue(fractionalSeconds);
        else writer.WriteNullValue();
        writer.WritePropertyName("characterSet");
        writer.WriteStringValue(value.CharacterSet);
        writer.WritePropertyName("collation");
        if (value.Collation is { } collation)
            Write(writer, collation);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaType value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        writer.WriteStringValue(value.Id.Value);
        writer.WritePropertyName("storeName");
        Write(writer, value.StoreName);
        writer.WritePropertyName("kind");
        writer.WriteStringValue(value.Kind switch
        {
            SchemaTypeKind.Scalar => "scalar",
            SchemaTypeKind.Array => "array",
            SchemaTypeKind.Domain => "domain",
            SchemaTypeKind.Enum => "enum",
            SchemaTypeKind.Range => "range",
            SchemaTypeKind.Unresolved => "unresolved",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
        writer.WritePropertyName("baseTypeId");
        if (value.BaseTypeId is { } baseTypeId)
            writer.WriteStringValue(baseTypeId.Value);
        else writer.WriteNullValue();
        writer.WritePropertyName("elementTypeId");
        if (value.ElementTypeId is { } elementTypeId)
            writer.WriteStringValue(elementTypeId.Value);
        else writer.WriteNullValue();
        writer.WritePropertyName("rangeSubtypeId");
        if (value.RangeSubtypeId is { } rangeSubtypeId)
            writer.WriteStringValue(rangeSubtypeId.Value);
        else writer.WriteNullValue();
        writer.WritePropertyName("enumLabels");
        writer.WriteStartArray();
        foreach (var item in value.EnumLabels)
            writer.WriteStringValue(item);
        writer.WriteEndArray();
        writer.WritePropertyName("dimensions");
        writer.WriteStartArray();
        foreach (var item in value.Dimensions)
            if (item is { } n)
                writer.WriteNumberValue(n);
            else writer.WriteNullValue();
        writer.WriteEndArray();
        writer.WritePropertyName("facets");
        Write(writer, value.Facets);
        writer.WritePropertyName("binding");
        if (value.Binding is { } binding)
            Write(writer, binding);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaIdentityOptions value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("start");
        writer.WriteStringValue(value.Start);
        writer.WritePropertyName("increment");
        writer.WriteStringValue(value.Increment);
        writer.WritePropertyName("minimum");
        writer.WriteStringValue(value.Minimum);
        writer.WritePropertyName("maximum");
        writer.WriteStringValue(value.Maximum);
        writer.WritePropertyName("cache");
        writer.WriteStringValue(value.Cache);
        writer.WritePropertyName("cycle");
        if (value.Cycle is { } cycle)
            writer.WriteBooleanValue(cycle);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaColumnGeneration value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("kind");
        writer.WriteStringValue(value.Kind switch
        {
            SchemaColumnGenerationKind.None => "none",
            SchemaColumnGenerationKind.Default => "default",
            SchemaColumnGenerationKind.IdentityAlways => "identityAlways",
            SchemaColumnGenerationKind.IdentityByDefault => "identityByDefault",
            SchemaColumnGenerationKind.ComputedStored => "computedStored",
            SchemaColumnGenerationKind.ComputedVirtual => "computedVirtual",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
        writer.WritePropertyName("expression");
        writer.WriteStringValue(value.Expression);
        writer.WritePropertyName("identity");
        if (value.Identity is { } identity)
            Write(writer, identity);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaColumnOptions value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("sqliteRowIdAlias");
        if (value.SqliteRowIdAlias is { } sqliteRowIdAlias)
            writer.WriteBooleanValue(sqliteRowIdAlias);
        else writer.WriteNullValue();
        writer.WritePropertyName("sqliteAutoIncrement");
        if (value.SqliteAutoIncrement is { } sqliteAutoIncrement)
            writer.WriteBooleanValue(sqliteAutoIncrement);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaColumn value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        writer.WriteStringValue(value.Id.Value);
        writer.WritePropertyName("ordinal");
        writer.WriteNumberValue(value.Ordinal);
        writer.WritePropertyName("name");
        writer.WriteStringValue(value.Name);
        writer.WritePropertyName("typeId");
        writer.WriteStringValue(value.TypeId.Value);
        writer.WritePropertyName("nullable");
        writer.WriteBooleanValue(value.Nullable);
        writer.WritePropertyName("facets");
        Write(writer, value.Facets);
        writer.WritePropertyName("dimensions");
        writer.WriteStartArray();
        foreach (var item in value.Dimensions)
            if (item is { } n)
                writer.WriteNumberValue(n);
            else writer.WriteNullValue();
        writer.WriteEndArray();
        writer.WritePropertyName("generation");
        Write(writer, value.Generation);
        writer.WritePropertyName("hidden");
        writer.WriteBooleanValue(value.Hidden);
        writer.WritePropertyName("options");
        Write(writer, value.Options);
        writer.WritePropertyName("clrName");
        writer.WriteStringValue(value.ClrName);
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaKey value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        writer.WriteStringValue(value.Id.Value);
        writer.WritePropertyName("name");
        writer.WriteStringValue(value.Name);
        writer.WritePropertyName("kind");
        writer.WriteStringValue(value.Kind switch
        {
            SchemaKeyKind.Primary => "primary",
            SchemaKeyKind.Unique => "unique",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
        writer.WritePropertyName("columns");
        writer.WriteStartArray();
        foreach (var item in value.Columns)
            writer.WriteStringValue(item.Value);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaForeignKeyTargetColumn value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        writer.WriteStringValue(value.Id.Value);
        writer.WritePropertyName("name");
        writer.WriteStringValue(value.Name);
        writer.WritePropertyName("typeId");
        writer.WriteStringValue(value.TypeId.Value);
        writer.WritePropertyName("facets");
        Write(writer, value.Facets);
        writer.WritePropertyName("dimensions");
        writer.WriteStartArray();
        foreach (var item in value.Dimensions)
            if (item is { } n)
                writer.WriteNumberValue(n);
            else writer.WriteNullValue();
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaForeignKey value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        writer.WriteStringValue(value.Id.Value);
        writer.WritePropertyName("name");
        writer.WriteStringValue(value.Name);
        writer.WritePropertyName("sourceColumns");
        writer.WriteStartArray();
        foreach (var item in value.SourceColumns)
            writer.WriteStringValue(item.Value);
        writer.WriteEndArray();
        writer.WritePropertyName("targetRelationId");
        writer.WriteStringValue(value.TargetRelationId.Value);
        writer.WritePropertyName("targetRelationName");
        Write(writer, value.TargetRelationName);
        writer.WritePropertyName("targetColumns");
        writer.WriteStartArray();
        foreach (var item in value.TargetColumns)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WritePropertyName("targetKeyId");
        if (value.TargetKeyId is { } targetKeyId)
            writer.WriteStringValue(targetKeyId.Value);
        else writer.WriteNullValue();
        writer.WritePropertyName("externalTarget");
        writer.WriteBooleanValue(value.ExternalTarget);
        writer.WritePropertyName("onUpdate");
        writer.WriteStringValue(value.OnUpdate switch
        {
            SchemaReferentialAction.NoAction => "noAction",
            SchemaReferentialAction.Restrict => "restrict",
            SchemaReferentialAction.Cascade => "cascade",
            SchemaReferentialAction.SetNull => "setNull",
            SchemaReferentialAction.SetDefault => "setDefault",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
        writer.WritePropertyName("onDelete");
        writer.WriteStringValue(value.OnDelete switch
        {
            SchemaReferentialAction.NoAction => "noAction",
            SchemaReferentialAction.Restrict => "restrict",
            SchemaReferentialAction.Cascade => "cascade",
            SchemaReferentialAction.SetNull => "setNull",
            SchemaReferentialAction.SetDefault => "setDefault",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
        writer.WritePropertyName("match");
        writer.WriteStringValue(value.Match switch
        {
            SchemaForeignKeyMatch.Unspecified => "unspecified",
            SchemaForeignKeyMatch.Simple => "simple",
            SchemaForeignKeyMatch.Full => "full",
            SchemaForeignKeyMatch.Partial => "partial",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
        writer.WritePropertyName("deferrable");
        if (value.Deferrable is { } deferrable)
            writer.WriteBooleanValue(deferrable);
        else writer.WriteNullValue();
        writer.WritePropertyName("initiallyDeferred");
        if (value.InitiallyDeferred is { } initiallyDeferred)
            writer.WriteBooleanValue(initiallyDeferred);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaRelationOptions value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("withoutRowId");
        if (value.WithoutRowId is { } withoutRowId)
            writer.WriteBooleanValue(withoutRowId);
        else writer.WriteNullValue();
        writer.WritePropertyName("strict");
        if (value.Strict is { } strict)
            writer.WriteBooleanValue(strict);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, SchemaRelation value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        writer.WriteStringValue(value.Id.Value);
        writer.WritePropertyName("kind");
        writer.WriteStringValue(value.Kind switch
        {
            SchemaRelationKind.Table => "table",
            SchemaRelationKind.View => "view",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
        writer.WritePropertyName("name");
        Write(writer, value.Name);
        writer.WritePropertyName("columns");
        writer.WriteStartArray();
        foreach (var item in value.Columns)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WritePropertyName("keys");
        writer.WriteStartArray();
        foreach (var item in value.Keys)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WritePropertyName("foreignKeys");
        writer.WriteStartArray();
        foreach (var item in value.ForeignKeys)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WritePropertyName("options");
        Write(writer, value.Options);
        writer.WriteEndObject();
    }

    internal static void Write(Utf8JsonWriter writer, SchemaSnapshot value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("formatVersion");
        writer.WriteNumberValue(value.FormatVersion);
        writer.WritePropertyName("profile");
        Write(writer, value.Profile);
        writer.WritePropertyName("generation");
        Write(writer, value.Generation);
        writer.WritePropertyName("types");
        writer.WriteStartArray();
        foreach (var item in value.Types)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WritePropertyName("relations");
        writer.WriteStartArray();
        foreach (var item in value.Relations)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WritePropertyName("overrides");
        writer.WriteStartArray();
        foreach (var item in value.Overrides)
            Write(writer, item);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
