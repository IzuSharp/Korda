using System.Collections.Immutable;

namespace Korda.Orm.Generation.Model;

internal sealed record RowPlan(string TypeName, string MetadataName, string ClrIdentity,
    ImmutableArray<MemberPlan> Members, ConstructorPlan Constructor);

internal sealed record MemberPlan(string Name, string Alias, string TypeName, string TypeOfName,
    string ClrIdentity, string DeclaringClrIdentity, bool Nullable, string? ConversionId, NestedMemberPlan? Nested = null);

internal sealed record ConstructorPlan(ImmutableArray<int> Parameters, ImmutableArray<int> Assignments);
