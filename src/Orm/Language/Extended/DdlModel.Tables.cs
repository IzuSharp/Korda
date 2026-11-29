using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>The scope explicitly declared for a temporary table.</summary>
public enum SqlTableScope
{
    /// <summary>A temporary table.</summary>
    Temporary,
    /// <summary>A global temporary table.</summary>
    GlobalTemporary,
    /// <summary>A local temporary table.</summary>
    LocalTemporary
}

/// <summary>The explicit data population choice for CREATE TABLE AS.</summary>
public enum SqlTableData
{
    /// <summary>Populate the table with the query results.</summary>
    WithData,
    /// <summary>Create the table without populating it.</summary>
    WithNoData
}

/// <summary>The explicit identity action for TRUNCATE.</summary>
public enum SqlIdentityRestart
{
    /// <summary>Restart the owned identity generators.</summary>
    Restart,
    /// <summary>Continue using their existing state.</summary>
    Continue
}

/// <summary>A name-only output column of CREATE TABLE AS.</summary>
public sealed class SqlTableOutput : SqlTableElement
{
    /// <summary>The unqualified output name.</summary>
    public SqlName Name { get; }
    /// <summary>Declares a named output of the table query.</summary>
    public SqlTableOutput(SqlName name) => Name = DdlOperations.One(name);
    internal override TableElement Definition => new TableOutputName(Name);
    internal override ParameterValues Captured => ParameterValues.Empty;
}

/// <summary>An inline index in an ordered table element list.</summary>
public sealed class SqlInlineIndex : SqlTableElement
{
    /// <summary>The declared index and its ordered keys and includes.</summary>
    public DdlBuilder<D.Create, D.Index> Index { get; }
    /// <summary>Declares an inline index using its complete index builder.</summary>
    public SqlInlineIndex(DdlBuilder<D.Create, D.Index> index)
    {
        ArgumentNullException.ThrowIfNull(index);
        _ = index.ToCommand();
        Index = index;
    }
    internal override TableElement Definition => new TableIndexElement(Index.Node.Name, (DefineIndex)Index.Node.Actions[0]);
    internal override ParameterValues Captured => Index.Captured;
}

public static partial class DdlModel
{
    internal sealed record RelationSource(ImmutableArray<Table> Tables, ViewSource? View = null) : IDdlSourceDeclaration;

    private static Table RelationTarget<V, O>(DdlBuilder<V, O> b) =>
        b.SourceDeclaration is RelationSource { Tables: [var table] } ? table : Table.Define(b.Node.Name!);

    private static DdlBuilder<V, O> RelationTarget<V, O>(DdlBuilder<V, O> b, Table table)
    {
        var name = DdlOperations.TableName(table);
        var revised = Target(b, name);
        var view = IsView(b.Node) ? ViewState(b) with { Active = revised.Node.Actions.SingleOrDefault() } : null;
        return new(revised.Node, b.Captured, b.ViewOutputName, new RelationSource([table], view));
    }

    /// <summary>Gets the target table with its original schema declaration.</summary>
    public static Table GetTable(this DdlBuilder<D.Create, D.Table> b) => RelationTarget(b);

    /// <summary>Replaces the table being created.</summary>
    public static DdlBuilder<D.Create, D.Table> WithTable(this DdlBuilder<D.Create, D.Table> b, Table table) => RelationTarget(b, table);

    /// <summary>Gets the target table of a DROP declaration.</summary>
    public static Table GetTable(this DdlBuilder<D.Drop, D.Table> b) => RelationTarget(b);

    /// <summary>Replaces the table being dropped.</summary>
    public static DdlBuilder<D.Drop, D.Table> WithTable(this DdlBuilder<D.Drop, D.Table> b, Table table) => RelationTarget(b, table);

    private static DefineTable TableState(DdlBuilder<D.Create, D.Table> b) => (DefineTable)b.Node.Actions[0];

