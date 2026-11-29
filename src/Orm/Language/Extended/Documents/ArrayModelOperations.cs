using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads or replaces a particular typed operand of an SQL array operation.</summary>
public static class ArrayModelOperations
{
    /// <summary>Returns the elements of an array value constructor.</summary>
    public static ImmutableArray<SqlFieldOperand> GetArrayElements<T>(this Field<T> model)
    {
        var node = Require(model.Node, FunctionId.Array);
        if (node.Arguments.Any(n => n is QueryNode)) throw Invalid();
        return [.. node.Arguments.Select(n => new SqlFieldOperand(n, model.Captured))];
    }

    /// <summary>Recovers the array's source query with its scalar result descriptor and captures.</summary>
    public static Query<T> GetArrayQuery<TArray,T>(this Field<TArray> model, SqlType<T> element) =>
        Require(model.Node, FunctionId.Array).Arguments is [QueryNode query] ? DocumentQueryModel.Recover(query, element, model.Captured) : throw Invalid();

    /// <summary>Returns the Array operand of ArrayAppend.</summary>
    public static SqlFieldOperand GetArrayAppendArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayAppend, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayAppend.</summary>
    public static Field<TResult> WithArrayAppendArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayAppend, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Append operand of ArrayAppend.</summary>
    public static SqlFieldOperand GetArrayAppendAppend<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayAppend, 1, false)!;

    /// <summary>Replaces the Append operand of ArrayAppend.</summary>
    public static Field<TResult> WithArrayAppendAppend<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayAppend, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Prepend operand of ArrayPrepend.</summary>
    public static SqlFieldOperand GetArrayPrependPrepend<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayPrepend, 0, false)!;

    /// <summary>Replaces the Prepend operand of ArrayPrepend.</summary>
    public static Field<TResult> WithArrayPrependPrepend<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayPrepend, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayPrepend.</summary>
    public static SqlFieldOperand GetArrayPrependArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayPrepend, 1, false)!;

    /// <summary>Replaces the Array operand of ArrayPrepend.</summary>
    public static Field<TResult> WithArrayPrependArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayPrepend, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array1 operand of ArrayConcat.</summary>
    public static SqlFieldOperand GetArrayConcatArray1<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayConcat, 0, false)!;

    /// <summary>Replaces the Array1 operand of ArrayConcat.</summary>
    public static Field<TResult> WithArrayConcatArray1<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayConcat, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array2 operand of ArrayConcat.</summary>
    public static SqlFieldOperand GetArrayConcatArray2<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayConcat, 1, false)!;

    /// <summary>Replaces the Array2 operand of ArrayConcat.</summary>
    public static Field<TResult> WithArrayConcatArray2<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayConcat, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayContains.</summary>
    public static SqlFieldOperand GetArrayContainsArray(this Condition model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayContains, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayContains.</summary>
    public static Condition WithArrayContainsArray<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayContains, 0, value, false);
        return new(node, captures);
    }

    /// <summary>Returns the Value operand of ArrayContains.</summary>
    public static SqlFieldOperand GetArrayContainsValue(this Condition model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayContains, 1, false)!;

    /// <summary>Replaces the Value operand of ArrayContains.</summary>
    public static Condition WithArrayContainsValue<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayContains, 1, value, false);
        return new(node, captures);
    }

    /// <summary>Returns the Array operand of ArrayGet.</summary>
    public static SqlFieldOperand GetArrayGetArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayGet, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayGet.</summary>
    public static Field<TResult> WithArrayGetArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayGet, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Index operand of ArrayGet.</summary>
    public static SqlFieldOperand GetArrayGetIndex<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayGet, 1, false)!;

    /// <summary>Replaces the Index operand of ArrayGet.</summary>
    public static Field<TResult> WithArrayGetIndex<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayGet, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array1 operand of ArrayOverlap.</summary>
    public static SqlFieldOperand GetArrayOverlapArray1(this Condition model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayOverlap, 0, false)!;

    /// <summary>Replaces the Array1 operand of ArrayOverlap.</summary>
    public static Condition WithArrayOverlapArray1<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayOverlap, 0, value, false);
        return new(node, captures);
    }

    /// <summary>Returns the Array2 operand of ArrayOverlap.</summary>
    public static SqlFieldOperand GetArrayOverlapArray2(this Condition model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayOverlap, 1, false)!;

    /// <summary>Replaces the Array2 operand of ArrayOverlap.</summary>
    public static Condition WithArrayOverlapArray2<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayOverlap, 1, value, false);
        return new(node, captures);
    }

    /// <summary>Returns the Array operand of ArrayReplace.</summary>
    public static SqlFieldOperand GetArrayReplaceArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayReplace, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayReplace.</summary>
    public static Field<TResult> WithArrayReplaceArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayReplace, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Search operand of ArrayReplace.</summary>
    public static SqlFieldOperand GetArrayReplaceSearch<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayReplace, 1, false)!;

    /// <summary>Replaces the Search operand of ArrayReplace.</summary>
    public static Field<TResult> WithArrayReplaceSearch<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayReplace, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Replace operand of ArrayReplace.</summary>
    public static SqlFieldOperand GetArrayReplaceReplace<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayReplace, 2, false)!;

    /// <summary>Replaces the Replace operand of ArrayReplace.</summary>
    public static Field<TResult> WithArrayReplaceReplace<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayReplace, 2, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayRemove.</summary>
    public static SqlFieldOperand GetArrayRemoveArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayRemove, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayRemove.</summary>
    public static Field<TResult> WithArrayRemoveArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayRemove, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Remove operand of ArrayRemove.</summary>
    public static SqlFieldOperand GetArrayRemoveRemove<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayRemove, 1, false)!;

    /// <summary>Replaces the Remove operand of ArrayRemove.</summary>
    public static Field<TResult> WithArrayRemoveRemove<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayRemove, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayReverse.</summary>
    public static SqlFieldOperand GetArrayReverseArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayReverse, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayReverse.</summary>
    public static Field<TResult> WithArrayReverseArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayReverse, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of Cardinality.</summary>
    public static SqlFieldOperand GetCardinalityArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.Cardinality, 0, false)!;

    /// <summary>Replaces the Array operand of Cardinality.</summary>
    public static Field<TResult> WithCardinalityArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.Cardinality, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayToString.</summary>
    public static SqlFieldOperand GetArrayToStringArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayToString, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayToString.</summary>
    public static Field<TResult> WithArrayToStringArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayToString, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Delimiter operand of ArrayToString.</summary>
    public static SqlFieldOperand GetArrayToStringDelimiter<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayToString, 1, false)!;

    /// <summary>Replaces the Delimiter operand of ArrayToString.</summary>
    public static Field<TResult> WithArrayToStringDelimiter<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayToString, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the NullString operand of ArrayToString.</summary>
    public static SqlFieldOperand? GetArrayToStringNullString<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayToString, 2, true);

    /// <summary>Replaces the NullString operand of ArrayToString.</summary>
    public static Field<TResult> WithArrayToStringNullString<TResult,TValue>(this Field<TResult> model, Field<TValue>? value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayToString, 2, value, true);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the String operand of StringToArray.</summary>
    public static SqlFieldOperand GetStringToArrayString<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.StringToArray, 0, false)!;

    /// <summary>Replaces the String operand of StringToArray.</summary>
    public static Field<TResult> WithStringToArrayString<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.StringToArray, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Delimiter operand of StringToArray.</summary>
    public static SqlFieldOperand GetStringToArrayDelimiter<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.StringToArray, 1, false)!;

    /// <summary>Replaces the Delimiter operand of StringToArray.</summary>
    public static Field<TResult> WithStringToArrayDelimiter<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.StringToArray, 1, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the NullString operand of StringToArray.</summary>
    public static SqlFieldOperand? GetStringToArrayNullString<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.StringToArray, 2, true);

    /// <summary>Replaces the NullString operand of StringToArray.</summary>
    public static Field<TResult> WithStringToArrayNullString<TResult,TValue>(this Field<TResult> model, Field<TValue>? value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.StringToArray, 2, value, true);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayMap.</summary>
    public static SqlFieldOperand GetArrayMapArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayMap, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayMap.</summary>
    public static Field<TResult> WithArrayMapArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayMap, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Recovers the lexical mapper of ArrayMap with its original variable identity.</summary>
    public static SqlLambda<T,TValue> GetArrayMapMapper<TResult,T,TValue>(this Field<TResult> model, SqlType<T> argument, SqlType<TValue> result)
    {
        var lambda = Lambda(model.Node, FunctionId.ArrayMap);
        var variable = Variable(lambda, argument);
        SqlSemanticBuilder.RequireMatch(result.Descriptor, lambda.ResultType, "Array.Mapper");
        return new(variable, new(result, lambda.Body, ModelCaptures.From(model.Captured, [lambda.Body])));
    }

    /// <summary>Replaces the mapper of ArrayMap after checking its signature.</summary>
    public static Field<TResult> WithArrayMapMapper<TResult,T,TValue>(this Field<TResult> model, SqlLambda<T,TValue> value)
    {
        var (node, captures) = SetLambda(model.Node, FunctionId.ArrayMap, value.Node, model.Captured, value.Result.Captured);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayFilter.</summary>
    public static SqlFieldOperand GetArrayFilterArray<TResult>(this Field<TResult> model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayFilter, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayFilter.</summary>
    public static Field<TResult> WithArrayFilterArray<TResult,TValue>(this Field<TResult> model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayFilter, 0, value, false);
        return new(model.Type, node, captures);
    }

    /// <summary>Recovers the lexical predicate of ArrayFilter with its original variable identity.</summary>
    public static SqlPredicateLambda<T> GetArrayFilterPredicate<TResult,T>(this Field<TResult> model, SqlType<T> argument)
    {
        var lambda = Lambda(model.Node, FunctionId.ArrayFilter);
        var variable = Variable(lambda, argument);
        return new(variable, new(lambda.Body, ModelCaptures.From(model.Captured, [lambda.Body])));
    }

    /// <summary>Replaces the predicate of ArrayFilter after checking its signature.</summary>
    public static Field<TResult> WithArrayFilterPredicate<TResult,T>(this Field<TResult> model, SqlPredicateLambda<T> value)
    {
        var (node, captures) = SetLambda(model.Node, FunctionId.ArrayFilter, value.Node, model.Captured, value.Result.Captured);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Array operand of ArrayAllMatch.</summary>
    public static SqlFieldOperand GetArrayAllMatchArray(this Condition model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayAllMatch, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayAllMatch.</summary>
    public static Condition WithArrayAllMatchArray<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayAllMatch, 0, value, false);
        return new(node, captures);
    }

    /// <summary>Recovers the lexical predicate of ArrayAllMatch with its original variable identity.</summary>
    public static SqlPredicateLambda<T> GetArrayAllMatchPredicate<T>(this Condition model, SqlType<T> argument)
    {
        var lambda = Lambda(model.Node, FunctionId.ArrayAllMatch);
        var variable = Variable(lambda, argument);
        return new(variable, new(lambda.Body, ModelCaptures.From(model.Captured, [lambda.Body])));
    }

    /// <summary>Replaces the predicate of ArrayAllMatch after checking its signature.</summary>
    public static Condition WithArrayAllMatchPredicate<T>(this Condition model, SqlPredicateLambda<T> value)
    {
        var (node, captures) = SetLambda(model.Node, FunctionId.ArrayAllMatch, value.Node, model.Captured, value.Result.Captured);
        return new(node, captures);
    }

    /// <summary>Returns the Array operand of ArrayAnyMatch.</summary>
    public static SqlFieldOperand GetArrayAnyMatchArray(this Condition model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayAnyMatch, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayAnyMatch.</summary>
    public static Condition WithArrayAnyMatchArray<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayAnyMatch, 0, value, false);
        return new(node, captures);
    }

    /// <summary>Recovers the lexical predicate of ArrayAnyMatch with its original variable identity.</summary>
    public static SqlPredicateLambda<T> GetArrayAnyMatchPredicate<T>(this Condition model, SqlType<T> argument)
    {
        var lambda = Lambda(model.Node, FunctionId.ArrayAnyMatch);
        var variable = Variable(lambda, argument);
        return new(variable, new(lambda.Body, ModelCaptures.From(model.Captured, [lambda.Body])));
    }

    /// <summary>Replaces the predicate of ArrayAnyMatch after checking its signature.</summary>
    public static Condition WithArrayAnyMatchPredicate<T>(this Condition model, SqlPredicateLambda<T> value)
    {
        var (node, captures) = SetLambda(model.Node, FunctionId.ArrayAnyMatch, value.Node, model.Captured, value.Result.Captured);
        return new(node, captures);
    }

    /// <summary>Returns the Array operand of ArrayNoneMatch.</summary>
    public static SqlFieldOperand GetArrayNoneMatchArray(this Condition model) =>
        Operand(model.Node, model.Captured, FunctionId.ArrayNoneMatch, 0, false)!;

    /// <summary>Replaces the Array operand of ArrayNoneMatch.</summary>
    public static Condition WithArrayNoneMatchArray<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = SetOperand(model.Node, model.Captured, FunctionId.ArrayNoneMatch, 0, value, false);
        return new(node, captures);
    }

    /// <summary>Recovers the lexical predicate of ArrayNoneMatch with its original variable identity.</summary>
    public static SqlPredicateLambda<T> GetArrayNoneMatchPredicate<T>(this Condition model, SqlType<T> argument)
    {
        var lambda = Lambda(model.Node, FunctionId.ArrayNoneMatch);
        var variable = Variable(lambda, argument);
        return new(variable, new(lambda.Body, ModelCaptures.From(model.Captured, [lambda.Body])));
    }

    /// <summary>Replaces the predicate of ArrayNoneMatch after checking its signature.</summary>
    public static Condition WithArrayNoneMatchPredicate<T>(this Condition model, SqlPredicateLambda<T> value)
    {
        var (node, captures) = SetLambda(model.Node, FunctionId.ArrayNoneMatch, value.Node, model.Captured, value.Result.Captured);
        return new(node, captures);
    }

    private static SqlFieldOperand? Operand(SqlNode model, ParameterValues captured, FunctionId id, int index, bool optional)
    {
        var args = Require(model, id).Arguments;
        if (index < args.Length) return new(args[index], captured);
        if (optional && index == args.Length) return null;
        throw Invalid();
    }

    private static (SqlNode, ParameterValues) SetOperand<T>(SqlNode model, ParameterValues source,
        FunctionId id, int index, Field<T>? value, bool optional)
    {
        var node = Require(model, id);
        var args = node.Arguments;
        if (!optional) ArgumentNullException.ThrowIfNull(value);
        if (index > args.Length || index == args.Length && !optional) throw Invalid();
        if (value == null)
        {
            if (index < args.Length) args = args.RemoveAt(index);
        }
        else
        {
            var expected = index < args.Length ? SqlSemanticBuilder.RelationalFieldType(args[index]) : SqlTypes.Text.Descriptor;
            if (value.TypeDescriptor != expected) throw SqlSemanticBuilder.TypeMismatch("Array.Operand");
            args = index == args.Length ? args.Add(value.Node) : args.SetItem(index, value.Node);
        }
        return (node with { Arguments = args },
            ParameterValues.MergeCaptured(ModelCaptures.From(source, node.Arguments.Where((_, i) => i != index)), value?.Captured ?? ParameterValues.Empty));
    }

    private static (SqlNode, ParameterValues) SetLambda(SqlNode model, FunctionId id, SQLLambdaNode next, ParameterValues source, ParameterValues replacement)
    {
        var node = Require(model, id);
        var previous = Lambda(model, id);
        if (next.Parameters.Length != 1 || previous.Parameters[0].Type != next.Parameters[0].Type || previous.ResultType != next.ResultType)
            throw SqlSemanticBuilder.TypeMismatch("Array.Lambda");
        var args = node.Arguments.SetItem(1, next);
        return (node with { Arguments = args }, ParameterValues.MergeCaptured(ModelCaptures.From(source, [args[0]]), replacement));
    }

    private static SQLLambdaNode Lambda(SqlNode model, FunctionId id) =>
        Require(model, id).Arguments is [_, SQLLambdaNode { Parameters.Length: 1 } lambda] ? lambda : throw Invalid();

    private static Field<T> Variable<T>(SQLLambdaNode lambda, SqlType<T> type)
    {
        var declaration = lambda.Parameters[0];
        SqlSemanticBuilder.RequireMatch(declaration.Type, type.Descriptor, "Array.Lambda.Variable");
        return new(type, new SqlVariableNode(declaration.Id, declaration.Type) { DeclaredName = declaration.Name }, ParameterValues.Empty);
    }

    private static FunctionNode Require(SqlNode model, FunctionId id) =>
        model is FunctionNode fn && fn.Function == id ? fn : throw Invalid();
    private static KordaOrmException Invalid() =>
        new("KORM-QUERY-004", "Array.Model", "The SQL array expression does not expose the requested operand.");
}

internal static class DocumentQueryModel
{
    internal static Query<T> Recover<T>(QueryNode query, SqlType<T> type, ParameterValues source)
    {
        if (SqlSemanticBuilder.QueryOutputs(query) is not [var item] || item.Type != type.Descriptor)
            throw SqlSemanticBuilder.TypeMismatch("Document.Query.Column");
        var field = new Field<T>(type, SqlSemanticBuilder.Alias(SqlSemanticBuilder.Unalias(item.Expression), item.Alias),
            ModelCaptures.From(source, [item.Expression]));
        return new(Sql.Project<T>(field), query, ModelCaptures.From(source, [query]));
    }
}
