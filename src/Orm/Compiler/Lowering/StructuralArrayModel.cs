using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralArrayModel
{
    internal static object? Apply(string name, object?[] args, IOperation at)
    {
        if (args is [Condition condition])
            return name switch
            {
                nameof(ArrayModelOperations.GetArrayAnyMatchArray) => condition.GetArrayAnyMatchArray(),
                nameof(ArrayModelOperations.GetArrayAllMatchArray) => condition.GetArrayAllMatchArray(),
                nameof(ArrayModelOperations.GetArrayNoneMatchArray) => condition.GetArrayNoneMatchArray(),
                nameof(ArrayModelOperations.GetArrayContainsArray) => condition.GetArrayContainsArray(),
                nameof(ArrayModelOperations.GetArrayContainsValue) => condition.GetArrayContainsValue(),
                nameof(ArrayModelOperations.GetArrayOverlapArray1) => condition.GetArrayOverlapArray1(),
                nameof(ArrayModelOperations.GetArrayOverlapArray2) => condition.GetArrayOverlapArray2(),
                _ => throw Unknown(at)
            };

        if (args is [Condition predicate, SqlTypeDescriptor argument])
            return argument.RuntimeClrType == typeof(int) ? GetPredicate(name, predicate, SqlTypes.Define(argument, SqlTypes.Int32), at) :
                argument.RuntimeClrType == typeof(string) ? GetPredicate(name, predicate, Text(argument), at) : throw Unknown(at);
        if (args is [Condition test, SqlPredicateLambda<int> intBody]) return SetPredicate(name, test, intBody, at);
        if (args is [Condition textTest, SqlPredicateLambda<string> textBody]) return SetPredicate(name, textTest, textBody, at);
        if (args is [Condition conditionModel, var replacement])
            return replacement is null ? ReplaceCondition<string>(name, conditionModel, null!, at) :
                Visit(replacement, new ConditionReplacement(name, conditionModel, at), at);
        return Visit(args.FirstOrDefault(), new ReadModel(name, args, at), at);
    }

    // Re-open each proven Field<T> with its original CLR carrier so model operations
    // can use the same typed APIs and SQL descriptor checks as the ordinary expression.
    private interface IFieldOperation
    {
        object? Run<T>(Field<T> field);
    }

    private sealed record ReadModel(string Name, object?[] Args, IOperation At) : IFieldOperation
    {
        public object? Run<T>(Field<T> field) => OnField(Name, field, Args, At);
    }

    private sealed record FieldReplacement<T>(string Name, Field<T> Model, IOperation At) : IFieldOperation
    {
        public object Run<TValue>(Field<TValue> value) => ReplaceField(Name, Model, value, At);
    }

    private sealed record ConditionReplacement(string Name, Condition Model, IOperation At) : IFieldOperation
    {
        public object Run<TValue>(Field<TValue> value) => ReplaceCondition(Name, Model, value, At);
    }

    private static object? Visit(object? input, IFieldOperation operation, IOperation at) =>
        input switch
        {
            Field<short> field => operation.Run(field),
            Field<short?> field => operation.Run(field),
            Field<int> field => operation.Run(field),
            Field<int?> field => operation.Run(field),
            Field<long> field => operation.Run(field),
            Field<long?> field => operation.Run(field),
            Field<float> field => operation.Run(field),
            Field<float?> field => operation.Run(field),
            Field<double> field => operation.Run(field),
            Field<double?> field => operation.Run(field),
            Field<decimal> field => operation.Run(field),
            Field<decimal?> field => operation.Run(field),
            Field<bool> field => operation.Run(field),
            Field<bool?> field => operation.Run(field),
            Field<string> field => operation.Run(field),
            Field<SqlArray<short>> field => operation.Run(field),
            Field<SqlArray<short?>> field => operation.Run(field),
            Field<SqlArray<int>> field => operation.Run(field),
            Field<SqlArray<int?>> field => operation.Run(field),
            Field<SqlArray<long>> field => operation.Run(field),
            Field<SqlArray<long?>> field => operation.Run(field),
            Field<SqlArray<float>> field => operation.Run(field),
            Field<SqlArray<float?>> field => operation.Run(field),
            Field<SqlArray<double>> field => operation.Run(field),
            Field<SqlArray<double?>> field => operation.Run(field),
            Field<SqlArray<decimal>> field => operation.Run(field),
            Field<SqlArray<decimal?>> field => operation.Run(field),
            Field<SqlArray<bool>> field => operation.Run(field),
            Field<SqlArray<bool?>> field => operation.Run(field),
            Field<SqlArray<string?>> field => operation.Run(field),
            _ => throw Unknown(at)
        };

    private static object? OnField<T>(string name, Field<T> model, object?[] args, IOperation at)
    {
        if (args.Length == 1)
            return name switch
            {
                nameof(ArrayModelOperations.GetArrayMapArray) => model.GetArrayMapArray(),
                nameof(ArrayModelOperations.GetArrayFilterArray) => model.GetArrayFilterArray(),
                nameof(ArrayModelOperations.GetArrayElements) => model.GetArrayElements(),
                nameof(ArrayModelOperations.GetArrayAppendArray) => model.GetArrayAppendArray(),
                nameof(ArrayModelOperations.GetArrayAppendAppend) => model.GetArrayAppendAppend(),
                nameof(ArrayModelOperations.GetArrayPrependPrepend) => model.GetArrayPrependPrepend(),
                nameof(ArrayModelOperations.GetArrayPrependArray) => model.GetArrayPrependArray(),
                nameof(ArrayModelOperations.GetArrayConcatArray1) => model.GetArrayConcatArray1(),
                nameof(ArrayModelOperations.GetArrayConcatArray2) => model.GetArrayConcatArray2(),
                nameof(ArrayModelOperations.GetArrayGetArray) => model.GetArrayGetArray(),
                nameof(ArrayModelOperations.GetArrayGetIndex) => model.GetArrayGetIndex(),
                nameof(ArrayModelOperations.GetArrayReplaceArray) => model.GetArrayReplaceArray(),
                nameof(ArrayModelOperations.GetArrayReplaceSearch) => model.GetArrayReplaceSearch(),
                nameof(ArrayModelOperations.GetArrayReplaceReplace) => model.GetArrayReplaceReplace(),
                nameof(ArrayModelOperations.GetArrayRemoveArray) => model.GetArrayRemoveArray(),
                nameof(ArrayModelOperations.GetArrayRemoveRemove) => model.GetArrayRemoveRemove(),
                nameof(ArrayModelOperations.GetArrayReverseArray) => model.GetArrayReverseArray(),
                nameof(ArrayModelOperations.GetCardinalityArray) => model.GetCardinalityArray(),
                nameof(ArrayModelOperations.GetArrayToStringArray) => model.GetArrayToStringArray(),
                nameof(ArrayModelOperations.GetArrayToStringDelimiter) => model.GetArrayToStringDelimiter(),
                nameof(ArrayModelOperations.GetArrayToStringNullString) => model.GetArrayToStringNullString(),
                nameof(ArrayModelOperations.GetStringToArrayString) => model.GetStringToArrayString(),
                nameof(ArrayModelOperations.GetStringToArrayDelimiter) => model.GetStringToArrayDelimiter(),
                nameof(ArrayModelOperations.GetStringToArrayNullString) => model.GetStringToArrayNullString(),
                _ => throw Unknown(at)
            };
        if (args is [_, SqlTypeDescriptor element] && name == nameof(ArrayModelOperations.GetArrayQuery))
            return RecoverQuery(model, element, at);
        if (name == nameof(ArrayModelOperations.GetArrayFilterPredicate) && args is [_, SqlTypeDescriptor predicateType])
            return predicateType.RuntimeClrType == typeof(int) ? model.GetArrayFilterPredicate(SqlTypes.Define(predicateType, SqlTypes.Int32)) :
                predicateType.RuntimeClrType == typeof(string) ? model.GetArrayFilterPredicate(Text(predicateType)) : throw Unknown(at);
        if (name == nameof(ArrayModelOperations.GetArrayMapMapper) && args is [_, SqlTypeDescriptor from, SqlTypeDescriptor to])
            return from.RuntimeClrType == typeof(int) ? GetMapper(model, SqlTypes.Define(from, SqlTypes.Int32), to, at) :
                from.RuntimeClrType == typeof(string) ? GetMapper(model, Text(from), to, at) : throw Unknown(at);
        if (args.Length != 2) throw Unknown(at);
        if (name == nameof(ArrayModelOperations.WithArrayMapMapper))
            return args[1] switch
            {
                SqlLambda<int, int> mapper => model.WithArrayMapMapper(mapper),
                SqlLambda<int, string> mapper => model.WithArrayMapMapper(mapper),
                SqlLambda<string, int> mapper => model.WithArrayMapMapper(mapper),
                SqlLambda<string, string> mapper => model.WithArrayMapMapper(mapper),
                _ => throw Unknown(at)
            };
        if (name == nameof(ArrayModelOperations.WithArrayFilterPredicate))
            return args[1] switch
            {
                SqlPredicateLambda<int> filter => model.WithArrayFilterPredicate(filter),
                SqlPredicateLambda<string> filter => model.WithArrayFilterPredicate(filter),
                _ => throw Unknown(at)
            };
        return args[1] is null ? ReplaceField<T, string>(name, model, null!, at) :
            Visit(args[1], new FieldReplacement<T>(name, model, at), at);
    }

    private static Field<T> ReplaceField<T, TValue>(string name, Field<T> model, Field<TValue> value, IOperation at) => name switch
    {
        nameof(ArrayModelOperations.WithArrayMapArray) => model.WithArrayMapArray(value),
        nameof(ArrayModelOperations.WithArrayFilterArray) => model.WithArrayFilterArray(value),
        nameof(ArrayModelOperations.WithArrayAppendArray) => model.WithArrayAppendArray(value),
        nameof(ArrayModelOperations.WithArrayAppendAppend) => model.WithArrayAppendAppend(value),
        nameof(ArrayModelOperations.WithArrayPrependPrepend) => model.WithArrayPrependPrepend(value),
        nameof(ArrayModelOperations.WithArrayPrependArray) => model.WithArrayPrependArray(value),
        nameof(ArrayModelOperations.WithArrayConcatArray1) => model.WithArrayConcatArray1(value),
        nameof(ArrayModelOperations.WithArrayConcatArray2) => model.WithArrayConcatArray2(value),
        nameof(ArrayModelOperations.WithArrayGetArray) => model.WithArrayGetArray(value),
        nameof(ArrayModelOperations.WithArrayGetIndex) => model.WithArrayGetIndex(value),
        nameof(ArrayModelOperations.WithArrayReplaceArray) => model.WithArrayReplaceArray(value),
        nameof(ArrayModelOperations.WithArrayReplaceSearch) => model.WithArrayReplaceSearch(value),
        nameof(ArrayModelOperations.WithArrayReplaceReplace) => model.WithArrayReplaceReplace(value),
        nameof(ArrayModelOperations.WithArrayRemoveArray) => model.WithArrayRemoveArray(value),
        nameof(ArrayModelOperations.WithArrayRemoveRemove) => model.WithArrayRemoveRemove(value),
        nameof(ArrayModelOperations.WithArrayReverseArray) => model.WithArrayReverseArray(value),
        nameof(ArrayModelOperations.WithCardinalityArray) => model.WithCardinalityArray(value),
        nameof(ArrayModelOperations.WithArrayToStringArray) => model.WithArrayToStringArray(value),
        nameof(ArrayModelOperations.WithArrayToStringDelimiter) => model.WithArrayToStringDelimiter(value),
        nameof(ArrayModelOperations.WithArrayToStringNullString) => model.WithArrayToStringNullString(value),
        nameof(ArrayModelOperations.WithStringToArrayString) => model.WithStringToArrayString(value),
        nameof(ArrayModelOperations.WithStringToArrayDelimiter) => model.WithStringToArrayDelimiter(value),
        nameof(ArrayModelOperations.WithStringToArrayNullString) => model.WithStringToArrayNullString(value),
        _ => throw Unknown(at)
    };

    private static Condition ReplaceCondition<T>(string name, Condition model, Field<T> value, IOperation at) => name switch
    {
        nameof(ArrayModelOperations.WithArrayAnyMatchArray) => model.WithArrayAnyMatchArray(value),
        nameof(ArrayModelOperations.WithArrayAllMatchArray) => model.WithArrayAllMatchArray(value),
        nameof(ArrayModelOperations.WithArrayNoneMatchArray) => model.WithArrayNoneMatchArray(value),
        nameof(ArrayModelOperations.WithArrayContainsArray) => model.WithArrayContainsArray(value),
        nameof(ArrayModelOperations.WithArrayContainsValue) => model.WithArrayContainsValue(value),
        nameof(ArrayModelOperations.WithArrayOverlapArray1) => model.WithArrayOverlapArray1(value),
        nameof(ArrayModelOperations.WithArrayOverlapArray2) => model.WithArrayOverlapArray2(value),
        _ => throw Unknown(at)
    };

    private static SqlType<string> Text(SqlTypeDescriptor type) => SqlTypes.Define(type,
        type.Nullability == SqlNullability.Nullable ? SqlTypes.NullableText! : SqlTypes.Text);

    private static object GetMapper<T, TSource>(Field<T> model, SqlType<TSource> from, SqlTypeDescriptor to, IOperation at) =>
        to.RuntimeClrType == typeof(int) ? model.GetArrayMapMapper(from, SqlTypes.Define(to, SqlTypes.Int32)) :
        to.RuntimeClrType == typeof(string) ? model.GetArrayMapMapper(from, Text(to)) : throw Unknown(at);

    private static SqlPredicateLambda<T> GetPredicate<T>(string name, Condition model, SqlType<T> type, IOperation at) => name switch
    {
        nameof(ArrayModelOperations.GetArrayAllMatchPredicate) => model.GetArrayAllMatchPredicate(type),
        nameof(ArrayModelOperations.GetArrayAnyMatchPredicate) => model.GetArrayAnyMatchPredicate(type),
        nameof(ArrayModelOperations.GetArrayNoneMatchPredicate) => model.GetArrayNoneMatchPredicate(type),
        _ => throw Unknown(at)
    };

    private static Condition SetPredicate<T>(string name, Condition model, SqlPredicateLambda<T> body, IOperation at) => name switch
    {
        nameof(ArrayModelOperations.WithArrayAllMatchPredicate) => model.WithArrayAllMatchPredicate(body),
        nameof(ArrayModelOperations.WithArrayAnyMatchPredicate) => model.WithArrayAnyMatchPredicate(body),
        nameof(ArrayModelOperations.WithArrayNoneMatchPredicate) => model.WithArrayNoneMatchPredicate(body),
        _ => throw Unknown(at)
    };

    private static Query<object> RecoverQuery<T>(Field<T> model, SqlTypeDescriptor element, IOperation at)
    {
        Query<object> Read<TElement>(SqlType<TElement> type) =>
            StructuralSqlOperand.PreserveShape(model.GetArrayQuery(SqlTypes.Define(element, type)));
        return (element.Id.Value, element.Nullability) switch
        {
            ("int16", SqlNullability.NonNull) => Read(SqlTypes.Int16),
            ("int16", SqlNullability.Nullable) => Read(SqlTypes.NullableInt16),
            ("int32", SqlNullability.NonNull) => Read(SqlTypes.Int32),
            ("int32", SqlNullability.Nullable) => Read(SqlTypes.NullableInt32),
            ("int64", SqlNullability.NonNull) => Read(SqlTypes.Int64),
            ("int64", SqlNullability.Nullable) => Read(SqlTypes.NullableInt64),
            ("float32", SqlNullability.NonNull) => Read(SqlTypes.Float32),
            ("float32", SqlNullability.Nullable) => Read(SqlTypes.NullableFloat32),
            ("float64", SqlNullability.NonNull) => Read(SqlTypes.Float64),
            ("float64", SqlNullability.Nullable) => Read(SqlTypes.NullableFloat64),
            ("decimal", SqlNullability.NonNull) => Read(SqlTypes.Decimal),
            ("decimal", SqlNullability.Nullable) => Read(SqlTypes.NullableDecimal),
            ("boolean", SqlNullability.NonNull) => Read(SqlTypes.Boolean),
            ("boolean", SqlNullability.Nullable) => Read(SqlTypes.NullableBoolean),
            ("text", SqlNullability.NonNull) => Read(SqlTypes.Text),
            ("text", SqlNullability.Nullable) => Read(SqlTypes.NullableText),
            _ => throw Unknown(at)
        };
    }

    internal static IField RecoverField(SqlFieldOperand operand, SqlTypeDescriptor requested, IOperation at)
    {
        IField Read<T>(SqlType<T> type) => operand.AsField(SqlTypes.Define(requested, type));
        return (requested.Id.Value, requested.Nullability) switch
        {
            ("int16", SqlNullability.NonNull) => Read(SqlTypes.Int16),
            ("int16", SqlNullability.Nullable) => Read(SqlTypes.NullableInt16),
            ("int32", SqlNullability.NonNull) => Read(SqlTypes.Int32),
            ("int32", SqlNullability.Nullable) => Read(SqlTypes.NullableInt32),
            ("int64", SqlNullability.NonNull) => Read(SqlTypes.Int64),
            ("int64", SqlNullability.Nullable) => Read(SqlTypes.NullableInt64),
            ("float32", SqlNullability.NonNull) => Read(SqlTypes.Float32),
            ("float32", SqlNullability.Nullable) => Read(SqlTypes.NullableFloat32),
            ("float64", SqlNullability.NonNull) => Read(SqlTypes.Float64),
            ("float64", SqlNullability.Nullable) => Read(SqlTypes.NullableFloat64),
            ("decimal", SqlNullability.NonNull) => Read(SqlTypes.Decimal),
            ("decimal", SqlNullability.Nullable) => Read(SqlTypes.NullableDecimal),
            ("boolean", SqlNullability.NonNull) => Read(SqlTypes.Boolean),
            ("boolean", SqlNullability.Nullable) => Read(SqlTypes.NullableBoolean),
            ("json", SqlNullability.NonNull) => Read(Sql.JsonType),
            ("json", SqlNullability.Nullable) => Read(Sql.NullableJsonType),
            ("pg.jsonb", SqlNullability.NonNull) => Read(Sql.JsonbType),
            ("pg.jsonb", SqlNullability.Nullable) => Read(Sql.NullableJsonbType),
            ("text", SqlNullability.NonNull) => Read(SqlTypes.Text),
            ("text", SqlNullability.Nullable) => Read(SqlTypes.NullableText),
            _ => throw Unknown(at)
        };
    }

    private static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The array operand requires a closed SQL value and a known element descriptor.");
}