    private static IEnumerable<SqlNode> ElementInputs(TableElement element) => element switch
    {
        TableColumnElement c => new[] { c.Column.Default, c.Column.GeneratedExpression }.OfType<SqlNode>(),
        TableConstraintElement c => new[] { c.Constraint.Check }.OfType<SqlNode>(),
        TableIndexElement i => i.Definition.Keys.Select(k => k.Expression).Append(i.Definition.Predicate).OfType<SqlNode>(),
        _ => []
    };

    private static DdlBuilder<D.Create, D.Table> TableCopy(DdlBuilder<D.Create, D.Table> b, DefineTable t, ParameterValues? source = null)
    {
        var nodes = t.Elements.SelectMany(ElementInputs).Append(t.As).Append(t.Storage?.Fragment).OfType<SqlNode>();
        return new(b.Node with { Actions = [t] }, ModelCaptures.From(source ?? b.Captured, nodes), sourceDeclaration: b.SourceDeclaration);
    }

    private static SqlTableScope? Scope(DdlTableScope scope) => scope switch
    {
        DdlTableScope.Persistent => null, DdlTableScope.Temporary => SqlTableScope.Temporary,
        DdlTableScope.GlobalTemporary => SqlTableScope.GlobalTemporary, DdlTableScope.LocalTemporary => SqlTableScope.LocalTemporary,
        _ => throw DdlOperations.Invalid("Unknown temporary table scope.")
    };

    private static DdlTableScope Scope(SqlTableScope? scope) => scope switch
    {
        null => DdlTableScope.Persistent, SqlTableScope.Temporary => DdlTableScope.Temporary,
        SqlTableScope.GlobalTemporary => DdlTableScope.GlobalTemporary, SqlTableScope.LocalTemporary => DdlTableScope.LocalTemporary,
        _ => throw DdlOperations.Invalid("Unknown temporary table scope.")
    };

    /// <summary>Gets the scope of a temporary table or null for a persistent table.</summary>
    public static SqlTableScope? GetTableScope(this DdlBuilder<D.Create, D.Table> b) => Scope(TableState(b).Scope);
    /// <summary>Replaces or clears the temporary scope.</summary>
    public static DdlBuilder<D.Create, D.Table> WithTableScope(this DdlBuilder<D.Create, D.Table> b, SqlTableScope? scope) =>
        TableCopy(b, TableState(b) with { Scope = Scope(scope) });
    /// <summary>Gets the temporary flag.</summary>
    public static bool GetTemporary(this DdlBuilder<D.Create, D.Table> b) => b.GetTableScope() is not null;
    /// <summary>Selects the source's generic temporary or persistent scope.</summary>
    public static DdlBuilder<D.Create, D.Table> WithTemporary(this DdlBuilder<D.Create, D.Table> b, bool enabled) =>
        b.WithTableScope(enabled ? SqlTableScope.Temporary : null);

    /// <summary>Gets the temporary scope used by DROP TABLE.</summary>
    public static SqlTableScope? GetTableScope(this DdlBuilder<D.Drop, D.Table> b) => Scope(((DropObject)b.Node.Actions[0]).Scope);
    /// <summary>Replaces the DROP table's temporary scope.</summary>
    public static DdlBuilder<D.Drop, D.Table> WithTableScope(this DdlBuilder<D.Drop, D.Table> b, SqlTableScope? scope) =>
        Copy(b, b.Node with { Actions = [((DropObject)b.Node.Actions[0]) with { Scope = Scope(scope) }] });
    /// <summary>Gets the DROP table's temporary flag.</summary>
    public static bool GetTemporary(this DdlBuilder<D.Drop, D.Table> b) => b.GetTableScope() is not null;
    /// <summary>Selects the generic temporary or persistent DROP target.</summary>
    public static DdlBuilder<D.Drop, D.Table> WithTemporary(this DdlBuilder<D.Drop, D.Table> b, bool enabled) =>
        b.WithTableScope(enabled ? SqlTableScope.Temporary : null);

