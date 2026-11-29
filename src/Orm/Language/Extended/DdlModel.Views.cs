using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>A view output name, optionally retaining the field that supplied it.</summary>
public sealed class SqlViewField
{
    /// <summary>The unqualified output identifier.</summary>
    public SqlName Name { get; }
    /// <summary>The original type and conversion, when a SQL field was supplied.</summary>
    public SqlFieldOperand? Field { get; }

    /// <summary>Declares an output by name without inventing a SQL type.</summary>
    public SqlViewField(SqlName name) => Name = DdlOperations.One(name);
    /// <summary>Declares an output using a named field or alias and retains its exact descriptor.</summary>
    public SqlViewField(IField field)
    {
        Name = Sql.ViewFieldName(field);
        var declaration = (IFieldPayload)field;
        Field = new(declaration.Node, declaration.Captured);
    }
}

public static partial class DdlModel
{
    internal sealed record ViewSource(ImmutableArray<SqlViewField> Fields, QueryNode? Body, ResultShape? Shape,
        ParameterValues Inputs, SqlName? Rename, bool HasComment, string? Comment, bool Materialized,
        bool Replace, bool IfNotExists, DdlObject OriginalKind, DdlAction? Active);

    private static bool IsView(DdlCommandNode node) => node.Object is DdlObject.View or DdlObject.MaterializedView;

    private static ViewSource ViewState<V, O>(DdlBuilder<V, O> b)
    {
        var action = b.Node.Actions.SingleOrDefault();
        var saved = (b.SourceDeclaration as RelationSource)?.View;
        if (saved is not null && ReferenceEquals(saved.Active, action)) return saved;
        var view = action as DefineView;
        var names = view is not null ? view.OutputNames : [];
        var fields = saved is not null && (view is null || saved.Fields.Select(f => f.Name).SequenceEqual(names)) ? saved.Fields :
            names.Select(n => new SqlViewField(n)).ToImmutableArray();
        return new(fields, view?.As, view?.SourceShape, view?.As is { } q ? ModelCaptures.From(b.Captured, [q]) : ParameterValues.Empty,
            (action as RenameObject)?.NewName, action is ChangeTableComment, (action as ChangeTableComment)?.Comment,
            saved?.Materialized ?? b.Node.Object == DdlObject.MaterializedView,
            b.Node.Existence == DdlExistence.OrReplace, b.Node.Existence == DdlExistence.IfNotExists, saved?.OriginalKind ?? b.Node.Object, action);
    }

    private static DdlBuilder<V, O> ViewCopy<V, O>(DdlBuilder<V, O> b, ViewSource v, bool resolved = false)
    {
        var previous = b.Node.Actions.SingleOrDefault();
        var action = b.Node.Verb switch
        {
            DdlVerb.Create => new DefineView([.. v.Fields.Select(f => f.Name)], v.Body)
                { SourceShape = v.Shape, Data = (previous as DefineView)?.Data ?? DdlDataMode.Default },
            DdlVerb.Alter when v.Body is not null => new DefineView([.. v.Fields.Select(f => f.Name)], v.Body) { SourceShape = v.Shape },
            DdlVerb.Alter when v.HasComment => new ChangeTableComment(v.Comment),
            DdlVerb.Alter when v.Rename is { } rename => new RenameObject(b.Node.Name!, rename),
            DdlVerb.Alter when !v.Fields.IsEmpty => new DefineView([.. v.Fields.Select(f => f.Name)], null),
            DdlVerb.Alter => null,
            DdlVerb.Drop => previous,
            _ => throw DdlOperations.Invalid("A view declaration is required.")
        };
        var exist = b.Node.Verb != DdlVerb.Create ? b.Node.Existence : v.Replace ? DdlExistence.OrReplace :
            v.IfNotExists ? DdlExistence.IfNotExists : DdlExistence.Default;
        return new(b.Node with { Actions = action is null ? [] : [action], Existence = exist,
            Object = v.Materialized ? DdlObject.MaterializedView : DdlObject.View,
            Requirement = b.Node.Verb == DdlVerb.Alter && action is DefineView { As: not null } ? DdlCommandRequirement.Emulation : DdlCommandRequirement.Native },
            action is DefineView { As: not null } ? v.Inputs : ParameterValues.Empty, resolved ? null : b.ViewOutputName,
            new RelationSource([RelationTarget(b)], v with { Active = action }));
    }

