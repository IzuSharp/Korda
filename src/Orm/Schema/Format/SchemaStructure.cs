using System.Globalization;
using System.Text;

namespace Korda.Orm.Schema;

// Check caller-constructed records before any semantic lookup or canonical encoding.
internal static class SchemaStructure
{
    private static void Text(string? text, string path)
    {
        if (text is null) throw new WireError(path);
        try { SchemaIdentity.Utf8.GetByteCount(text); }
        catch (EncoderFallbackException) { throw new WireError(path); }
    }

    private static void Check(SchemaQualifiedName? value, string path)
    {
        if (value is null) throw new WireError(path);
        if (value.Catalog is not null) Text(value.Catalog, path + "/catalog");
        if (value.Schema is not null) Text(value.Schema, path + "/schema");
        Text(value.Name, path + "/name");
    }

    private static void Check(SchemaSetting? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Name, path + "/name");
        Text(value.Value, path + "/value");
    }

    private static void Check(SchemaProfile? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Id, path + "/id");
        Text(value.Family, path + "/family");
        Text(value.ServerVersion, path + "/serverVersion");
        if (value.Settings.IsDefault) throw new WireError(path + "/settings");
        for (int j = 0; j < value.Settings.Length; j++)
        {
            var item = value.Settings[j];
            var itemPath = path + "/settings" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
    }

    private static void Check(SchemaGenerationOptions? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Namespace, path + "/namespace");
    }

    private static void Check(SchemaTypeBinding? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.ClrTypeName, path + "/clrTypeName");
        Text(value.SqlTypeMember, path + "/sqlTypeMember");
        if (value.CodecId is not null) Text(value.CodecId, path + "/codecId");
    }

    private static void Check(SchemaOverride? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Target.Value, path + "/target");
        if (value.ClrName is not null) Text(value.ClrName, path + "/clrName");
        if (value.TypeBinding is not null) Check(value.TypeBinding, path + "/typeBinding");
    }

    private static void Check(SchemaTypeFacets? value, string path)
    {
        if (value is null) throw new WireError(path);
        if (value.CharacterSet is not null) Text(value.CharacterSet, path + "/characterSet");
        if (value.Collation is not null) Check(value.Collation, path + "/collation");
    }

    private static void Check(SchemaType? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Id.Value, path + "/id");
        Check(value.StoreName, path + "/storeName");
        if (value.Kind is < SchemaTypeKind.Scalar or > SchemaTypeKind.Unresolved) throw new WireError(path + "/kind");
        if (value.BaseTypeId is { } baseTypeId) Text(baseTypeId.Value, path + "/baseTypeId");
        if (value.ElementTypeId is { } elementTypeId) Text(elementTypeId.Value, path + "/elementTypeId");
        if (value.RangeSubtypeId is { } rangeSubtypeId) Text(rangeSubtypeId.Value, path + "/rangeSubtypeId");
        if (value.EnumLabels.IsDefault) throw new WireError(path + "/enumLabels");
        for (int j = 0; j < value.EnumLabels.Length; j++)
        {
            var item = value.EnumLabels[j];
            var itemPath = path + "/enumLabels" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Text(item, itemPath);
        }
        if (value.Dimensions.IsDefault) throw new WireError(path + "/dimensions");
        Check(value.Facets, path + "/facets");
        if (value.Binding is not null) Check(value.Binding, path + "/binding");
    }

    private static void Check(SchemaIdentityOptions? value, string path)
    {
        if (value is null) throw new WireError(path);
        if (value.Start is not null) Text(value.Start, path + "/start");
        if (value.Increment is not null) Text(value.Increment, path + "/increment");
        if (value.Minimum is not null) Text(value.Minimum, path + "/minimum");
        if (value.Maximum is not null) Text(value.Maximum, path + "/maximum");
        if (value.Cache is not null) Text(value.Cache, path + "/cache");
    }

    private static void Check(SchemaColumnGeneration? value, string path)
    {
        if (value is null) throw new WireError(path);
        if (value.Kind is < SchemaColumnGenerationKind.None or > SchemaColumnGenerationKind.ComputedVirtual) throw new WireError(path + "/kind");
        if (value.Expression is not null) Text(value.Expression, path + "/expression");
        if (value.Identity is not null) Check(value.Identity, path + "/identity");
    }

    private static void Check(SchemaColumnOptions? value, string path)
    {
        if (value is null) throw new WireError(path);

    }

    private static void Check(SchemaColumn? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Id.Value, path + "/id");
        Text(value.Name, path + "/name");
        Text(value.TypeId.Value, path + "/typeId");
        Check(value.Facets, path + "/facets");
        if (value.Dimensions.IsDefault) throw new WireError(path + "/dimensions");
        Check(value.Generation, path + "/generation");
        Check(value.Options, path + "/options");
        if (value.ClrName is not null) Text(value.ClrName, path + "/clrName");
    }

    private static void Check(SchemaKey? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Id.Value, path + "/id");
        if (value.Name is not null) Text(value.Name, path + "/name");
        if (value.Kind is < SchemaKeyKind.Primary or > SchemaKeyKind.Unique) throw new WireError(path + "/kind");
        if (value.Columns.IsDefault) throw new WireError(path + "/columns");
        for (int j = 0; j < value.Columns.Length; j++)
        {
            var item = value.Columns[j];
            var itemPath = path + "/columns" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Text(item.Value, itemPath);
        }
    }

    private static void Check(SchemaForeignKeyTargetColumn? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Id.Value, path + "/id");
        Text(value.Name, path + "/name");
        Text(value.TypeId.Value, path + "/typeId");
        Check(value.Facets, path + "/facets");
        if (value.Dimensions.IsDefault) throw new WireError(path + "/dimensions");
    }

    private static void Check(SchemaForeignKey? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Id.Value, path + "/id");
        if (value.Name is not null) Text(value.Name, path + "/name");
        if (value.SourceColumns.IsDefault) throw new WireError(path + "/sourceColumns");
        for (int j = 0; j < value.SourceColumns.Length; j++)
        {
            var item = value.SourceColumns[j];
            var itemPath = path + "/sourceColumns" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Text(item.Value, itemPath);
        }
        Text(value.TargetRelationId.Value, path + "/targetRelationId");
        Check(value.TargetRelationName, path + "/targetRelationName");
        if (value.TargetColumns.IsDefault) throw new WireError(path + "/targetColumns");
        for (int j = 0; j < value.TargetColumns.Length; j++)
        {
            var item = value.TargetColumns[j];
            var itemPath = path + "/targetColumns" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
        if (value.TargetKeyId is { } targetKeyId) Text(targetKeyId.Value, path + "/targetKeyId");
        if (value.OnUpdate is < SchemaReferentialAction.NoAction or > SchemaReferentialAction.SetDefault) throw new WireError(path + "/onUpdate");
        if (value.OnDelete is < SchemaReferentialAction.NoAction or > SchemaReferentialAction.SetDefault) throw new WireError(path + "/onDelete");
        if (value.Match is < SchemaForeignKeyMatch.Unspecified or > SchemaForeignKeyMatch.Partial) throw new WireError(path + "/match");
    }

    private static void Check(SchemaRelationOptions? value, string path)
    {
        if (value is null) throw new WireError(path);

    }

    private static void Check(SchemaRelation? value, string path)
    {
        if (value is null) throw new WireError(path);
        Text(value.Id.Value, path + "/id");
        if (value.Kind is < SchemaRelationKind.Table or > SchemaRelationKind.View) throw new WireError(path + "/kind");
        Check(value.Name, path + "/name");
        if (value.Columns.IsDefault) throw new WireError(path + "/columns");
        for (int j = 0; j < value.Columns.Length; j++)
        {
            var item = value.Columns[j];
            var itemPath = path + "/columns" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
        if (value.Keys.IsDefault) throw new WireError(path + "/keys");
        for (int j = 0; j < value.Keys.Length; j++)
        {
            var item = value.Keys[j];
            var itemPath = path + "/keys" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
        if (value.ForeignKeys.IsDefault) throw new WireError(path + "/foreignKeys");
        for (int j = 0; j < value.ForeignKeys.Length; j++)
        {
            var item = value.ForeignKeys[j];
            var itemPath = path + "/foreignKeys" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
        Check(value.Options, path + "/options");
    }

    internal static void Check(SchemaSnapshot? value, string path)
    {
        if (value is null) throw new WireError(path);
        Check(value.Profile, path + "/profile");
        Check(value.Generation, path + "/generation");
        if (value.Types.IsDefault) throw new WireError(path + "/types");
        for (int j = 0; j < value.Types.Length; j++)
        {
            var item = value.Types[j];
            var itemPath = path + "/types" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
        if (value.Relations.IsDefault) throw new WireError(path + "/relations");
        for (int j = 0; j < value.Relations.Length; j++)
        {
            var item = value.Relations[j];
            var itemPath = path + "/relations" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
        if (value.Overrides.IsDefault) throw new WireError(path + "/overrides");
        for (int j = 0; j < value.Overrides.Length; j++)
        {
            var item = value.Overrides[j];
            var itemPath = path + "/overrides" + "/" + j.ToString(CultureInfo.InvariantCulture);
            Check(item, itemPath);
        }
    }
}
