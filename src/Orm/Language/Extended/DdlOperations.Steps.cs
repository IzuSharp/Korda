using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>A structural comment value for SQL DDL.</summary>
public readonly struct SqlComment
{
    /// <summary>The exact comment text.</summary>
    public string Text => text ?? throw DdlOperations.Invalid("A comment value must be initialized.");
    private readonly string? text;
    internal SqlComment(string text) => this.text = text ?? throw new ArgumentNullException(nameof(text));
}

/// <summary>The identity of a database index.</summary>
public sealed class SqlIndex
{
    /// <summary>The identifier of this index.</summary>
    public SqlName Name { get; }
    internal SqlIndex(SqlName name) => Name = name ?? throw new ArgumentNullException(nameof(name));
}

/// <summary>An optional constraint name awaiting its concrete constraint kind.</summary>
public sealed class SqlConstraintName
{
    internal SqlName? Name { get; }
    internal SqlConstraintName(SqlName? name) => Name = name is null ? null : DdlOperations.One(name);

    private SqlConstraint Named(SqlConstraint constraint) =>
        Name is null ? constraint : Sql.Constraint(Name, constraint);

    /// <summary>Declares an ordered primary key.</summary>
    public SqlConstraint PrimaryKey(params SqlName[] columns) => Named(Sql.PrimaryKey(columns));
    /// <summary>Declares an ordered unique key.</summary>
    public SqlConstraint Unique(params SqlName[] columns) => Named(Sql.Unique(columns));
    /// <summary>Declares the referencing columns of a foreign key.</summary>
    public SqlConstraint ForeignKey(params SqlName[] columns) => Named(Sql.ForeignKey(columns));
    /// <summary>Declares a check predicate.</summary>
    public SqlConstraint Check(Condition condition) => Named(Sql.Check(condition));
}

public static partial class Sql
{
    /// <summary>Creates a structural comment value.</summary>
    public static SqlComment Comment(string text) => new(text);
    /// <summary>Declares a named index identity.</summary>
    public static SqlIndex Index(SqlName name) => new(name);
    /// <summary>Starts an unnamed constraint.</summary>
    public static SqlConstraintName Constraint() => new(null);
    /// <summary>Starts a named constraint.</summary>
    public static SqlConstraintName Constraint(SqlName name) => new(name);
    /// <summary>Starts a constraint with a single identifier.</summary>
    public static SqlConstraintName Constraint(string name) => Constraint(new SqlName([name]));

    /// <summary>Resolves a supported privilege keyword.</summary>
    public static SqlPrivilege Privilege(string keyword) => keyword?.ToUpperInvariant() switch
    {
        "SELECT" => SqlPrivilege.Select, "INSERT" => SqlPrivilege.Insert, "UPDATE" => SqlPrivilege.Update,
        "DELETE" => SqlPrivilege.Delete, "REFERENCES" => SqlPrivilege.References, "USAGE" => SqlPrivilege.Usage,
        "EXECUTE" => SqlPrivilege.Execute, "ALL" => SqlPrivilege.All, _ => throw DdlOperations.Invalid("Unknown privilege keyword.")
    };

    /// <summary>Truncates one or more declared tables in order.</summary>
    public static DdlBuilder<D.Truncate, D.Table> Truncate(Table first, params Table[] others) =>
        Truncate(others.Prepend(first).Select(DdlOperations.TableName).ToArray());

    /// <summary>Truncates tables named by individual unqualified identifiers.</summary>
    public static DdlBuilder<D.Truncate, D.Table> Truncate(string first, params string[] others) =>
        Truncate(others.Prepend(first).Select(s => new SqlName([s])).ToArray());

    /// <summary>Truncates a declared table.</summary>
    public static DdlBuilder<D.Truncate, D.Table> TruncateTable(Table table) => TruncateTable(DdlOperations.TableName(table)).WithTable([table]);

