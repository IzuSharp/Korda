using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;

#if INVALID_CYCLE
[DbRow]
internal sealed record Tree([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Tree> Children);
#elif INVALID_KIND
[DbRow]
internal sealed record WrongWrapper([property: DbNested(ResultMemberKind.OptionalRow)] ImmutableArray<int> Values);
#elif CONFLICTING_ANNOTATIONS
[DbRow]
internal sealed record Conflict(
    [property: DbNested(ResultMemberKind.OptionalRow)]
    [param: DbNested(ResultMemberKind.Collection)]
    NestedRow<Address> Child);
#endif
