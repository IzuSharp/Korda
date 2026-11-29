using System.Collections.Immutable;

namespace Korda.Orm;

// Typed C# data for the public jOOQ DDL Step operations, version 3.21.10
// (3c58109e7ab69772de75e640852935ee7e284177, jOOQ/src/main/java/org/jooq/*Step.java).
// These records represent construction state only; the SQL dialect owns each rendering rule.
internal enum DdlVerb { Create, Alter, Drop, Truncate, Comment, Grant, Revoke }
internal enum DdlObject { Table, Schema, Database, Domain, Type, Index, View, MaterializedView, Sequence, CommentTarget, PrivilegeTarget }
internal enum DdlTableScope { Persistent, Temporary, GlobalTemporary, LocalTemporary }
internal enum DdlExistence { Default, IfExists, IfNotExists, OrReplace }
internal enum DdlDependencyMode { Default, Cascade, Restrict }
internal enum DdlIdentity { Default, Always, ByDefault }
internal enum DdlGeneration { Default, Virtual, Stored }
internal enum DdlDataMode { Default, WithData, WithNoData }
internal enum DdlCommitMode { Default, DeleteRows, PreserveRows, Drop }
internal enum DdlPositionKind { First, Before, After }
internal enum DdlConstraintKind { PrimaryKey, Unique, Check, ForeignKey }
internal enum DdlReferenceAction { Default, NoAction, Restrict, Cascade, SetNull, SetDefault }
internal enum DdlSequenceChoice { Unspecified, Explicit, None }
internal enum DdlPrincipalKind { User, Role, Public }
internal enum DdlPrivilege { Select, Insert, Update, Delete, References, Usage, Execute, All }
internal enum DdlValidation { Default, Validate, NoValidate }
internal enum DdlTargetKind { Table, View, MaterializedView, Column, Function, Procedure, Index, Schema, Database, Domain, Type, Sequence, Constraint }
internal enum DdlCommandRequirement { Native, Emulation }
internal enum StatementPlanKind { Single, Sequence }
internal enum StatementResultEffect { NoRows, Rows, AffectedCount }
internal enum StatementTransactionEffect { None, Transactional, MayAutoCommit }
internal enum DdlIdentityRestart { Default, Restart, Continue }

internal sealed record DdlColumn(SqlName Name, SqlTypeDescriptor Type, SqlNode? Default,
    DdlIdentity Identity, DdlGeneration Generation, SqlNode? GeneratedExpression);
internal sealed record DdlConstraint(SqlName? Name, DdlConstraintKind Kind, ImmutableArray<SqlName> Columns,
    SqlNode? Check, SqlName? ReferencedTable, ImmutableArray<SqlName> ReferencedColumns,
    DdlReferenceAction OnUpdate, DdlReferenceAction OnDelete)
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<SqlName> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
    public ImmutableArray<SqlName> ReferencedColumns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(ReferencedColumns);
}
internal sealed record DdlPosition(DdlPositionKind Kind, SqlName? RelativeTo);
internal sealed record SequenceOption(DdlSequenceChoice Choice, SqlNode? Value);
internal abstract record TableElement;
internal sealed record TableColumnElement(DdlColumn Column) : TableElement;
internal sealed record TableConstraintElement(DdlConstraint Constraint) : TableElement;
internal sealed record TableIndexElement(SqlName? Name, DefineIndex Definition) : TableElement;
internal sealed record TableOutputName(SqlName Name) : TableElement;

internal abstract record DdlAction;
internal sealed record DefineTable(ImmutableArray<TableElement> Elements, QueryNode? As,
    DdlDataMode Data, DdlCommitMode OnCommit, string? Comment, DdlTableScope Scope) : DdlAction
{
    public ImmutableArray<TableElement> Elements { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Elements);
}
internal sealed record DefineIndex(SqlName? Table, ImmutableArray<SortNode> Keys,
    ImmutableArray<SqlName> Include, SqlNode? Predicate, bool Unique, bool ExcludeNullKeys) : DdlAction
{
    public ImmutableArray<SortNode> Keys { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Keys);
    public ImmutableArray<SqlName> Include { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Include);
}
internal sealed record DefineView(ImmutableArray<SqlName> OutputNames, QueryNode? As) : DdlAction
{
    public ImmutableArray<SqlName> OutputNames { get; init => field = Frozen.Copy(value); } = Frozen.Copy(OutputNames);
}
internal sealed record DefineDomain(SqlTypeDescriptor? BaseType, SqlNode? Default,
    ImmutableArray<DdlConstraint> Constraints) : DdlAction
{
    public ImmutableArray<DdlConstraint> Constraints { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Constraints);
}
internal sealed record DefineEnum(ImmutableArray<string> Labels) : DdlAction
{
    public ImmutableArray<string> Labels { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Labels);
}
internal sealed record DefineComposite(ImmutableArray<DdlColumn> Attributes) : DdlAction
{
    public ImmutableArray<DdlColumn> Attributes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Attributes);
}
internal sealed record DefineSequence(SqlTypeDescriptor? Type, SequenceOption Start, SequenceOption Increment,
    SequenceOption Min, SequenceOption Max, SequenceOption Cache, bool? Cycle, SqlName? Owner) : DdlAction;
