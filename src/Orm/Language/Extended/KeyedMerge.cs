using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The nonquery command produced by a deprecated keyed MERGE input form.</summary>
public sealed class KeyedMerge : Mutation
{
    internal KeyedMerge(KeyedMergeNode node, ParameterValues captured) : base(node, captured) { }
}

/// <summary>An ordered set of typed columns for a keyed MERGE command.</summary>
public abstract class KeyedMergeColumns
{
    internal WithClause? Prefix { get; init; }
    internal Table Target { get; }
    internal ImmutableArray<IField> Fields { get; }
    internal ImmutableArray<ColumnNode> Columns { get; }
    internal ImmutableArray<ColumnNode> Keys { get; }
    internal KeyedMergeColumns(Table target, IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(target);
        Target = target;
        Columns = DmlValidator.Columns(target.Node, fields, "KeyedMerge");
        if (Columns.IsEmpty) throw DmlValidator.Invalid("KeyedMerge", "The input requires declared target columns.");
        Fields = ImmutableArray.CreateRange(fields);
        Keys = [];
    }

    internal KeyedMergeColumns(KeyedMergeColumns original, ImmutableArray<ColumnNode> keys) =>
        (Target, Fields, Columns, Keys, Prefix) = (original.Target, original.Fields, original.Columns, keys, original.Prefix);

    internal abstract KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys);
    internal Field<T> Capture<T>(int ordinal, T value) => Sql.Value(value, ((Field<T>)Fields[ordinal]).Type);
}

/// <summary>A runtime-degree keyed MERGE column list.</summary>
public sealed class KeyedMergeColumnsN : KeyedMergeColumns
{
    internal KeyedMergeColumnsN(Table target, IField[] fields) : base(target, fields) { }
    private KeyedMergeColumnsN(KeyedMergeColumnsN original, ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) => new KeyedMergeColumnsN(this, keys);
}

public static partial class Sql
{
    /// <summary>Copies the ordered input columns of a keyed command.</summary>
    public static KeyedMergeColumnsN MergeInto(Table target, IEnumerable<IField> columns) =>
        MergeInto(target, columns.ToArray());

    /// <summary>Starts a keyed command with an explicit runtime-degree target list.</summary>
    public static KeyedMergeColumnsN MergeInto(Table target, params IField[] columns) => new(target, columns);
}

/// <summary>Declares the input, conflict/match keys and source of a keyed MERGE.</summary>
public static partial class KeyedMergeOperations
{
    /// <summary>Copies the ordered target columns of a keyed command.</summary>
    public static KeyedMergeColumnsN Columns(this MergeTarget target, IEnumerable<IField> columns) =>
        Sql.MergeInto(target.Target, columns);

    /// <summary>Copies an explicit key collection in its declared order.</summary>
    public static TState Key<TState>(this TState state, IEnumerable<IField> keys) where TState : KeyedMergeColumns =>
        state.Key(keys.ToArray());

    /// <summary>Chooses explicit runtime-degree input columns for a keyed command.</summary>
    public static KeyedMergeColumnsN Columns(this MergeTarget target, params IField[] columns) =>
        Sql.MergeInto(target.Target, columns);

    /// <summary>Chooses the conflict or match key in declaration order. An empty list uses declared primary-key metadata.</summary>
    public static TState Key<TState>(this TState state, params IField[] keys) where TState : KeyedMergeColumns
    {
        ArgumentNullException.ThrowIfNull(state);
        var columns = DmlValidator.Columns(state.Target.Node, keys, "MergeKey");
        foreach (var key in columns)
            if (!state.Columns.Any(column => column.Name.Segments[0] == key.Name.Segments[0] && column.Type == key.Type))
                throw DmlValidator.Invalid("MergeKey", "Each explicit key must be an input with the same descriptor.");
        return (TState)state.CopyKeys(columns);
    }

    /// <summary>Supplies one runtime-degree row of typed SQL expressions.</summary>
    public static KeyedMerge Values(this KeyedMergeColumnsN state, params IField[] values) => ValuesRow(state, values);

