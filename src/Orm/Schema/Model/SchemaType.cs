using System;
using System.Collections.Immutable;

namespace Korda.Orm.Schema;

/// <summary>The SQL declaration represented by the type.</summary>
public enum SchemaTypeKind
{
    /// <summary>The scalar case.</summary>
    Scalar,
    /// <summary>The array case.</summary>
    Array,
    /// <summary>The domain case.</summary>
    Domain,
    /// <summary>The enum case.</summary>
    Enum,
    /// <summary>The range case.</summary>
    Range,
    /// <summary>The unresolved case.</summary>
    Unresolved,
}

/// <summary>Optional declared type modifiers. Null denotes an unspecified facet.</summary>
public sealed record SchemaTypeFacets(int? Length = null, int? Precision = null,
    int? Scale = null, bool? Unsigned = null, int? FractionalSeconds = null,
    string? CharacterSet = null, SchemaQualifiedName? Collation = null);

/// <summary>A physical SQL type and its ordered structural dependencies.</summary>
public sealed record SchemaType(SchemaId Id, SchemaQualifiedName StoreName,
    SchemaTypeKind Kind, SchemaId? BaseTypeId, SchemaId? ElementTypeId, SchemaId? RangeSubtypeId,
    ImmutableArray<string> EnumLabels, ImmutableArray<int?> Dimensions,
    SchemaTypeFacets Facets, SchemaTypeBinding? Binding);
