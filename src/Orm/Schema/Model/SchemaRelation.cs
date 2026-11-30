using System;
using System.Collections.Immutable;

namespace Korda.Orm.Schema;

/// <summary>The kind of relation discovered by the metadata source.</summary>
public enum SchemaRelationKind
{
    /// <summary>The table case.</summary>
    Table,
    /// <summary>The view case.</summary>
    View,
}

/// <summary>The mechanism that supplies a generated column value.</summary>
public enum SchemaColumnGenerationKind
{
    /// <summary>The none case.</summary>
    None,
    /// <summary>The default case.</summary>
    Default,
    /// <summary>The identity always case.</summary>
    IdentityAlways,
    /// <summary>The identity by default case.</summary>
    IdentityByDefault,
    /// <summary>The computed stored case.</summary>
    ComputedStored,
    /// <summary>The computed virtual case.</summary>
    ComputedVirtual,
}

/// <summary>Structural identity-sequence options recorded as exact integer strings.</summary>
public sealed record SchemaIdentityOptions(string? Start, string? Increment,
    string? Minimum, string? Maximum, string? Cache, bool? Cycle);

/// <summary>A generation tag with its expression or structural identity options.</summary>
public sealed record SchemaColumnGeneration(SchemaColumnGenerationKind Kind,
    string? Expression, SchemaIdentityOptions? Identity);

/// <summary>SQLite rowid and auto-increment semantics when applicable.</summary>
public sealed record SchemaColumnOptions(bool? SqliteRowIdAlias = null,
    bool? SqliteAutoIncrement = null);

/// <summary>An ordered column including its physical type, generation and nullability.</summary>
public sealed record SchemaColumn(SchemaId Id, int Ordinal, string Name,
    SchemaId TypeId, bool Nullable, SchemaTypeFacets Facets,
    ImmutableArray<int?> Dimensions, SchemaColumnGeneration Generation,
    bool Hidden, SchemaColumnOptions Options, string? ClrName = null);

/// <summary>The uniqueness constraint declared by a key.</summary>
public enum SchemaKeyKind
{
    /// <summary>The primary case.</summary>
    Primary,
    /// <summary>The unique case.</summary>
    Unique,
}

/// <summary>A declared key with its semantic column order.</summary>
public sealed record SchemaKey(SchemaId Id, string? Name, SchemaKeyKind Kind,
    ImmutableArray<SchemaId> Columns);

/// <summary>The action requested by a foreign-key constraint.</summary>
public enum SchemaReferentialAction
{
    /// <summary>The no action case.</summary>
    NoAction,
    /// <summary>The restrict case.</summary>
    Restrict,
    /// <summary>The cascade case.</summary>
    Cascade,
    /// <summary>The set null case.</summary>
    SetNull,
    /// <summary>The set default case.</summary>
    SetDefault,
}

/// <summary>How a foreign key matches composite target keys.</summary>
public enum SchemaForeignKeyMatch
{
    /// <summary>The unspecified case.</summary>
    Unspecified,
    /// <summary>The simple case.</summary>
    Simple,
    /// <summary>The full case.</summary>
    Full,
    /// <summary>The partial case.</summary>
    Partial,
}

/// <summary>The retained identity and type usage of a referenced column.</summary>
public sealed record SchemaForeignKeyTargetColumn(SchemaId Id, string Name,
    SchemaId TypeId, SchemaTypeFacets Facets, ImmutableArray<int?> Dimensions);

/// <summary>A referential constraint with ordered source and target column metadata.</summary>
public sealed record SchemaForeignKey(SchemaId Id, string? Name,
    ImmutableArray<SchemaId> SourceColumns, SchemaId TargetRelationId,
    SchemaQualifiedName TargetRelationName,
    ImmutableArray<SchemaForeignKeyTargetColumn> TargetColumns,
    SchemaId? TargetKeyId, bool ExternalTarget,
    SchemaReferentialAction OnUpdate, SchemaReferentialAction OnDelete,
    SchemaForeignKeyMatch Match, bool? Deferrable, bool? InitiallyDeferred);

/// <summary>SQLite storage options when applicable.</summary>
public sealed record SchemaRelationOptions(bool? WithoutRowId = null,
    bool? Strict = null);

/// <summary>A named table or view with its columns and constraints.</summary>
public sealed record SchemaRelation(SchemaId Id, SchemaRelationKind Kind,
    SchemaQualifiedName Name, ImmutableArray<SchemaColumn> Columns,
    ImmutableArray<SchemaKey> Keys, ImmutableArray<SchemaForeignKey> ForeignKeys,
    SchemaRelationOptions Options);