    /// <summary>Gets the table-definition comment.</summary>
    public static SqlComment? GetComment(this DdlBuilder<D.Create, D.Table> b) => TableState(b).Comment is { } text ? Sql.Comment(text) : null;
    /// <summary>Replaces or clears the table-definition comment.</summary>
    public static DdlBuilder<D.Create, D.Table> WithComment(this DdlBuilder<D.Create, D.Table> b, SqlComment? comment) =>
        TableCopy(b, TableState(b) with { Comment = comment?.Text });

    /// <summary>Gets the data population choice of a CREATE TABLE AS.</summary>
    public static SqlTableData? GetWithData(this DdlBuilder<D.Create, D.Table> b) => TableState(b).Data switch
    {
        DdlDataMode.WithData => SqlTableData.WithData, DdlDataMode.WithNoData => SqlTableData.WithNoData, _ => null
    };
    /// <summary>Replaces the CTAS data population choice.</summary>
    public static DdlBuilder<D.Create, D.Table> WithDataMode(this DdlBuilder<D.Create, D.Table> b, SqlTableData? value) =>
        TableCopy(b, TableState(b) with { Data = value switch { SqlTableData.WithData => DdlDataMode.WithData,
            SqlTableData.WithNoData => DdlDataMode.WithNoData, null => DdlDataMode.Default, _ => throw DdlOperations.Invalid("Unknown CTAS data mode.") } });

    /// <summary>Gets the table's explicit ON COMMIT action.</summary>
    public static SqlTableCommitAction? GetOnCommit(this DdlBuilder<D.Create, D.Table> b) => TableState(b).OnCommit switch
    {
        DdlCommitMode.DeleteRows => SqlTableCommitAction.DeleteRows, DdlCommitMode.PreserveRows => SqlTableCommitAction.PreserveRows,
        DdlCommitMode.Drop => SqlTableCommitAction.Drop, _ => null
    };
    /// <summary>Replaces or clears the ON COMMIT action.</summary>
    public static DdlBuilder<D.Create, D.Table> WithOnCommit(this DdlBuilder<D.Create, D.Table> b, SqlTableCommitAction? action) =>
        TableCopy(b, TableState(b) with { OnCommit = action switch { SqlTableCommitAction.DeleteRows => DdlCommitMode.DeleteRows,
            SqlTableCommitAction.PreserveRows => DdlCommitMode.PreserveRows, SqlTableCommitAction.Drop => DdlCommitMode.Drop,
            null => DdlCommitMode.Default, _ => throw DdlOperations.Invalid("Unknown table commit action.") } });

    /// <summary>Gets the optional SELECT body, preserving its projected types and query captures.</summary>
    public static SqlQueryOperand? GetSelect(this DdlBuilder<D.Create, D.Table> b) => TableState(b).As is { } query ? new(query, b.Captured) : null;
    /// <summary>Replaces the CTAS body and result projection.</summary>
    public static DdlBuilder<D.Create, D.Table> WithSelect<T>(this DdlBuilder<D.Create, D.Table> b, Query<T>? query) =>
        TableCopy(b, TableState(b) with { As = query?.Node, SourceShape = query?.Projection.Shape },
            query is null ? b.Captured : ParameterValues.MergeCaptured(b.Captured, query.Captured));

    /// <summary>Gets only the declared storage suffix and its typed children.</summary>
    public static SqlFragment? GetStorage(this DdlBuilder<D.Create, D.Table> b) => TableState(b).Storage is { } storage
        ? new SqlFragment(storage.Fragment, ModelCaptures.From(b.Captured, [storage.Fragment])) : null;

    /// <summary>Replaces the checked storage suffix, dropping captures unique to the old value.</summary>
    public static DdlBuilder<D.Create, D.Table> WithStorage(this DdlBuilder<D.Create, D.Table> b, SqlFragment? storage) =>
        TableCopy(b, TableState(b) with { Storage = storage?.TableStorage() },
            storage is null ? b.Captured : ParameterValues.MergeCaptured(b.Captured, storage.StorageCaptures));

