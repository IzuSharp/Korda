using System;
using System.Collections.Immutable;

// Metadata semantics reference: jOOQ-meta 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177),
// org.jooq.meta.{Database,AbstractDefinition,TableDefinition,ColumnDefinition,UniqueKeyDefinition},
// postgres.PostgresDatabase and sqlite.SQLiteTableDefinition (Apache-2.0; jOOQ-meta/NOTICE.txt).
// This independent offline model retains qualified names and ordered columns/keys without JDBC objects.
namespace Korda.Orm.Schema;

/// <summary>The portable, length-prefixed identity of a database object.</summary>
public readonly record struct SchemaId(string Value);

/// <summary>The exact catalog, schema and local name from the database.</summary>
public sealed record SchemaQualifiedName(string? Catalog, string? Schema, string Name);

/// <summary>A nonsecret setting that changes the semantics of this profile.</summary>
public sealed record SchemaSetting(string Name, string Value);

/// <summary>The provider family, server version and semantic settings used to acquire this snapshot.</summary>
public sealed record SchemaProfile(string Id, string Family, string ServerVersion,
    ImmutableArray<SchemaSetting> Settings);

/// <summary>The owned namespace and declarations requested by the consumer.</summary>
public sealed record SchemaGenerationOptions(string Namespace,
    bool GenerateRows, bool GenerateMappings);

/// <summary>Three independent ordinal glob patterns over the qualified name.</summary>
public sealed record SchemaNameFilter(string? CatalogPattern,
    string? SchemaPattern, string NamePattern);

/// <summary>Controls whether an unresolved SQL type can be recorded without a static binding.</summary>
public enum UnresolvedTypePolicy
{
    /// <summary>The error case.</summary>
    Error,
    /// <summary>The record case.</summary>
    Record,
}

/// <summary>The qualified CLR carrier, static SQL type member and optional codec declaration.</summary>
public sealed record SchemaTypeBinding(string ClrTypeName, string SqlTypeMember,
    string? CodecId = null);

/// <summary>Replaces a generation spelling or binding while preserving physical identity.</summary>
public sealed record SchemaOverride(SchemaId Target, string? ClrName = null,
    SchemaTypeBinding? TypeBinding = null);

/// <summary>An immutable, offline snapshot of a schema and its generation inputs.</summary>
public sealed record SchemaSnapshot(int FormatVersion, SchemaProfile Profile,
    SchemaGenerationOptions Generation, ImmutableArray<SchemaType> Types,
    ImmutableArray<SchemaRelation> Relations, ImmutableArray<SchemaOverride> Overrides);