    /// <summary>Starts AlterTable using a declared table identity.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterTable(Table table) =>
        AlterTable(DdlOperations.TableName(table));

    /// <summary>Starts AlterTableIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterTableIfExists(Table table) =>
        AlterTableIfExists(DdlOperations.TableName(table));

    /// <summary>Starts CreateTable using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTable(Table table) =>
        CreateTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateTableIfNotExists using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTableIfNotExists(Table table) =>
        CreateTableIfNotExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateTemporaryTable using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTemporaryTable(Table table) =>
        CreateTemporaryTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateTemporaryTableIfNotExists using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTemporaryTableIfNotExists(Table table) =>
        CreateTemporaryTableIfNotExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateLocalTemporaryTable using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateLocalTemporaryTable(Table table) =>
        CreateLocalTemporaryTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateLocalTemporaryTableIfNotExists using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateLocalTemporaryTableIfNotExists(Table table) =>
        CreateLocalTemporaryTableIfNotExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateGlobalTemporaryTable using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateGlobalTemporaryTable(Table table) =>
        CreateGlobalTemporaryTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateGlobalTemporaryTableIfNotExists using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateGlobalTemporaryTableIfNotExists(Table table) =>
        CreateGlobalTemporaryTableIfNotExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropTable using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTable(Table table) =>
        DropTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropTableIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTableIfExists(Table table) =>
        DropTableIfExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropTemporaryTable using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTemporaryTable(Table table) =>
        DropTemporaryTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropTemporaryTableIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTemporaryTableIfExists(Table table) =>
        DropTemporaryTableIfExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropLocalTemporaryTable using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropLocalTemporaryTable(Table table) =>
        DropLocalTemporaryTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropLocalTemporaryTableIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropLocalTemporaryTableIfExists(Table table) =>
        DropLocalTemporaryTableIfExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropGlobalTemporaryTable using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropGlobalTemporaryTable(Table table) =>
        DropGlobalTemporaryTable(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts DropGlobalTemporaryTableIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropGlobalTemporaryTableIfExists(Table table) =>
        DropGlobalTemporaryTableIfExists(DdlOperations.TableName(table)).WithTable(table);

    /// <summary>Starts CreateView using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(Table table, params IField[] output) =>
        CreateView(DdlOperations.TableName(table)).WithView(table).WithFields(output.Select(field => new SqlViewField(field)));

    /// <summary>Starts CreateViewIfNotExists using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(Table table, params IField[] output) =>
        CreateViewIfNotExists(DdlOperations.TableName(table)).WithView(table).WithFields(output.Select(field => new SqlViewField(field)));

    /// <summary>Starts AlterView using a declared table identity.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterView(Table table) =>
        AlterView(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts AlterViewIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterViewIfExists(Table table) =>
        AlterViewIfExists(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts DropView using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.View> DropView(Table table) =>
        DropView(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts DropViewIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.View> DropViewIfExists(Table table) =>
        DropViewIfExists(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts CreateMaterializedView using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(Table table, params IField[] output) =>
        CreateMaterializedView(DdlOperations.TableName(table)).WithView(table).WithFields(output.Select(field => new SqlViewField(field)));

    /// <summary>Starts CreateMaterializedViewIfNotExists using a declared table identity.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(Table table, params IField[] output) =>
        CreateMaterializedViewIfNotExists(DdlOperations.TableName(table)).WithView(table).WithFields(output.Select(field => new SqlViewField(field)));

    /// <summary>Starts AlterMaterializedView using a declared table identity.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> AlterMaterializedView(Table table) =>
        AlterMaterializedView(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts AlterMaterializedViewIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> AlterMaterializedViewIfExists(Table table) =>
        AlterMaterializedViewIfExists(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts DropMaterializedView using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> DropMaterializedView(Table table) =>
        DropMaterializedView(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts DropMaterializedViewIfExists using a declared table identity.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> DropMaterializedViewIfExists(Table table) =>
        DropMaterializedViewIfExists(DdlOperations.TableName(table)).WithView(table);

    /// <summary>Starts CreateIndex using a declared index identity.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndex(SqlIndex index) => CreateIndex(index.Name);

    /// <summary>Starts CreateUniqueIndex using a declared index identity.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndex(SqlIndex index) => CreateUniqueIndex(index.Name);

    /// <summary>Starts CreateIndexIfNotExists using a declared index identity.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndexIfNotExists(SqlIndex index) => CreateIndexIfNotExists(index.Name);

    /// <summary>Starts CreateUniqueIndexIfNotExists using a declared index identity.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndexIfNotExists(SqlIndex index) => CreateUniqueIndexIfNotExists(index.Name);

    /// <summary>Starts AlterIndex using a declared index identity.</summary>
    public static DdlBuilder<D.Alter, D.Index> AlterIndex(SqlIndex index) => AlterIndex(index.Name);

    /// <summary>Starts AlterIndexIfExists using a declared index identity.</summary>
    public static DdlBuilder<D.Alter, D.Index> AlterIndexIfExists(SqlIndex index) => AlterIndexIfExists(index.Name);

    /// <summary>Starts DropIndex using a declared index identity.</summary>
    public static DdlBuilder<D.Drop, D.Index> DropIndex(SqlIndex index) => DropIndex(index.Name);

    /// <summary>Starts DropIndexIfExists using a declared index identity.</summary>
    public static DdlBuilder<D.Drop, D.Index> DropIndexIfExists(SqlIndex index) => DropIndexIfExists(index.Name);

    /// <summary>Starts a conditional unnamed index declaration.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndexIfNotExists() =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, null, DdlExistence.IfNotExists, unique: false);

    /// <summary>Starts a conditional unnamed index declaration.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndexIfNotExists() =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, null, DdlExistence.IfNotExists, unique: true);
}

public static partial class DdlOperations
{
    internal static SqlName TableName(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Require(table.Node.Alias is null, "A physical DDL target cannot have an alias.");
        return table.Node.Name;
    }

    internal static ColumnNode ColumnNodeOf(IField field) => field is IFieldPayload { Node: ColumnNode c } ? c
        : throw Invalid("A declared column is required here.");

    /// <summary>Defines enum labels from an ordered, nonempty set of typed text expressions.</summary>
    public static DdlBuilder<D.Create, D.Type> AsEnum(this DdlBuilder<D.Create, D.Type> b, Field<string> first, params Field<string>[] rest) =>
        b.AsEnum(rest.Prepend(first));

    /// <summary>Freezes the enum label expressions in enumeration order.</summary>
    public static DdlBuilder<D.Create, D.Type> AsEnum(this DdlBuilder<D.Create, D.Type> b, IEnumerable<Field<string>> labels)
    {
        Require(b.Node.Actions.IsEmpty, "A type representation was already selected.");
        var nodes = ImmutableArray.CreateBuilder<SqlNode>();
        var captures = b.Captured;
        foreach (var label in labels)
        {
            nodes.Add(EnumLabel(label));
            captures = ParameterValues.MergeCaptured(captures, label.Captured);
        }
        return new(b.Node with { Actions = [new DefineEnumExpressions(nodes.ToImmutable())] }, captures, sourceDeclaration: b.SourceDeclaration);
    }

    private static SqlNode EnumLabel(Field<string> label)
    {
        ArgumentNullException.ThrowIfNull(label);
        Require(label.TypeDescriptor.Id.Value == "text", "An enum label requires a text expression.");
        return label.Node;
    }

    /// <summary>Adds an enum label using a typed text expression.</summary>
    public static DdlBuilder<D.Alter, D.Type> AddValue(this DdlBuilder<D.Alter, D.Type> b, Field<string> value) =>
        AlterAction(b, new AddEnumExpression(EnumLabel(value)), value.Captured);

    /// <summary>Selects an enum label expression for renaming.</summary>
    public static DdlBuilder<D.Alter, D.Type> RenameValue(this DdlBuilder<D.Alter, D.Type> b, Field<string> label) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameEnumValue, null, null, DdlExistence.Default)
            { LabelExpression = EnumLabel(label) }, label.Captured);

    /// <summary>Completes a rename using a typed text expression.</summary>
    public static DdlBuilder<D.Alter, D.Type> To(this DdlBuilder<D.Alter, D.Type> b, Field<string> label)
    {
        var pending = State<PendingDdlSelection>(b.Node);
        Require(pending.Selection == DdlSelection.RenameEnumValue, "A label rename must precede To.");
        var oldLabel = pending.LabelExpression ?? SqlSemanticBuilder.Literal(new TypedLiteral.TextValue(pending.Label!), SqlTypes.Text.Descriptor);
        return With(b, new RenameEnumExpression(oldLabel, EnumLabel(label)), label.Captured);
    }

    /// <summary>Sets an index target and its ordered unqualified column identifiers.</summary>
    public static DdlBuilder<D.Create, D.Index> On(this DdlBuilder<D.Create, D.Index> b, SqlName table, params SqlName[] columns)
    {
        var named = Names(columns);
        var index = State<DefineIndex>(b.Node);
        Require(index.Table is null && !named.IsEmpty, "An index requires one target and nonempty keys.");
        var source = Table.Define(table);
        return With(b, index with { Table = source.Node.Name, SourceTable = source.Node, TargetRelation = source.Id, NamedKeys = named });
    }

    /// <summary>Sets an index target and keys named as single identifiers.</summary>
    public static DdlBuilder<D.Create, D.Index> On(this DdlBuilder<D.Create, D.Index> b, string table, params string[] keys) =>
        b.On(new SqlName([table]), keys.Select(k => new SqlName([k])).ToArray());

    /// <summary>Appends unqualified INCLUDE column names to an index.</summary>
    public static DdlBuilder<D.Create, D.Index> Include(this DdlBuilder<D.Create, D.Index> b, params SqlName[] columns)
    {
        var index = State<DefineIndex>(b.Node);
        Require(index.Table is not null, "INCLUDE requires an index target.");
        return With(b, index with { Include = index.Include.AddRange(Names(columns)),
            IncludeFields = index.IncludeFields.AddRange(Enumerable.Repeat<ColumnNode?>(null, columns.Length)) });
    }

    /// <summary>Appends ordered, mixed column and constraint elements to CREATE TABLE.</summary>
    public static DdlBuilder<D.Create, D.Table> TableElements(this DdlBuilder<D.Create, D.Table> b, params SqlTableElement[] elements)
    {
        var t = State<DefineTable>(b.Node);
        var rows = t.Elements.ToBuilder();
        var captures = b.Captured;
        foreach (var element in elements)
        {
            ArgumentNullException.ThrowIfNull(element);
            if (element is SqlConstraint constraint) CompletedConstraint(constraint);
            rows.Add(element.Definition);
            captures = ParameterValues.MergeCaptured(captures, element.Captured);
        }
        return new(b.Node with { Actions = [t with { Elements = rows.ToImmutable() }] }, captures, sourceDeclaration: b.SourceDeclaration);
    }

    /// <summary>Drops a column by its identifier.</summary>
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, SqlName name) => b.DropColumn(name);

    /// <summary>Drops the identified column when present.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName name) => b.DropColumnIfExists(name);

    /// <summary>Qualifies a routine comment target by its parameter descriptors.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> Parameters(this DdlBuilder<D.Comment, D.CommentTarget> b, params SqlTypeDescriptor[] parameters)
    {
        var c = State<CommentOn>(b.Node);
        Require(c.Target is DdlTargetKind.Function or DdlTargetKind.Procedure && !c.HasValue && !c.ParametersSpecified &&
            parameters.All(p => p is not null), "A routine signature must precede a comment and be set once.");
        return With(b, c with { ParameterTypes = [.. parameters], ParametersSpecified = true });
    }

    /// <summary>Selects the foreign key's ON UPDATE NoAction action.</summary>
    public static SqlConstraint OnUpdateNoAction(this SqlConstraint key) => key.OnUpdate(ReferentialAction.NoAction);

    /// <summary>Selects the foreign key's ON DELETE NoAction action.</summary>
    public static SqlConstraint OnDeleteNoAction(this SqlConstraint key) => key.OnDelete(ReferentialAction.NoAction);

    /// <summary>Selects the foreign key's ON UPDATE Restrict action.</summary>
    public static SqlConstraint OnUpdateRestrict(this SqlConstraint key) => key.OnUpdate(ReferentialAction.Restrict);

    /// <summary>Selects the foreign key's ON DELETE Restrict action.</summary>
    public static SqlConstraint OnDeleteRestrict(this SqlConstraint key) => key.OnDelete(ReferentialAction.Restrict);

    /// <summary>Selects the foreign key's ON UPDATE Cascade action.</summary>
    public static SqlConstraint OnUpdateCascade(this SqlConstraint key) => key.OnUpdate(ReferentialAction.Cascade);

    /// <summary>Selects the foreign key's ON DELETE Cascade action.</summary>
    public static SqlConstraint OnDeleteCascade(this SqlConstraint key) => key.OnDelete(ReferentialAction.Cascade);

    /// <summary>Selects the foreign key's ON UPDATE SetNull action.</summary>
    public static SqlConstraint OnUpdateSetNull(this SqlConstraint key) => key.OnUpdate(ReferentialAction.SetNull);

    /// <summary>Selects the foreign key's ON DELETE SetNull action.</summary>
    public static SqlConstraint OnDeleteSetNull(this SqlConstraint key) => key.OnDelete(ReferentialAction.SetNull);

    /// <summary>Selects the foreign key's ON UPDATE SetDefault action.</summary>
    public static SqlConstraint OnUpdateSetDefault(this SqlConstraint key) => key.OnUpdate(ReferentialAction.SetDefault);

    /// <summary>Selects the foreign key's ON DELETE SetDefault action.</summary>
    public static SqlConstraint OnDeleteSetDefault(this SqlConstraint key) => key.OnDelete(ReferentialAction.SetDefault);

    /// <summary>Adds a column identified by a single string segment.</summary>
    public static DdlBuilder<D.Create, D.Table> Column<T>(this DdlBuilder<D.Create, D.Table> b, string name, SqlType<T> type) =>
        b.Column(new SqlName([name]), type);

    /// <summary>Uses the source field's SQL column name, type and nullability.</summary>
    public static DdlBuilder<D.Create, D.Table> Column<T>(this DdlBuilder<D.Create, D.Table> b, Field<T> column) =>
        b.Column(ColumnNodeOf(column).Name, column.Type);

    /// <summary>Appends output names to CTAS in declaration order.</summary>
    public static DdlBuilder<D.Create, D.Table> Columns(this DdlBuilder<D.Create, D.Table> b, string first, params string[] others) =>
        b.Columns(others.Prepend(first).Select(s => new SqlName([s])).ToArray());

    /// <summary>Appends a single domain constraint.</summary>
    public static DdlBuilder<D.Create, D.Domain> Constraint(this DdlBuilder<D.Create, D.Domain> b, SqlConstraint constraint) =>
        b.Constraints(constraint);

    /// <summary>Sets an explicit table comment value.</summary>
    public static DdlBuilder<D.Create, D.Table> Comment(this DdlBuilder<D.Create, D.Table> b, SqlComment comment) =>
        b.Comment(comment.Text);

    /// <summary>Sets an explicit comment on a table, view, routine or other SQL object.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> Is(this DdlBuilder<D.Comment, D.CommentTarget> b, SqlComment comment) =>
        b.Is(comment.Text);

    /// <summary>Explicitly removes a comment.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> Remove(this DdlBuilder<D.Comment, D.CommentTarget> b) =>
        b.Is((string?)null);

    /// <summary>Sets the underlying type's owning column.</summary>
    public static DdlBuilder<D.Create, D.Sequence> OwnedBy(this DdlBuilder<D.Create, D.Sequence> b, SqlName owner) =>
        Sequence(b, s => s.Owner is null ? s with { Owner = owner ?? throw new ArgumentNullException(nameof(owner)) }
            : throw Invalid("The sequence owner was already set."));

    /// <summary>Declares a schema authorization identity.</summary>
    public static DdlBuilder<D.Create, D.Schema> Authorization(this DdlBuilder<D.Create, D.Schema> b, SqlName authorization)
    {
        var ns = State<DefineNamespace>(b.Node);
        Require(ns.Authorization is null, "Authorization was already set.");
        return With(b, ns with { Authorization = authorization ?? throw new ArgumentNullException(nameof(authorization)) });
    }

    /// <summary>Declares a sequence restart expression.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> RestartWith(this DdlBuilder<D.Alter, D.Sequence> b, Field<long> value) =>
        b.RestartWith<long>(value);

    /// <summary>Sets the initial data mode of a materialized view.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> WithData(this DdlBuilder<D.Create, D.MaterializedView> b) => SetViewData(b, DdlDataMode.WithData);

    /// <summary>Requests a materialized view without querying existing rows.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> WithNoData(this DdlBuilder<D.Create, D.MaterializedView> b) => SetViewData(b, DdlDataMode.WithNoData);

    private static DdlBuilder<D.Create, D.MaterializedView> SetViewData(DdlBuilder<D.Create, D.MaterializedView> b, DdlDataMode mode)
    {
        var v = State<DefineView>(b.Node);
        Require(v.As is not null && v.Data == DdlDataMode.Default, "Select the view body before its data mode.");
        return With(b, v with { Data = mode });
    }

    /// <summary>Selects the old and new column names for a CHANGE definition.</summary>
    public static DdlBuilder<D.Alter, D.Table> Change(this DdlBuilder<D.Alter, D.Table> b, SqlName oldName, SqlName newName) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.ChangeColumn, One(oldName), null, DdlExistence.Default)
            { ReplacementName = One(newName) });

    /// <summary>Selects the old and new column names for a CHANGE definition.</summary>
    public static DdlBuilder<D.Alter, D.Table> ChangeIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName oldName, SqlName newName) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.ChangeColumn, One(oldName), null, DdlExistence.IfExists)
            { ReplacementName = One(newName) });

