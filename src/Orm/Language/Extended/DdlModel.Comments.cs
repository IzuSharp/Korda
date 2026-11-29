using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>The target categories exposed by the SQL comment model.</summary>
public enum SqlCommentObjectType
{
    /// <summary>A table.</summary>
    Table,
    /// <summary>A view.</summary>
    View,
    /// <summary>A materialized view.</summary>
    MaterializedView,
    /// <summary>A physical column.</summary>
    Column,
    /// <summary>A function.</summary>
    Function,
    /// <summary>A procedure.</summary>
    Procedure
}

/// <summary>The qualified column named by a comment and its original typed declaration, when supplied.</summary>
public sealed class SqlCommentColumn
{
    /// <summary>The physical table and column identifier.</summary>
    public SqlName Name { get; }
    /// <summary>The original typed column with its conversion, when declared as a field.</summary>
    public SqlFieldOperand? Field { get; }
    internal SqlCommentColumn(SqlName name, ColumnNode? field) =>
        (Name, Field) = (name, field is null ? null : new(field, ParameterValues.Empty));
}

public static partial class DdlModel
{
    private static CommentOn CommentState(DdlBuilder<D.Comment, D.CommentTarget> b) => (CommentOn)b.Node.Actions[0];

    private static DdlCommentTargets CommentTargets(DdlBuilder<D.Comment, D.CommentTarget> b) =>
        CommentState(b).ModelTargets ?? throw DdlOperations.Invalid("This command has no declared comment operands.");

    private static DdlBuilder<D.Comment, D.CommentTarget> CommentTargets(DdlBuilder<D.Comment, D.CommentTarget> b,
        DdlCommentTargets targets)
    {
        var state = CommentState(b);
        // The source stores these operands independently and prefers a declared table to a field.
        var (kind, name) = targets switch
        {
            { Table: { } table, ObjectType: DdlTargetKind.View or DdlTargetKind.MaterializedView } =>
                (targets.ObjectType.Value, table.Name),
            { Table: { } table } => (DdlTargetKind.Table, table.Name),
            { Column: { } column } => (DdlTargetKind.Column, column),
            { Procedure: { } proc, ObjectType: DdlTargetKind.Procedure } => (DdlTargetKind.Procedure, proc),
            { Function: { } func } => (DdlTargetKind.Function, func),
            { Procedure: { } proc } => (DdlTargetKind.Procedure, proc),
            { ObjectType: DdlTargetKind.Table or DdlTargetKind.View or DdlTargetKind.MaterializedView or
                DdlTargetKind.Column or DdlTargetKind.Function or DdlTargetKind.Procedure or null } =>
                (targets.ObjectType ?? DdlTargetKind.Table, (SqlName?)null),
            _ => (state.Target, b.Node.Name)
        };
        return Copy(b, b.Node with { Name = name, Actions = [state with { Target = kind, ModelTargets = targets }] });
    }

    /// <summary>Gets the selected source comment category.</summary>
    public static SqlCommentObjectType? GetObjectType(this DdlBuilder<D.Comment, D.CommentTarget> b) => CommentTargets(b).ObjectType switch
    {
        DdlTargetKind.Table => SqlCommentObjectType.Table, DdlTargetKind.View => SqlCommentObjectType.View,
        DdlTargetKind.MaterializedView => SqlCommentObjectType.MaterializedView, DdlTargetKind.Column => SqlCommentObjectType.Column,
        DdlTargetKind.Function => SqlCommentObjectType.Function, DdlTargetKind.Procedure => SqlCommentObjectType.Procedure,
        null => null,
        _ => throw DdlOperations.Invalid("The target is outside the source comment categories.")
    };

    /// <summary>Replaces the source category while preserving the independently declared targets.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithObjectType(this DdlBuilder<D.Comment, D.CommentTarget> b, SqlCommentObjectType? kind) =>
        CommentTargets(b, CommentTargets(b) with { ObjectType = kind switch
        {
            SqlCommentObjectType.Table => DdlTargetKind.Table, SqlCommentObjectType.View => DdlTargetKind.View,
            SqlCommentObjectType.MaterializedView => DdlTargetKind.MaterializedView, SqlCommentObjectType.Column => DdlTargetKind.Column,
            SqlCommentObjectType.Function => DdlTargetKind.Function, SqlCommentObjectType.Procedure => DdlTargetKind.Procedure,
            null => null,
            _ => throw DdlOperations.Invalid("Unknown comment object type.")
        } });

    /// <summary>Gets whether the selected target is a view.</summary>
    public static bool GetIsView(this DdlBuilder<D.Comment, D.CommentTarget> b) => CommentTargets(b).ObjectType == DdlTargetKind.View;

