using System.Collections.Immutable;

namespace Korda.Orm.Generation.Model;

internal sealed record SchemaMappingContext(string SnapshotHash, ImmutableArray<RowPlan> Rows);