    /// <summary>Selects the old and new column names for a CHANGE definition.</summary>
    public static DdlBuilder<D.Alter, D.Table> ChangeColumn(this DdlBuilder<D.Alter, D.Table> b, SqlName oldName, SqlName newName) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.ChangeColumn, One(oldName), null, DdlExistence.Default)
            { ReplacementName = One(newName) });

    /// <summary>Selects the old and new column names for a CHANGE definition.</summary>
    public static DdlBuilder<D.Alter, D.Table> ChangeColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName oldName, SqlName newName) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.ChangeColumn, One(oldName), null, DdlExistence.IfExists)
            { ReplacementName = One(newName) });

    /// <summary>Selects a typed column for alteration and retains the type of its default.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterColumn<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field)
    {
        var column = ColumnNodeOf(field);
        return AlterAction(b, new PendingDdlSelection(DdlSelection.AlterColumn, column.Name, null, DdlExistence.Default) { SelectedType = field.TypeDescriptor });
    }

    /// <summary>Selects a typed column for alteration and retains the type of its default.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterColumnIfExists<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field)
    {
        var column = ColumnNodeOf(field);
        return AlterAction(b, new PendingDdlSelection(DdlSelection.AlterColumn, column.Name, null, DdlExistence.IfExists) { SelectedType = field.TypeDescriptor });
    }

    /// <summary>Selects a column for alteration.</summary>
    public static DdlBuilder<D.Alter, D.Table> Alter(this DdlBuilder<D.Alter, D.Table> b, SqlName name) => b.AlterColumn(name);

    /// <summary>Selects a typed column for alteration and retains the type of its default.</summary>
    public static DdlBuilder<D.Alter, D.Table> Alter<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field)
    {
        var column = ColumnNodeOf(field);
        return AlterAction(b, new PendingDdlSelection(DdlSelection.AlterColumn, column.Name, null, DdlExistence.Default) { SelectedType = field.TypeDescriptor });
    }

    /// <summary>Selects a column for alteration.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName name) => b.AlterColumnIfExists(name);

    /// <summary>Selects a typed column for alteration and retains the type of its default.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterIfExists<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field)
    {
        var column = ColumnNodeOf(field);
        return AlterAction(b, new PendingDdlSelection(DdlSelection.AlterColumn, column.Name, null, DdlExistence.IfExists) { SelectedType = field.TypeDescriptor });
    }

    /// <summary>Adds a column with the supplied name and typed descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add<T>(this DdlBuilder<D.Alter, D.Table> b, string name, SqlType<T> type) =>
        b.AddColumn(new SqlName([name]), type);

    /// <summary>Adds a column with the supplied name and typed descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumn<T>(this DdlBuilder<D.Alter, D.Table> b, string name, SqlType<T> type) =>
        b.AddColumn(new SqlName([name]), type);

    /// <summary>Adds a column with the supplied name and typed descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumnIfNotExists<T>(this DdlBuilder<D.Alter, D.Table> b, string name, SqlType<T> type) =>
        b.AddColumnIfNotExists(new SqlName([name]), type);

    /// <summary>Adds a column with the supplied name and typed descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddIfNotExists<T>(this DdlBuilder<D.Alter, D.Table> b, string name, SqlType<T> type) =>
        b.AddColumnIfNotExists(new SqlName([name]), type);

    /// <summary>Uses an explicitly typed structural literal for the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetDefault<T>(this DdlBuilder<D.Alter, D.Table> b, T value, SqlType<T> type) =>
        b.SetDefault(new Field<T>(type, SqlSemanticBuilder.Literal(LiteralValue.Create(value, type), type.Descriptor), ParameterValues.Empty));

    /// <summary>Uses an explicitly typed structural literal for the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> DefaultValue<T>(this DdlBuilder<D.Alter, D.Table> b, T value, SqlType<T> type) =>
        b.SetDefault(new Field<T>(type, SqlSemanticBuilder.Literal(LiteralValue.Create(value, type), type.Descriptor), ParameterValues.Empty));

    /// <summary>Sets a typed default expression on the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> DefaultValue<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> value) => b.SetDefault(value);

    /// <summary>Uses an explicitly typed structural literal for the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> Default<T>(this DdlBuilder<D.Alter, D.Table> b, T value, SqlType<T> type) =>
        b.SetDefault(new Field<T>(type, SqlSemanticBuilder.Literal(LiteralValue.Create(value, type), type.Descriptor), ParameterValues.Empty));

    /// <summary>Sets a typed default expression on the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> Default<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> value) => b.SetDefault(value);

    /// <summary>Uses an explicitly typed structural literal for the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetGeneratedAlwaysAs<T>(this DdlBuilder<D.Alter, D.Table> b, T value, SqlType<T> type) =>
        b.SetGeneratedAlwaysAs(new Field<T>(type, SqlSemanticBuilder.Literal(LiteralValue.Create(value, type), type.Descriptor), ParameterValues.Empty));
}
