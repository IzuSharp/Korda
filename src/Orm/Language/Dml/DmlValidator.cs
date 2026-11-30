using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class DmlValidator
{
    internal static KordaOrmException Invalid(string operation, string message) => new("KORM-QUERY-002", operation, message);

    internal static IFieldPayload Field(IField field, string operation) =>
        field as IFieldPayload ?? throw Invalid(operation, "Expected a typed SQL field.");

    internal static ColumnNode Column(IField field, string operation) =>
        Field(field, operation).Node as ColumnNode ?? throw Invalid(operation, "Expected a target column.");

    internal static ImmutableArray<ColumnNode> Columns(TableNode target, IField[] fields, string operation)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var columns = fields.Select(field => Column(field, operation)).ToImmutableArray();
        CheckColumns(target, columns, operation);
        return columns;
    }

    internal static void CheckColumns(TableNode target, IEnumerable<ColumnNode> columns, string operation)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in columns)
        {
            if (column.Relation != target.Relation || column.Name.Segments.Length != 1)
                throw Invalid(operation, "Column does not belong to the mutation target.");
            if (!names.Add(column.Name.Segments[0]))
                throw Invalid(operation, "Target column occurs more than once.");
        }
    }

    internal static void Assignments(TableNode target, ImmutableArray<AssignmentNode> assignments, string operation) =>
        CheckColumns(target, assignments.Select(assignment => assignment.Target), operation);

    internal static void Assignments(TableNode target, ImmutableArray<UpdateAssignment> assignments, string operation) =>
        CheckColumns(target, assignments.SelectMany(AssignedColumns), operation);

    internal static IEnumerable<ColumnNode> AssignedColumns(UpdateAssignment assignment) => assignment switch
    {
        AssignmentNode scalar => [scalar.Target],
        RowAssignmentNode row => row.Target.Items.Select(item => item as ColumnNode ??
            throw Invalid("Set", "A row assignment must target physical columns.")),
        _ => throw Invalid("Set", "Unknown update assignment.")
    };

    internal static void RequireRow(ImmutableArray<ColumnNode> columns, ImmutableArray<SqlTypeDescriptor> types, string operation)
    {
        if (columns.IsEmpty || columns.Length != types.Length)
            throw Invalid(operation, "INSERT requires a nonempty source with the target degree.");
        for (var i = 0; i < columns.Length; i++)
            RequireType(columns[i].Type, types[i], operation);
    }

    internal static void RequireType(SqlTypeDescriptor target, SqlTypeDescriptor value, string operation)
    {
        if (target != value)
            throw Invalid(operation, "The input SQL type does not match the target column.");
    }

    internal static (ImmutableArray<SqlNode>, ParameterValues) Sources(TableLike[] tables, ParameterValues captured)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var nodes = ImmutableArray.CreateBuilder<SqlNode>(tables.Length);
        foreach (var table in tables)
        {
            ArgumentNullException.ThrowIfNull(table);
            nodes.Add(table.Node);
            captured = ParameterValues.MergeCaptured(captured, table.Captured);
        }
        return (nodes.MoveToImmutable(), captured);
    }

    internal static TableNode Target(DmlNode node) => node switch
    {
        InsertNode insert => insert.Target,
        UpdateNode update => update.Target,
        DeleteNode delete => delete.Target,
        MergeNode merge => merge.Target,
        _ => throw Invalid("Mutation", "Expected an INSERT, UPDATE or DELETE.")
    };

    internal static ImmutableArray<CteDefinitionNode> Ctes(DmlNode node) => node switch
    {
        InsertNode insert => insert.Ctes,
        UpdateNode update => update.Ctes,
        DeleteNode delete => delete.Ctes,
        MergeNode merge => merge.Ctes,
        KeyedMergeNode keyed => keyed.Ctes,
        _ => throw Invalid("With", "Expected an INSERT, UPDATE or DELETE.")
    };

    internal static ReturningProjectionNode? Returning(DmlNode node) => node switch
    {
        InsertNode insert => insert.Returning,
        UpdateNode update => update.Returning,
        DeleteNode delete => delete.Returning,
        MergeNode merge => merge.Returning,
        _ => throw Invalid("Returning", "Expected an INSERT, UPDATE or DELETE.")
    };

    // Called at statement finalization. Fluent UPDATE and DELETE may still acquire their WHERE later.
    internal static void Validate(DmlNode node, ImmutableHashSet<CteId> visibleCtes, string path)
    {
        if (node is KeyedMergeNode keyed)
        {
            bool validated = false;
            ValidateKeyedMerge(keyed, visibleCtes, path, ref validated);
            if (!validated) throw Invalid("KeyedMerge", "The keyed MERGE validator is unavailable.");
            return;
        }
        if (node is MergeNode merge)
        {
            bool validated = false;
            ValidateMerge(merge, visibleCtes, path, ref validated);
            if (!validated) throw Invalid("Merge", "The MERGE semantic validator is unavailable.");
            return;
        }
        var ctes = QueryValidator.ValidateCtes(Ctes(node), visibleCtes, path);
        var target = Target(node);
        var scope = ImmutableHashSet.Create(target.Relation);
        switch (node)
        {
            case InsertNode insert:
                CheckInsert(insert, scope, ctes, path);
                break;
            case UpdateNode update:
                if (update.Assignments.IsEmpty)
                    throw Invalid("Update", "UPDATE requires at least one assignment.");
                scope = SourceScope(target, update.From, ctes, path);
                Assignments(target, update.Assignments, "Update");
                foreach (var assignment in update.Assignments)
                    QueryValidator.ValidateExpression(assignment.Value, scope, ctes, path + ".Set", allowRootDefault: true);
                ValidateTail(update.OrderBy, update.Limit, scope, ctes, path);
                CheckFilter(update.Where, update.AllowAllRows, scope, ctes, path);
                break;
            case DeleteNode delete:
                scope = SourceScope(target, delete.Using, ctes, path);
                ValidateTail(delete.OrderBy, delete.Limit, scope, ctes, path);
                CheckFilter(delete.Where, delete.AllowAllRows, scope, ctes, path);
                break;
        }

        if (Returning(node) is { } result)
        {
            if (result.Target != target.Relation || result.Items.IsEmpty)
                throw Invalid("Returning", "RETURNING must project fields for this target.");
            foreach (var item in result.Items)
                QueryValidator.ValidateExpression(item.Expression, scope, ctes, path + ".Returning");
        }
    }

    static partial void ValidateKeyedMerge(KeyedMergeNode node, ImmutableHashSet<CteId> visibleCtes, string path, ref bool validated);
    static partial void ValidateMerge(MergeNode node, ImmutableHashSet<CteId> visibleCtes, string path, ref bool validated);

    private static ImmutableHashSet<RelationId> SourceScope(TableNode target, ImmutableArray<SqlNode> sources,
        ImmutableHashSet<CteId> ctes, string path)
    {
        var relations = ImmutableHashSet.CreateBuilder<RelationId>();
        relations.Add(target.Relation);
        var names = new HashSet<string>(StringComparer.Ordinal) { target.Alias ?? target.Name.Segments[^1] };
        foreach (var source in sources)
        foreach (var binding in QueryValidator.ValidateSourceBindings(source, [], ctes, path + ".Source"))
        {
            if (!relations.Add(binding.Relation) || !names.Add(binding.Alias))
                throw new KordaOrmException("KORM-SCOPE-002", "Mutation", "Source identity or alias occurs twice.")
                    { ExpressionPath = path + ".Source" };
        }
        return relations.ToImmutable();
    }

    private static void CheckFilter(SqlNode? where, bool allowAllRows, ImmutableHashSet<RelationId> scope,
        ImmutableHashSet<CteId> ctes, string path)
    {
        if (where is null && !allowAllRows)
            throw new KordaOrmException("KORM-QUERY-003", "Mutation", "Choose a WHERE predicate or call AllRows.")
                { ExpressionPath = path };
        if (where is not null)
            QueryValidator.ValidateExpression(where, scope, ctes, path + ".Where");
    }

    private static void CheckInsert(InsertNode insert, ImmutableHashSet<RelationId> scope,
        ImmutableHashSet<CteId> ctes, string path)
    {
        CheckColumns(insert.Target, insert.Columns, "Insert");
        switch (insert.Source)
        {
            case ValuesSource { Rows.IsEmpty: false } values:
                foreach (var row in values.Rows)
                {
                    if (row.IsEmpty || row.Length != insert.Columns.Length)
                        throw Invalid("Values", "Row degree differs from target column count.");
                    foreach (var expression in row)
                        QueryValidator.ValidateExpression(expression, [], ctes, path + ".Values", allowRootDefault: true);
                }
                break;
            case QuerySource source when !insert.Columns.IsEmpty:
                QueryValidator.Validate(source.Query, [], ctes, path + ".FromSelect");
                break;
            case DefaultValuesSource when insert.Columns.IsEmpty:
                break;
            default:
                throw Invalid("Insert", "INSERT requires a complete source compatible with the target list.");
        }

        if (insert.Conflict is not { } conflict)
            return;
        if (conflict.Target.Kind == ConflictTargetKind.Columns)
            CheckColumns(insert.Target, conflict.Target.Columns, "Conflict");
        if (conflict.Target.Predicate is { } indexPredicate)
            QueryValidator.ValidateExpression(indexPredicate, scope, ctes, path + ".TargetWhere");
        Assignments(insert.Target, conflict.Assignments, "Conflict");
        foreach (var assignment in conflict.Assignments)
            QueryValidator.ValidateExpression(assignment.Value, scope, ctes, path + ".DoUpdate", insert.Target.Relation, allowRootDefault: true);
        if (conflict.UpdateWhere is { } updateWhere)
            QueryValidator.ValidateExpression(updateWhere, scope, ctes, path + ".ConflictUpdateWhere", insert.Target.Relation);
    }
}

internal static partial class QueryValidator
{
    static partial void ValidateReturningCte(DmlNode node, ImmutableHashSet<CteId> visibleCtes,
        string path, ref bool validated)
    {
        if (DmlValidator.Returning(node) is null)
            throw DmlValidator.Invalid("With", "A mutation CTE must have an explicit RETURNING projection.");
        DmlValidator.Validate(node, visibleCtes, path);
        validated = true;
    }
}

internal static partial class QueryExpressions
{
    static partial void DmlChildren(DmlNode node, ref IEnumerable<SqlNode>? children)
    {
        if (node is InsertNode or UpdateNode or DeleteNode)
            children = DmlValidator.Children(node);
        else if (node is MergeNode merge)
            MergeChildren(merge, ref children);
        else if (node is KeyedMergeNode keyed)
            children = keyed.Ctes.Cast<SqlNode>().Concat(keyed.Source switch
            {
                ValuesSource { Rows: [var row] } => row,
                QuerySource query => [query.Query],
                _ => throw DmlValidator.Invalid("KeyedMerge", "Invalid keyed source.")
            });
    }

    static partial void MergeChildren(MergeNode node, ref IEnumerable<SqlNode>? children);
}
