using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A table-valued SQL function with immutable output descriptors and a distinct relation identity.</summary>
public sealed class TableFunction : TableLike
{
    internal new TableFunctionNode Node => (TableFunctionNode)base.Node;
    /// <summary>The ordered columns exposed to the containing query.</summary>
    public ResultShape Shape { get; }

    internal TableFunction? OrdinalityInput { get; }
    internal TableFunction(TableFunctionNode node, ParameterValues captures, TableFunction? ordinalityInput = null) : base(node.Relation, node, captures)
    {
        Shape = ResultShape.Flat(node.Columns);
        OrdinalityInput = ordinalityInput;
    }

    /// <summary>Resolves a typed column of this function in its current scope.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type) => ProjectedColumn.Create(this, Node.Alias, Shape, name, type);

    /// <summary>Creates a new relation identity with a new alias and optionally renamed columns.</summary>
    public TableFunction As(string alias, params string[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        if (columns.Length != 0 && columns.Length != Node.Columns.Length)
            throw new KordaOrmException("KORM-QUERY-002", "TableFunction.As", "The alias list must match the declared degree.");
        var renamed = columns.Length == 0 ? Node.Columns :
            Node.Columns.Select((column, i) => column with { Alias = SqlName.Segment(columns[i]) }).ToImmutableArray();
        return new(Node with { Alias = SqlName.Segment(alias), Relation = RelationId.Allocate(), Columns = renamed,
            OrdinalityColumn = Node.WithOrdinality ? renamed[^1].Alias : null }, Captured, OrdinalityInput);
    }

    /// <summary>Adds the one-based ordinal from the database function's emission order.</summary>
    public TableFunction WithOrdinality(string column = "ordinality")
    {
        if (Node.WithOrdinality)
            throw new KordaOrmException("KORM-QUERY-002", "WithOrdinality", "The relation already exposes ordinality.");
        string name = SqlName.Segment(column);
        return new(Node with { Relation = RelationId.Allocate(), WithOrdinality = true, OrdinalityColumn = name,
            Columns = Node.Columns.Add(new(Node.Columns.Length, name, SqlTypes.Int64.Descriptor)) }, Captured, this);
    }

    /// <summary>Enables references to relations on the left side of a join.</summary>
    public TableFunction Lateral() => Node.Lateral ? this :
        new(Node with { Relation = RelationId.Allocate(), Lateral = true }, Captured, OrdinalityInput);
}

public static partial class Sql
{
    // Source: jOOQ 3.21.10, DSL.generateSeries and GenerateSeries at 3c58109e7ab69772de75e640852935ee7e284177.
    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(int start, int end) =>
        GenerateSeries(Value(start, SqlTypes.Int32), Value(end, SqlTypes.Int32));

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(int start, Field<int> end) =>
        GenerateSeries(Value(start, SqlTypes.Int32), end);

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(Field<int> start, int end) =>
        GenerateSeries(start, Value(end, SqlTypes.Int32));

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(Field<int> start, Field<int> end) =>
        Series(start, end);

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(int start, int end, int step) =>
        GenerateSeries(Value(start, SqlTypes.Int32), Value(end, SqlTypes.Int32), Value(step, SqlTypes.Int32));

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(int start, int end, Field<int> step) =>
        GenerateSeries(Value(start, SqlTypes.Int32), Value(end, SqlTypes.Int32), step);

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(int start, Field<int> end, int step) =>
        GenerateSeries(Value(start, SqlTypes.Int32), end, Value(step, SqlTypes.Int32));

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(int start, Field<int> end, Field<int> step) =>
        GenerateSeries(Value(start, SqlTypes.Int32), end, step);

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(Field<int> start, int end, int step) =>
        GenerateSeries(start, Value(end, SqlTypes.Int32), Value(step, SqlTypes.Int32));

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(Field<int> start, int end, Field<int> step) =>
        GenerateSeries(start, Value(end, SqlTypes.Int32), step);

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(Field<int> start, Field<int> end, int step) =>
        GenerateSeries(start, end, Value(step, SqlTypes.Int32));

    /// <summary>Produces an inclusive integer sequence using the database's table-function semantics.</summary>
    public static TableFunction GenerateSeries(Field<int> start, Field<int> end, Field<int> step) =>
        Series(start, end, step);

    private static TableFunction Series(params Field<int>[] fields)
    {
        foreach (var field in fields)
        {
            ArgumentNullException.ThrowIfNull(field);
            SqlSemanticBuilder.RequireMatch(SqlTypes.Int32.Descriptor, field.TypeDescriptor, "GenerateSeries");
        }
        return new(SqlSemanticBuilder.TableFunction(null, TableFunctionKind.GenerateSeries,
            [.. fields.Select(field => field.Node)], [new(0, "generate_series", SqlTypes.Int32.Descriptor)],
            false, null, false, "generate_series", RelationId.Allocate(), "relation.generate-series"),
            RowSemantics.Captures(fields));
    }

    /// <summary>Expands one SQL array in its database storage order, preserving NULL elements.</summary>
    public static TableFunction Unnest<TArray, T>(SqlArrayType<TArray, T> type, Field<TArray> array)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(array);
        SqlSemanticBuilder.RequireMatch(type.Type.Descriptor, array.TypeDescriptor, "Unnest");
        return new(SqlSemanticBuilder.TableFunction(null, TableFunctionKind.Unnest, [array.Node],
            [new(0, "unnest", type.Element.Descriptor, ValuesCheckedConversion(type.Element.Descriptor))], false, null, false, "unnest", RelationId.Allocate(),
            "relation.unnest"), array.Captured);
    }
}
