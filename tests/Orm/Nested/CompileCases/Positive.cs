using System.Collections.Immutable;
using Korda.Orm;

internal static class Positive
{
    internal static (Field<NestedRow<int>>, Field<ImmutableArray<int>>) Project(
        Projection<int> projection, Field<long> key, Query<int> query) =>
        (Nested.Optional(projection, key), Nested.Collect(query, new NestedOptions(maxItems: 64)));
}
