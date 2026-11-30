using System.Collections.Immutable;
using Korda.Orm.Schema;

namespace Korda.Orm.Execution.Metadata;

/// <summary>The profile, object selection and explicit generation overrides used for catalog acquisition.</summary>
public sealed record SchemaReadOptions(SqlProfile Profile, ImmutableArray<SchemaNameFilter> Includes,
    ImmutableArray<SchemaNameFilter> Excludes, SchemaGenerationOptions Generation,
    ImmutableArray<SchemaOverride> Overrides, UnresolvedTypePolicy UnresolvedTypes = UnresolvedTypePolicy.Error);
