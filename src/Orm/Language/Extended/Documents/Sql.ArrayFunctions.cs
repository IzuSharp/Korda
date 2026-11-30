using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Pairs a closed SQL array carrier with its exact element descriptor.</summary>
public sealed class SqlArrayType<TArray, T>
{
    /// <summary>The SQL type of the entire one-dimensional array.</summary>
    public SqlType<TArray> Type { get; }
    /// <summary>The type, nullability and ownership policy of an individual element.</summary>
    public SqlType<T> Element { get; }

    /// <summary>Declares the array signature used by the codec and the SQL operation.</summary>
    public SqlArrayType(SqlType<TArray> type, SqlType<T> element)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(element);
        if (type.Descriptor.Id.Value != "array" || type.Descriptor.Facets.ElementType != element.Descriptor.Id)
            throw new KordaOrmException("KORM-TYPE-003", "Array", "The element descriptor does not belong to this SQL array.");
        Element = element;
        Type = type;
    }

    /// <summary>Captures the array as one scalar slot using the declared whole-array snapshot policy.</summary>
    public Field<TArray> Value(TArray value) => ExpressionOperand.Capture(value, Type);

    /// <summary>Uses a caller-supplied array parameter as one scalar SQL expression.</summary>
    public Field<TArray> Value(Param<TArray> value)
    {
        SqlSemanticBuilder.RequireMatch(Type.Descriptor, value.Type.Descriptor, "Array.Parameter");
        return ExpressionOperand.Parameter(value);
    }
}

public static partial class Sql
{
    /// <summary>Declares the immutable SQL array carrier for a specific element descriptor.</summary>
    public static SqlArrayType<SqlArray<T>, T> ArrayType<T>(SqlType<T> element)
    {
        var descriptor = new SqlTypeDescriptor(new("array"), typeof(SqlArray<T>), SqlNullability.NonNull, new(ElementType: element.Descriptor.Id));
        var type = SqlTypes.Define<SqlArray<T>>(descriptor, value =>
        {
            if (value.ElementType.Descriptor != element.Descriptor)
                throw SqlSemanticBuilder.TypeMismatch("Array.Element");
            return value;
        });
        var declared = new SqlType<SqlArray<T>>(type.Descriptor, type.Snapshot)
        {
            ArrayBaseType = element.Descriptor.Id.Value == "array" ? element.ArrayBaseType : element.Descriptor
        };
        return new(declared, element);
    }

    /// <summary>Builds an SQL array constructor with an explicit element type, including the empty constructor.</summary>
    public static Field<TArray> Array<TArray, T>(SqlArrayType<TArray, T> array, params Field<T>[] fields)
    {
        var (nodes, types, captured) = DocumentArguments.Freeze(fields);
        return new(array.Type, SqlSemanticBuilder.ArrayConstructor(array.Type.Descriptor, array.Element.Descriptor, nodes, types), captured);
    }

    /// <summary>Builds an array from the single scalar result column of a query in its original order.</summary>
    public static Field<TArray> Array<TArray, T>(SqlArrayType<TArray, T> type, Query<T> query)
    {
        if (query.Projection.Shape.Columns is not [var column] || query.Projection.Shape.Members is not [{ Kind: ResultMemberKind.Scalar }])
            throw new KordaOrmException("KORM-QUERY-002", "Array", "An array subquery requires one scalar column.");
        SqlSemanticBuilder.RequireMatch(type.Element.Descriptor, column.Type, "Array.Query.Column");
        return new(type.Type, SqlSemanticBuilder.Function(FunctionId.Array, [query.Node], type.Type.Descriptor, null, false), query.Captured);
    }

    /// <summary>Maps an array in element order, evaluating its declared SQL lambda over each element.</summary>
    public static Field<TResultArray> ArrayMap<TArray, T, TResultArray, TResult>(SqlArrayType<TArray,T> source, Field<TArray> array,
        SqlArrayType<TResultArray,TResult> result, SqlLambda<T,TResult> mapper)
    {
        SqlSemanticBuilder.RequireMatch(source.Type.Descriptor, array.TypeDescriptor, "ArrayMap.Source");
        SqlSemanticBuilder.RequireMatch(source.Element.Descriptor, mapper.Argument.TypeDescriptor, "ArrayMap.Variable");
        SqlSemanticBuilder.RequireMatch(result.Element.Descriptor, mapper.Result.TypeDescriptor, "ArrayMap.Result");
        var node = SqlSemanticBuilder.Function(FunctionId.ArrayMap, [array.Node, mapper.Node], result.Type.Descriptor, null, false);
        return new(result.Type, node, ParameterValues.MergeCaptured(array.Captured, mapper.Result.Captured));
    }

    /// <summary>Retains array elements whose SQL predicate evaluates to true, preserving element order.</summary>
    public static Field<TArray> ArrayFilter<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, SqlPredicateLambda<T> predicate) =>
        new(source.Type, ArrayPredicate(source, array, predicate, FunctionId.ArrayFilter, source.Type.Descriptor),
            ParameterValues.MergeCaptured(array.Captured, predicate.Result.Captured));

    /// <summary>Tests whether any array element meets the SQL predicate.</summary>
    public static Condition ArrayAnyMatch<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, SqlPredicateLambda<T> predicate) =>
        MatchArray(source, array, predicate, FunctionId.ArrayAnyMatch);

    /// <summary>Tests whether every array element meets the SQL predicate under the source's matching rule.</summary>
    public static Condition ArrayAllMatch<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, SqlPredicateLambda<T> predicate) =>
        MatchArray(source, array, predicate, FunctionId.ArrayAllMatch);

    /// <summary>Tests whether no array element meets the SQL predicate.</summary>
    public static Condition ArrayNoneMatch<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, SqlPredicateLambda<T> predicate) =>
        MatchArray(source, array, predicate, FunctionId.ArrayNoneMatch);

    private static Condition MatchArray<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array,
        SqlPredicateLambda<T> predicate, FunctionId id) =>
        new(ArrayPredicate(source, array, predicate, id, SqlTypes.NullableBoolean.Descriptor),
            ParameterValues.MergeCaptured(array.Captured, predicate.Result.Captured));

    private static FunctionNode ArrayPredicate<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array,
        SqlPredicateLambda<T> predicate, FunctionId id, SqlTypeDescriptor result)
    {
        SqlSemanticBuilder.RequireMatch(source.Type.Descriptor, array.TypeDescriptor, "Array.Source");
        SqlSemanticBuilder.RequireMatch(source.Element.Descriptor, predicate.Argument.TypeDescriptor, "Array.Variable");
        return SqlSemanticBuilder.Function(id, [array.Node, predicate.Node], result, null, false);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static FunctionNode ArrayConstructor(SqlTypeDescriptor array, SqlTypeDescriptor element,
        ImmutableArray<SqlNode> nodes, ImmutableArray<SqlTypeDescriptor> types)
    {
        if (array.Id.Value != "array" || array.Facets.ElementType != element.Id || nodes.Length != types.Length ||
            types.Any(type => type != element))
            throw TypeMismatch("Array.Elements");
        return Function(FunctionId.Array, nodes, array, null, false);
    }
}