    internal static void ValidateViewSelection<V, O>(DdlBuilder<V, O> b)
    {
        var v = ViewState(b);
        if (b.Node.Verb == DdlVerb.Create && v.Replace && v.IfNotExists)
            throw DdlOperations.Invalid("OR REPLACE and IF NOT EXISTS cannot be completed together.");

    }

    internal static DdlBuilder<V, O> ViewBody<V, O, T>(DdlBuilder<V, O> b, Query<T>? query)
    {
        var v = ViewState(b);
        var fields = v.Fields;
        if (b.ViewOutputName is { } callback && query is not null)
        {
            var selected = ImmutableArray.CreateBuilder<SqlViewField>(query.Projection.Fields.Length);
            foreach (var projected in query.Projection.Fields)
            {
                var declared = callback(projected, selected.Count);
                selected.Add(declared.Field is { } f ? new SqlViewField(f) : new SqlViewField(declared.Name));
            }
            fields = selected.MoveToImmutable();
        }
        return ViewCopy(b, v with { Fields = fields, Body = query?.Node, Shape = query?.Projection.Shape,
            Inputs = query?.Captured ?? ParameterValues.Empty }, resolved: query is not null);
    }

    private static DdlBuilder<V, O> ViewFields<V, O>(DdlBuilder<V, O> b, IEnumerable<SqlViewField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var list = fields.ToImmutableArray();
        if (list.Any(f => f is null)) throw DdlOperations.Invalid("An output field is required.");
        return ViewCopy(b, ViewState(b) with { Fields = list }, resolved: true);
    }

    /// <summary>Gets the original view declaration and its table metadata.</summary>
    public static Table GetView<V>(this DdlBuilder<V, D.View> b) => RelationTarget(b);
    /// <summary>Replaces the declared view target.</summary>
    public static DdlBuilder<V, D.View> WithView<V>(this DdlBuilder<V, D.View> b, Table target) => RelationTarget(b, target);
    /// <summary>Gets the independent materialized-view flag.</summary>
    public static bool GetMaterialized<V>(this DdlBuilder<V, D.View> b) => ViewState(b).Materialized;
    /// <summary>Selects the ordinary or materialized view grammar at completion.</summary>
    public static DdlBuilder<V, D.View> WithMaterialized<V>(this DdlBuilder<V, D.View> b, bool enabled) =>
        ViewCopy(b, ViewState(b) with { Materialized = enabled });

    /// <summary>Gets the ordered names and any original typed output fields.</summary>
    public static ImmutableArray<SqlViewField> GetFields(this DdlBuilder<D.Create, D.View> b) => ViewState(b).Fields;
    /// <summary>Replaces all output names and their declarations.</summary>
    public static DdlBuilder<D.Create, D.View> WithFields(this DdlBuilder<D.Create, D.View> b, IEnumerable<SqlViewField> fields) => ViewFields(b, fields);
    /// <summary>Gets the stored SELECT body, result contract and its own captures.</summary>
    public static SqlQueryOperand? GetQuery(this DdlBuilder<D.Create, D.View> b) =>
        ViewState(b) is { Body: { } q } v ? new(q, v.Inputs) : null;
    /// <summary>Replaces the SELECT body without importing captures from output-name witnesses.</summary>
    public static DdlBuilder<D.Create, D.View> WithQuery<T>(this DdlBuilder<D.Create, D.View> b, Query<T>? query) => ViewBody(b, query);

    /// <summary>Gets the independent OR REPLACE flag.</summary>
    public static bool GetOrReplace(this DdlBuilder<D.Create, D.View> b) => ViewState(b).Replace;
    /// <summary>Replaces the OR REPLACE flag.</summary>
    public static DdlBuilder<D.Create, D.View> WithOrReplace(this DdlBuilder<D.Create, D.View> b, bool enabled) =>
        ViewCopy(b, ViewState(b) with { Replace = enabled });

    /// <summary>Gets the ordered names and any original typed output fields.</summary>
    public static ImmutableArray<SqlViewField> GetFields(this DdlBuilder<D.Alter, D.View> b) => ViewState(b).Fields;
    /// <summary>Replaces all output names and their declarations.</summary>
    public static DdlBuilder<D.Alter, D.View> WithFields(this DdlBuilder<D.Alter, D.View> b, IEnumerable<SqlViewField> fields) => ViewFields(b, fields);
    /// <summary>Gets the stored SELECT body, result contract and its own captures.</summary>
    public static SqlQueryOperand? GetAs(this DdlBuilder<D.Alter, D.View> b) =>
        ViewState(b) is { Body: { } q } v ? new(q, v.Inputs) : null;
    /// <summary>Replaces the SELECT body without importing captures from output-name witnesses.</summary>
    public static DdlBuilder<D.Alter, D.View> WithAs<T>(this DdlBuilder<D.Alter, D.View> b, Query<T>? query) => ViewBody(b, query);