    /// <summary>Selects VIEW or clears the explicit category.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithIsView(this DdlBuilder<D.Comment, D.CommentTarget> b, bool value) =>
        b.WithObjectType(value ? SqlCommentObjectType.View : null);

    /// <summary>Gets whether the selected target is a materialized view.</summary>
    public static bool GetIsMaterializedView(this DdlBuilder<D.Comment, D.CommentTarget> b) => CommentTargets(b).ObjectType == DdlTargetKind.MaterializedView;

    /// <summary>Selects the MATERIALIZED VIEW or TABLE comment category.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithIsMaterializedView(this DdlBuilder<D.Comment, D.CommentTarget> b, bool value) =>
        b.WithObjectType(value ? SqlCommentObjectType.MaterializedView : SqlCommentObjectType.Table);

    /// <summary>Recovers the target table with its original lexical identity and keys.</summary>
    public static Table? GetTable(this DdlBuilder<D.Comment, D.CommentTarget> b) => CommentTargets(b).Table is { } t
        ? new(t) : null;

    /// <summary>Replaces the table operand without changing the comment category.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithTable(this DdlBuilder<D.Comment, D.CommentTarget> b, Table? table)
    {
        if (table is not null) DdlOperations.TableName(table);
        return CommentTargets(b, CommentTargets(b) with { Table = table?.Node });
    }

    /// <summary>Gets the independent physical column operand.</summary>
    public static SqlCommentColumn? GetField(this DdlBuilder<D.Comment, D.CommentTarget> b) => CommentTargets(b) is { Column: { } name } t
        ? new(name, t.Field) : null;

    /// <summary>Replaces the physical column operand, preserving its declared type and conversion.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithField(this DdlBuilder<D.Comment, D.CommentTarget> b, IField? field)
    {
        var t = CommentTargets(b);
        if (field is null) return CommentTargets(b, t with { Column = null, Field = null });
        if (field is not IFieldPayload { PhysicalColumnOwner: { } owner, Node: ColumnNode { Name.Segments: [var name] } node })
            throw new KordaOrmException("KORM-SCOPE-001", "CommentOnColumn", "An unaliased physical column is required.");
        return CommentTargets(b, t with { Column = new(owner.Segments.Add(name)), Field = node });
    }

    /// <summary>Gets the function operand, independently of the selected category.</summary>
    public static SqlName? GetFunction(this DdlBuilder<D.Comment, D.CommentTarget> b) => CommentTargets(b).Function;

    /// <summary>Replaces the function operand.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithFunction(this DdlBuilder<D.Comment, D.CommentTarget> b, SqlName? name) =>
        CommentTargets(b, CommentTargets(b) with { Function = name });

    /// <summary>Gets the procedure operand.</summary>
    public static SqlName? GetProcedure(this DdlBuilder<D.Comment, D.CommentTarget> b) => CommentTargets(b).Procedure;

    /// <summary>Replaces the procedure operand.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithProcedure(this DdlBuilder<D.Comment, D.CommentTarget> b, SqlName? name) =>
        CommentTargets(b, CommentTargets(b) with { Procedure = name });

    /// <summary>Gets the structural comment text or explicit removal.</summary>
    public static SqlComment? GetComment(this DdlBuilder<D.Comment, D.CommentTarget> b) =>
        CommentState(b).Comment is { } text ? Sql.Comment(text) : null;

    /// <summary>Replaces the structural comment; NULL requests removal.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithComment(this DdlBuilder<D.Comment, D.CommentTarget> b, SqlComment? comment) =>
        Copy(b, b.Node with { Actions = [CommentState(b) with { Comment = comment?.Text, HasValue = true }] });

    /// <summary>Gets every declared parameter role and type of the routine signature.</summary>
    public static ImmutableArray<RoutineParameterMetadata> GetParameters(this DdlBuilder<D.Comment, D.CommentTarget> b)
    {
        var state = CommentState(b);
        if (state.RoutineParameters.IsEmpty)
            return [.. state.ParameterTypes.Select(t => new RoutineParameterMetadata(null, t, RoutineParameterMode.Input, false, true))];
        return [.. state.RoutineParameters.Select(p => new RoutineParameterMetadata(p.Name, p.Type,
            (RoutineParameterMode)p.Mode, p.IsDefaulted, p.IsUnnamed))];
    }

    /// <summary>Replaces all routine parameters, preserving the source's comment and selected target.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> WithParameters(this DdlBuilder<D.Comment, D.CommentTarget> b,
        IEnumerable<RoutineParameterMetadata> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var state = CommentState(b);
        var roles = DdlOperations.RoutineParameters(parameters);
        return Copy(b, b.Node with { Actions = [state with { RoutineParameters = roles, ParameterTypes = [.. roles.Select(p => p.Type)], ParametersSpecified = true }] });
    }
}
