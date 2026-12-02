namespace Korda.Orm.Generation.Model;

// Variable records bind each scalar cell from the declared positional SQL layout.
internal sealed record NestedMemberPlan(string Kind, string ElementType, string ElementIdentity, string ElementTypeOf,
    RowPlan? Row, bool Positional, bool VariableRecord);