internal sealed record DefineNamespace(SqlName? Authorization) : DdlAction;
internal sealed record RenameObject(SqlName OldName, SqlName NewName) : DdlAction;
internal sealed record ChangeOwner(SqlName NewOwner) : DdlAction;
internal sealed record ChangeNamespace(SqlName NewNamespace) : DdlAction;
internal sealed record AddColumn(DdlColumn Column, DdlPosition? Position, DdlExistence Existence) : DdlAction;
internal sealed record AddConstraint(DdlConstraint Constraint, DdlValidation Validation) : DdlAction;
internal sealed record DropColumn(SqlName Column, DdlDependencyMode Dependencies, DdlExistence Existence) : DdlAction;
internal sealed record DropConstraint(SqlName Constraint, DdlDependencyMode Dependencies, DdlExistence Existence) : DdlAction;
internal sealed record ChangeColumnType(SqlName Column, SqlTypeDescriptor Type, SqlNode? Using) : DdlAction;
internal sealed record ChangeNullability(SqlName Column, SqlNullability Nullability) : DdlAction;
internal sealed record ChangeDefault(SqlName? Column, SqlNode? DefaultValue) : DdlAction;
internal sealed record ChangeEnumLabel(string Label, string? Before, string? After) : DdlAction;
internal sealed record RenameEnumLabel(string OldLabel, string NewLabel) : DdlAction;
internal sealed record RenameColumn(SqlName Column, SqlName NewName) : DdlAction;
internal sealed record RenameConstraint(SqlName Constraint, SqlName NewName) : DdlAction;
internal sealed record ChangeConstraintEnforcement(SqlName Constraint, bool Enforced) : DdlAction;
internal sealed record ChangeColumnIdentity(SqlName Column, DdlIdentity Identity, DdlExistence Existence) : DdlAction;
internal sealed record ChangeGeneratedExpression(SqlName Column, SqlNode? Generation, DdlExistence Existence) : DdlAction;
internal sealed record ChangeColumnDefinition(SqlName OldName, DdlColumn Column, DdlExistence Existence) : DdlAction;
internal sealed record ChangeTableComment(string? Comment) : DdlAction;
internal sealed record RenameIndex(SqlName OldName, SqlName NewName) : DdlAction;
internal sealed record AlterIndexOn(SqlName Table, SqlName NewName) : DdlAction;
internal sealed record RestartSequence(SqlNode? WithValue) : DdlAction;
internal sealed record ChangeDomainNullability(SqlNullability Nullability) : DdlAction;
internal sealed record RenameConstraintIfExists(SqlName OldName, SqlName NewName) : DdlAction;
internal sealed record DropKey(DdlConstraintKind Kind, SqlName? Name, DdlDependencyMode Dependencies) : DdlAction;
internal sealed record DropObject(SqlName? OnTable, DdlDependencyMode Dependencies, DdlTableScope Scope) : DdlAction;
internal sealed record TruncateTables(ImmutableArray<SqlName> Tables, DdlIdentityRestart Identity,
    DdlDependencyMode Dependencies) : DdlAction
{
    public ImmutableArray<SqlName> Tables { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Tables);
}
internal sealed record CommentOn(DdlTargetKind Target, ImmutableArray<SqlTypeDescriptor> ParameterTypes,
    bool HasValue, string? Comment) : DdlAction
{
    public ImmutableArray<SqlTypeDescriptor> ParameterTypes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(ParameterTypes);
}
internal sealed record Privileges(ImmutableArray<DdlPrivilege> PrivilegeList, DdlTargetKind Target,
    DdlPrincipalKind PrincipalKind, SqlName? Principal, bool WithGrantOption) : DdlAction
{
    public ImmutableArray<DdlPrivilege> PrivilegeList { get; init => field = Frozen.Copy(value); } = Frozen.Copy(PrivilegeList);
}

internal sealed record DdlCommandNode(DdlVerb Verb, DdlObject Object, SqlName? Name, DdlExistence Existence,
    ImmutableArray<DdlAction> Actions, DdlCommandRequirement Requirement) : SqlNode(NodeKind.DdlCommand)
{
    public ImmutableArray<DdlAction> Actions { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Actions);
}
internal sealed record StatementSequenceNode(ImmutableArray<SqlNode> Statements, StatementResultEffect Result,
    StatementTransactionEffect Transaction, StatementPlanKind PlanKind) : SqlNode(NodeKind.StatementSequence)
{
    public ImmutableArray<SqlNode> Statements { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Statements);
}