    private static KeyedMerge ValuesRow(KeyedMergeColumns state, IField[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var expressions = ImmutableArray.CreateBuilder<SqlNode>(values.Length);
        var types = ImmutableArray.CreateBuilder<SqlTypeDescriptor>(values.Length);
        var captured = ParameterValues.Empty;
        foreach (var field in values)
        {
            var payload = QueryProjection.Payload(field);
            expressions.Add(payload.Node);
            types.Add(field.TypeDescriptor);
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        var source = new ValuesSource([expressions.MoveToImmutable()]);
        return Complete(state, source, types.MoveToImmutable(), captured);
    }

    /// <summary>Uses a runtime-degree query projection as the source of a keyed command.</summary>
    public static KeyedMerge Select<T>(this KeyedMergeColumnsN state, Query<T> source) => SelectQuery(state, source);

    private static KeyedMerge SelectQuery<T>(KeyedMergeColumns state, Query<T> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var types = source.Projection.Shape.Columns.Select(column => column.Type).ToImmutableArray();
        return Complete(state, new QuerySource(source.Node), types, source.Captured);
    }

    private static KeyedMerge Complete(KeyedMergeColumns state, InsertSource source,
        ImmutableArray<SqlTypeDescriptor> types, ParameterValues captured)
    {
        var node = SqlSemanticBuilder.KeyedMerge(state.Target.Node, state.Columns, state.Keys, source, types);
        return state.Prefix is { } prefix
            ? new(node with { Ctes = prefix.Definitions }, ParameterValues.MergeCaptured(prefix.Captured, captured))
            : new(node, captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static KeyedMergeNode KeyedMerge(TableNode target, ImmutableArray<ColumnNode> columns,
        ImmutableArray<ColumnNode> keys, InsertSource source, ImmutableArray<SqlTypeDescriptor> types)
    {
        DmlValidator.RequireRow(columns, types, "KeyedMerge");
        var keyed = new KeyedMergeNode(target, columns, keys, source);
        KeyedMergeSemantics.KeyNames(keyed);
        return keyed;
    }
}

internal static class KeyedMergeSemantics
{
    internal static ImmutableArray<string> KeyNames(KeyedMergeNode command)
    {
        var supplied = new Dictionary<string, SqlTypeDescriptor>(StringComparer.Ordinal);
        foreach (var column in command.Columns)
            if (column.Relation != command.Target.Relation || !supplied.TryAdd(column.Name.Segments[0], column.Type))
                throw DmlValidator.Invalid("KeyedMerge", "Expected unique physical target columns.");

        ImmutableArray<string> keys;
        if (command.Keys.IsEmpty)
        {
            var primary = command.Target.Keys.SingleOrDefault(key => key.IsPrimary);
            if (primary is null || primary.IsPartial)
                throw DmlValidator.Invalid("MergeKey", "Omitted keys require a declared primary key.");
            keys = primary.Columns;
        }
        else
        {
            var distinct = new HashSet<string>(StringComparer.Ordinal);
            foreach (var key in command.Keys)
                if (key.Relation != command.Target.Relation || !distinct.Add(key.Name.Segments[0]) ||
                    !supplied.TryGetValue(key.Name.Segments[0], out var input) || key.Type != input)
                    throw DmlValidator.Invalid("MergeKey", "Expected unique typed keys present in the target inputs.");
            keys = command.Keys.Select(key => key.Name.Segments[0]).ToImmutableArray();
        }
        if (command.Source is QuerySource)
        {
            if (keys.Length > command.Columns.Length)
                throw DmlValidator.Invalid("MergeKey", "The query source is shorter than the match key.");
            for (var i = 0; command.Keys.IsEmpty && i < keys.Length; i++)
                DmlValidator.RequireType(ImplicitQueryKey(command, keys[i]).Type, command.Columns[i].Type, "MergeKey");
            if (command.Columns.All(column => keys.Contains(column.Name.Segments[0], StringComparer.Ordinal)))
                throw DmlValidator.Invalid("KeyedMerge", "A query-source matched update requires a non-key column.");
        }
        return keys;
    }

    // MergeUpsert.getStandardMerge pairs omitted primary-key fields with leading source positions.
    // A key outside the input list needs its descriptor from the declared physical table.
    internal static ColumnNode ImplicitQueryKey(KeyedMergeNode command, string name) =>
        command.Target.DeclaredColumns.FirstOrDefault(column => column.Name.Segments[0] == name) ??
        command.Columns.FirstOrDefault(column => column.Name.Segments[0] == name) ??
        throw DmlValidator.Invalid("MergeKey", "A primary-key column outside the input requires its declared SQL type.");

    internal static void Validate(KeyedMergeNode command, ImmutableHashSet<CteId> visible, string path)
    {
        var ctes = QueryValidator.ValidateCtes(command.Ctes, visible, path);
        KeyNames(command);
        switch (command.Source)
        {
            case ValuesSource { Rows: [var row] }:
                if (command.Columns.Length != row.Length)
                    throw DmlValidator.Invalid("KeyedMerge", "Source degree must equal the target column count.");
                foreach (var value in row) QueryValidator.ValidateExpression(value, [], ctes, path + ".Values");
                break;
            case QuerySource source:
                QueryValidator.Validate(source.Query, [], ctes, path + ".Query");
                DmlValidator.RequireRow(command.Columns, Output(source.Query).Select(item => item.Type).ToImmutableArray(), "KeyedMerge");
                break;
        }
    }

    internal static ImmutableArray<ProjectionItem> Output(QueryNode query)
    {
        return SqlSemanticBuilder.QueryOutputs(query);
    }
}

internal static partial class DmlValidator
{
    static partial void ValidateKeyedMerge(KeyedMergeNode node, ImmutableHashSet<CteId> visibleCtes, string path, ref bool validated)
    {
        KeyedMergeSemantics.Validate(node, visibleCtes, path);
        validated = true;
    }
}