    /// <summary>Gets the independent comment on the view.</summary>
    public static SqlComment? GetComment(this DdlBuilder<D.Alter, D.View> b) => ViewState(b).Comment is { } text ? Sql.Comment(text) : null;
    /// <summary>Replaces or clears the comment operand.</summary>
    public static DdlBuilder<D.Alter, D.View> WithComment(this DdlBuilder<D.Alter, D.View> b, SqlComment? comment) =>
        ViewCopy(b, ViewState(b) with { Comment = comment?.Text, HasComment = comment.HasValue });

    /// <summary>Gets the original view declaration and its table metadata.</summary>
    public static Table GetView<V>(this DdlBuilder<V, D.MaterializedView> b) => RelationTarget(b);
    /// <summary>Replaces the declared view target.</summary>
    public static DdlBuilder<V, D.MaterializedView> WithView<V>(this DdlBuilder<V, D.MaterializedView> b, Table target) => RelationTarget(b, target);
    /// <summary>Gets the independent materialized-view flag.</summary>
    public static bool GetMaterialized<V>(this DdlBuilder<V, D.MaterializedView> b) => ViewState(b).Materialized;
    /// <summary>Selects the ordinary or materialized view grammar at completion.</summary>
    public static DdlBuilder<V, D.MaterializedView> WithMaterialized<V>(this DdlBuilder<V, D.MaterializedView> b, bool enabled) =>
        ViewCopy(b, ViewState(b) with { Materialized = enabled });

    /// <summary>Gets the ordered names and any original typed output fields.</summary>
    public static ImmutableArray<SqlViewField> GetFields(this DdlBuilder<D.Create, D.MaterializedView> b) => ViewState(b).Fields;
    /// <summary>Replaces all output names and their declarations.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> WithFields(this DdlBuilder<D.Create, D.MaterializedView> b, IEnumerable<SqlViewField> fields) => ViewFields(b, fields);
    /// <summary>Gets the stored SELECT body, result contract and its own captures.</summary>
    public static SqlQueryOperand? GetQuery(this DdlBuilder<D.Create, D.MaterializedView> b) =>
        ViewState(b) is { Body: { } q } v ? new(q, v.Inputs) : null;
    /// <summary>Replaces the SELECT body without importing captures from output-name witnesses.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> WithQuery<T>(this DdlBuilder<D.Create, D.MaterializedView> b, Query<T>? query) => ViewBody(b, query);

    /// <summary>Gets the independent OR REPLACE flag.</summary>
    public static bool GetOrReplace(this DdlBuilder<D.Create, D.MaterializedView> b) => ViewState(b).Replace;
    /// <summary>Replaces the OR REPLACE flag.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> WithOrReplace(this DdlBuilder<D.Create, D.MaterializedView> b, bool enabled) =>
        ViewCopy(b, ViewState(b) with { Replace = enabled });

    /// <summary>Gets the ordered names and any original typed output fields.</summary>
    public static ImmutableArray<SqlViewField> GetFields(this DdlBuilder<D.Alter, D.MaterializedView> b) => ViewState(b).Fields;
    /// <summary>Replaces all output names and their declarations.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> WithFields(this DdlBuilder<D.Alter, D.MaterializedView> b, IEnumerable<SqlViewField> fields) => ViewFields(b, fields);
    /// <summary>Gets the stored SELECT body, result contract and its own captures.</summary>
    public static SqlQueryOperand? GetAs(this DdlBuilder<D.Alter, D.MaterializedView> b) =>
        ViewState(b) is { Body: { } q } v ? new(q, v.Inputs) : null;
    /// <summary>Replaces the SELECT body without importing captures from output-name witnesses.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> WithAs<T>(this DdlBuilder<D.Alter, D.MaterializedView> b, Query<T>? query) => ViewBody(b, query);

    /// <summary>Gets the independent comment on the view.</summary>
    public static SqlComment? GetComment(this DdlBuilder<D.Alter, D.MaterializedView> b) => ViewState(b).Comment is { } text ? Sql.Comment(text) : null;
    /// <summary>Replaces or clears the comment operand.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> WithComment(this DdlBuilder<D.Alter, D.MaterializedView> b, SqlComment? comment) =>
        ViewCopy(b, ViewState(b) with { Comment = comment?.Text, HasComment = comment.HasValue });
}
