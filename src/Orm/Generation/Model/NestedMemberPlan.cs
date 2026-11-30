namespace Korda.Orm.Generation.Model;

// A null row denotes a closed scalar element, including a one-cell collection projection.
internal sealed record NestedMemberPlan(string Kind, string ElementType, string ElementIdentity, string ElementTypeOf,
    RowPlan? Row, bool Positional);