    /// <summary>Gets the ordered typed column, constraint, inline-index and CTAS output declarations.</summary>
    public static ImmutableArray<SqlTableElement> GetTableElements(this DdlBuilder<D.Create, D.Table> b)
    {
        var result = ImmutableArray.CreateBuilder<SqlTableElement>();
        foreach (var item in TableState(b).Elements)
        {
            var captured = ModelCaptures.From(b.Captured, ElementInputs(item));
            result.Add(item switch
            {
                TableColumnElement c => new SqlColumnDefinition(c.Column, captured),
                TableConstraintElement c => new SqlConstraint(c.Constraint, captured),
                TableOutputName output => new SqlTableOutput(output.Name),
                TableIndexElement i => new SqlInlineIndex(new(Sql.CreateIndex().Node with { Name = i.Name, Actions = [i.Definition] }, captured)),
                _ => throw DdlOperations.Invalid("Unknown table element.")
            });
        }
        return result.ToImmutable();
    }

    /// <summary>Replaces all table elements in declaration order.</summary>
    public static DdlBuilder<D.Create, D.Table> WithTableElements(this DdlBuilder<D.Create, D.Table> b, IEnumerable<SqlTableElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        return TableCopy(b, TableState(b) with { Elements = [] }).TableElements(elements.ToArray());
    }

    /// <summary>Gets the ordered physical tables targeted by TRUNCATE.</summary>
    public static ImmutableArray<Table> GetTable(this DdlBuilder<D.Truncate, D.Table> b) => b.SourceDeclaration is RelationSource r
        ? r.Tables : [.. ((TruncateTables)b.Node.Actions[0]).Tables.Select(n => Table.Define(n))];

    /// <summary>Replaces all TRUNCATE targets with the supplied physical tables.</summary>
    public static DdlBuilder<D.Truncate, D.Table> WithTable(this DdlBuilder<D.Truncate, D.Table> b, IEnumerable<Table> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var ordered = tables.ToImmutableArray();
        if (ordered.IsEmpty) throw DdlOperations.Invalid("TRUNCATE requires at least one table.");
        var names = ordered.Select(DdlOperations.TableName).ToImmutableArray();
        return new(b.Node with { Name = names[0], Actions = [((TruncateTables)b.Node.Actions[0]) with { Tables = names }] },
            b.Captured, sourceDeclaration: new RelationSource(ordered));
    }

    /// <summary>Gets the explicit identity restart choice.</summary>
    public static SqlIdentityRestart? GetRestartIdentity(this DdlBuilder<D.Truncate, D.Table> b) =>
        ((TruncateTables)b.Node.Actions[0]).Identity switch { DdlIdentityRestart.Restart => SqlIdentityRestart.Restart,
            DdlIdentityRestart.Continue => SqlIdentityRestart.Continue, _ => null };
    /// <summary>Replaces or clears the identity restart choice.</summary>
    public static DdlBuilder<D.Truncate, D.Table> WithRestartIdentity(this DdlBuilder<D.Truncate, D.Table> b, SqlIdentityRestart? mode) =>
        Copy(b, b.Node with { Actions = [((TruncateTables)b.Node.Actions[0]) with { Identity = mode switch
            { SqlIdentityRestart.Restart => DdlIdentityRestart.Restart, SqlIdentityRestart.Continue => DdlIdentityRestart.Continue,
                null => DdlIdentityRestart.Default, _ => throw DdlOperations.Invalid("Unknown identity restart option.") } }] });
    /// <summary>Gets the dependency choice of TRUNCATE.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Truncate, D.Table> b) => (SqlDependencyMode)((TruncateTables)b.Node.Actions[0]).Dependencies;
    /// <summary>Replaces the dependency choice of TRUNCATE.</summary>
    public static DdlBuilder<D.Truncate, D.Table> WithCascade(this DdlBuilder<D.Truncate, D.Table> b, SqlDependencyMode mode) =>
        Enum.IsDefined(mode) ? Copy(b, b.Node with { Actions = [((TruncateTables)b.Node.Actions[0]) with { Dependencies = (DdlDependencyMode)mode }] }) :
            throw DdlOperations.Invalid("Unknown TRUNCATE dependency choice.");
}
