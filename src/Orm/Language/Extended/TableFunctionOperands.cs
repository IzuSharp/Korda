// Adapted from jOOQ 3.21.10 GenerateSeries, RowsFrom, ArrayTable and WithOrdinalityTable.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads the original operands of typed table-producing expressions.</summary>
public static class TableFunctionOperands
{
    /// <summary>Reads the inclusive start of an integer series.</summary>
    public static Field<int> GetFrom(this TableFunction function) => SeriesArgument(function, 0)!;
    /// <summary>Reads the inclusive end of an integer series.</summary>
    public static Field<int> GetTo(this TableFunction function) => SeriesArgument(function, 1)!;
    /// <summary>Reads the optional explicit step of an integer series.</summary>
    public static Field<int>? GetStep(this TableFunction function) => SeriesArgument(function, 2);

    private static Field<int>? SeriesArgument(TableFunction function, int position)
    {
        if (function.Node.Operation != TableFunctionKind.GenerateSeries)
            throw new KordaOrmException("KORM-QUERY-002", "GenerateSeries", "Expected an integer series.");
        if (position >= function.Node.Arguments.Length) return null;
        var key = function.Node.Arguments[position];
        return new(SqlTypes.Int32, key, ModelCaptures.From(function.Captured, [key]));
    }

    /// <summary>Reads the component functions of a ROWS FROM expression in their original order.</summary>
    public static ImmutableArray<TableFunction> GetTables(this TableFunction function)
    {
        if (function.Node.Operation != TableFunctionKind.RowsFrom)
            throw new KordaOrmException("KORM-QUERY-002", "RowsFrom", "Expected a zipped table-function list.");
        return [.. function.Node.Arguments.Cast<TableFunctionNode>().Select(source =>
            new TableFunction(source, ModelCaptures.From(function.Captured, [source])))];
    }
}

public static partial class Sql
{
    /// <summary>Zips the output of the supplied table functions, padding shorter inputs with SQL NULL.</summary>
    public static TableFunction RowsFrom(params TableFunction[] tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        if (tables.Length == 0 || tables.Any(t => t is null))
            throw new KordaOrmException("KORM-QUERY-002", "RowsFrom", "ROWS FROM requires at least one table function.");
        var inputs = tables.SelectMany(t => t.Shape.Columns).ToArray();
        var names = inputs.Select(c => c.Alias).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var columns = ImmutableArray.CreateBuilder<ResultColumn>(inputs.Length);
        for (int i = 0; i < inputs.Length; i++)
        {
            var input = inputs[i];
            string alias = input.Alias;
            if (!seen.Add(alias))
            {
                alias = "Value" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                while (!names.Add(alias)) alias += "_";
            }
            var type = tables.Length == 1 ? input.Type : FieldOperations.NullableSubqueryType(input.Type, input.Type.ClrType.IsValueType);
            columns.Add(input with { Ordinal = i, Alias = alias, Type = type });
        }
        var captures = ParameterValues.Empty;
        foreach (var table in tables) captures = ParameterValues.MergeCaptured(captures, table.Captured);
        return new(SqlSemanticBuilder.TableFunction(null, TableFunctionKind.RowsFrom, [.. tables.Select(t => t.Node)],
            columns.MoveToImmutable(), false, null, tables.Any(t => t.Node.Lateral), "rows_from", RelationId.Allocate(), "relation.rows-from"), captures);
    }

    /// <summary>Unnests an ordered sequence of frozen values of the declared array element type.</summary>
    public static TableFunction Unnest<T>(SqlType<T> element, IEnumerable<T> values)
    {
        var type = ArrayType(element);
        return Unnest(type, Array(type, values));
    }
    /// <summary>Unnests an array of frozen values.</summary>
    public static TableFunction Unnest<T>(SqlType<T> element, params T[] values) => Unnest(element, (IEnumerable<T>)values);
}
