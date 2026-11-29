using D = Korda.Orm.Ddl;

namespace Korda.Orm;

// jOOQ 3.21.10 DefaultDSLContext, CreateViewWithFieldNameFunctionImpl and Tools.map
// freeze each zero-based callback result when AS receives its SELECT projection.
public static partial class Sql
{
    internal static SqlName ViewFieldName(IField field) => field is IFieldPayload payload
        ? payload.Node switch
        {
            AliasNode alias => new SqlName([alias.Alias]),
            ColumnNode column => column.Name,
            _ => throw DdlOperations.Invalid("A named view field needs a column name or explicit alias.")
        } : throw DdlOperations.Invalid("A named view field must be a SQL field.");

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(SqlName view, Func<IField, SqlName> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateView(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(SqlName view, Func<IField, int, SqlName> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateView(view);
        return new(start.Node, start.Captured, (field, ordinal) => new(nameOf(field, ordinal)), start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(string view, Func<IField, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateView(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(string view, Func<IField, int, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateView(new SqlName([view]));
        return new(start.Node, start.Captured, (field, ordinal) => new(new SqlName([nameOf(field, ordinal)])), start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(Table view, Func<IField, IField> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateView(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(Table view, Func<IField, int, IField> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateView(DdlOperations.TableName(view)).WithView(view);
        return new(start.Node, start.Captured, (field, ordinal) =>
        {
            var named = nameOf(field, ordinal);
            return new(ViewFieldName(named), named);
        }, start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(SqlName view, Func<IField, SqlName> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateOrReplaceView(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(SqlName view, Func<IField, int, SqlName> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateOrReplaceView(view);
        return new(start.Node, start.Captured, (field, ordinal) => new(nameOf(field, ordinal)), start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(string view, Func<IField, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateOrReplaceView(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(string view, Func<IField, int, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateOrReplaceView(new SqlName([view]));
        return new(start.Node, start.Captured, (field, ordinal) => new(new SqlName([nameOf(field, ordinal)])), start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(Table view, Func<IField, IField> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateOrReplaceView(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(Table view, Func<IField, int, IField> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateOrReplaceView(DdlOperations.TableName(view)).WithView(view);
        return new(start.Node, start.Captured, (field, ordinal) =>
        {
            var named = nameOf(field, ordinal);
            return new(ViewFieldName(named), named);
        }, start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(SqlName view, Func<IField, SqlName> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateViewIfNotExists(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(SqlName view, Func<IField, int, SqlName> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateViewIfNotExists(view);
        return new(start.Node, start.Captured, (field, ordinal) => new(nameOf(field, ordinal)), start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(string view, Func<IField, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateViewIfNotExists(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(string view, Func<IField, int, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateViewIfNotExists(new SqlName([view]));
        return new(start.Node, start.Captured, (field, ordinal) => new(new SqlName([nameOf(field, ordinal)])), start.SourceDeclaration);
    }

    /// <summary>Derives each output name from its projected field at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(Table view, Func<IField, IField> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateViewIfNotExists(view, (field, _) => nameOf(field));
    }

    /// <summary>Derives each output name from its projected field and zero-based ordinal at AS.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(Table view, Func<IField, int, IField> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateViewIfNotExists(DdlOperations.TableName(view)).WithView(view);
        return new(start.Node, start.Captured, (field, ordinal) =>
        {
            var named = nameOf(field, ordinal);
            return new(ViewFieldName(named), named);
        }, start.SourceDeclaration);
    }

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(SqlName view, IEnumerable<SqlName> names) =>
        CreateView(view, names.ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(string view, IEnumerable<string> names) =>
        CreateView(new SqlName([view]), names.Select(name => new SqlName([name])).ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(Table view, IEnumerable<IField> names) =>
        CreateView(DdlOperations.TableName(view)).WithView(view).WithFields(names.Select(field => new SqlViewField(field)));

    /// <summary>Accepts an ordered array of unqualified output names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.View> CreateView(string view, params string[] names) =>
        CreateView(view, (IEnumerable<string>)names);

    /// <summary>Supplies unqualified output names in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(string view, string first, params string[] rest) =>
        CreateView(view, rest.Prepend(first));

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(SqlName view, IEnumerable<SqlName> names) =>
        CreateOrReplaceView(view, names.ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(string view, IEnumerable<string> names) =>
        CreateOrReplaceView(new SqlName([view]), names.Select(name => new SqlName([name])).ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(Table view, IEnumerable<IField> names) =>
        CreateOrReplaceView(DdlOperations.TableName(view)).WithView(view).WithFields(names.Select(field => new SqlViewField(field)));

    /// <summary>Accepts an ordered array of unqualified output names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(string view, params string[] names) =>
        CreateOrReplaceView(view, (IEnumerable<string>)names);

    /// <summary>Supplies unqualified output names in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(string view, string first, params string[] rest) =>
        CreateOrReplaceView(view, rest.Prepend(first));

    /// <summary>Supplies the ordered view columns from their declared fields.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(Table view, params IField[] fields) =>
        CreateOrReplaceView(view, (IEnumerable<IField>)fields);

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(SqlName view, IEnumerable<SqlName> names) =>
        CreateViewIfNotExists(view, names.ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(string view, IEnumerable<string> names) =>
        CreateViewIfNotExists(new SqlName([view]), names.Select(name => new SqlName([name])).ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(Table view, IEnumerable<IField> names) =>
        CreateViewIfNotExists(DdlOperations.TableName(view)).WithView(view).WithFields(names.Select(field => new SqlViewField(field)));

    /// <summary>Accepts an ordered array of unqualified output names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(string view, params string[] names) =>
        CreateViewIfNotExists(view, (IEnumerable<string>)names);

    /// <summary>Supplies unqualified output names in declaration order.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(string view, string first, params string[] rest) =>
        CreateViewIfNotExists(view, rest.Prepend(first));

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(SqlName view, IEnumerable<SqlName> names) =>
        CreateMaterializedView(view, names.ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(string view, IEnumerable<string> names) =>
        CreateMaterializedView(new SqlName([view]), names.Select(name => new SqlName([name])).ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(Table view, IEnumerable<IField> names) =>
        CreateMaterializedView(DdlOperations.TableName(view)).WithView(view).WithFields(names.Select(field => new SqlViewField(field)));

    /// <summary>Accepts an ordered array of unqualified output names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(string view, params string[] names) =>
        CreateMaterializedView(view, (IEnumerable<string>)names);

    /// <summary>Supplies unqualified output names in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(string view, string first, params string[] rest) =>
        CreateMaterializedView(view, rest.Prepend(first));

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(SqlName view, IEnumerable<SqlName> names) =>
        CreateMaterializedViewIfNotExists(view, names.ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(string view, IEnumerable<string> names) =>
        CreateMaterializedViewIfNotExists(new SqlName([view]), names.Select(name => new SqlName([name])).ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(Table view, IEnumerable<IField> names) =>
        CreateMaterializedViewIfNotExists(DdlOperations.TableName(view)).WithView(view).WithFields(names.Select(field => new SqlViewField(field)));

    /// <summary>Accepts an ordered array of unqualified output names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(string view, params string[] names) =>
        CreateMaterializedViewIfNotExists(view, (IEnumerable<string>)names);

    /// <summary>Supplies unqualified output names in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(string view, string first, params string[] rest) =>
        CreateMaterializedViewIfNotExists(view, rest.Prepend(first));

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(SqlName view, IEnumerable<SqlName> names) =>
        CreateOrReplaceMaterializedView(view, names.ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(string view, IEnumerable<string> names) =>
        CreateOrReplaceMaterializedView(new SqlName([view]), names.Select(name => new SqlName([name])).ToArray());

    /// <summary>Freezes the view output names once in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(Table view, IEnumerable<IField> names) =>
        CreateOrReplaceMaterializedView(DdlOperations.TableName(view)).WithView(view).WithFields(names.Select(field => new SqlViewField(field)));

    /// <summary>Accepts an ordered array of unqualified output names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(string view, params string[] names) =>
        CreateOrReplaceMaterializedView(view, (IEnumerable<string>)names);

    /// <summary>Supplies unqualified output names in declaration order.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(string view, string first, params string[] rest) =>
        CreateOrReplaceMaterializedView(view, rest.Prepend(first));

    /// <summary>Supplies the ordered view columns from their declared fields.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(Table view, params IField[] fields) =>
        CreateOrReplaceMaterializedView(view, (IEnumerable<IField>)fields);
}
