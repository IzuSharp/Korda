namespace Korda.Orm;

/// <summary>Reads the complete typed operand tuples of table samples and SQL/JSON path operations.</summary>
public static class StructuredOperatorModels
{
    /// <summary>Inspects the five table sampling operands, including a missing method, unit or repeatability seed.</summary>
    public static SqlOperatorModel<(TableLike Table, Field<TSize> Size, SampleMethod? Method, SampleSizeType? Unit,
        Field<TSeed>? Seed), SampleTable> GetSampleOperator<TSize, TSeed>(this SampleTable sample,
        SqlType<TSize> sizeType, SqlType<TSeed> seedType)
    {
        ArgumentNullException.ThrowIfNull(sample);
        return new((sample.GetTable(), sample.GetSize().AsField(sizeType), sample.GetMethod(), sample.GetSizeType(),
            sample.GetSeed()?.AsField(seedType)), static args => new(args.Table, args.Size, args.Method, args.Unit, args.Seed));
    }

    /// <summary>Inspects JSON_QUERY's base type, document, path, two outcomes and optional result type.</summary>
    public static SqlOperatorModel<(SqlType<TBase> Base, Field<TDocument> Document, Field<TPath> Path,
        JsonPathOutcome OnEmpty, JsonPathOutcome OnError, SqlType<TResult>? Returning), Field<TResult>>
        GetJsonQueryOperator<TResult, TBase, TDocument, TPath>(this Field<TResult> value,
            SqlType<TBase> baseType, SqlType<TDocument> documentType, SqlType<TPath> pathType)
    {
        var document = value.GetJsonQueryJson().AsField(documentType);
        var path = value.GetJsonQueryPath().AsField(pathType);
        var prototype = (JsonConstructionNode)value.Node;
        RequireBase(prototype, baseType.Descriptor);
        var resultType = value.Type;
        return new((baseType, document, path, value.GetJsonOnEmpty(), value.GetJsonOnError(),
            value.GetJsonReturning() is null ? null : resultType), args =>
                Path(prototype, resultType, args.Base, args.Document, args.Path, args.Returning)
                    .WithJsonOnEmpty(args.OnEmpty).WithJsonOnError(args.OnError));
    }

    /// <summary>Inspects JSON_VALUE and keeps the two stored defaults independently of their active policies.</summary>
    public static SqlOperatorModel<(SqlType<TBase> Base, Field<TDocument> Document, Field<TPath> Path,
        JsonPathOutcome OnEmpty, JsonPathOutcome OnError, Field<TResult>? EmptyDefault, Field<TResult>? ErrorDefault,
        SqlType<TResult>? Returning), Field<TResult>>
        GetJsonValueOperator<TResult, TBase, TDocument, TPath>(this Field<TResult> value,
            SqlType<TBase> baseType, SqlType<TDocument> documentType, SqlType<TPath> pathType)
    {
        var document = value.GetJsonValueJson().AsField(documentType);
        var path = value.GetJsonValuePath().AsField(pathType);
        var prototype = (JsonConstructionNode)value.Node;
        RequireBase(prototype, baseType.Descriptor);
        var resultType = value.Type;
        return new((baseType, document, path, value.GetJsonOnEmpty(), value.GetJsonOnError(),
            value.GetJsonOnEmptyDefault()?.AsField(resultType), value.GetJsonOnErrorDefault()?.AsField(resultType),
            value.GetJsonReturning() is null ? null : resultType), args =>
                Path(prototype, resultType, args.Base, args.Document, args.Path, args.Returning)
                    .WithJsonOnEmptyDefault(args.EmptyDefault).WithJsonOnErrorDefault(args.ErrorDefault)
                    .WithJsonOnEmpty(args.OnEmpty).WithJsonOnError(args.OnError));
    }

    private static void RequireBase(JsonConstructionNode prototype, SqlTypeDescriptor type)
    {
        if (prototype.BaseType != type) throw SqlSemanticBuilder.TypeMismatch("Json.Operator.BaseType");
    }

    private static Field<TResult> Path<TResult, TBase, TDocument, TPath>(JsonConstructionNode prototype, SqlType<TResult> result,
        SqlType<TBase> baseType, Field<TDocument> document, Field<TPath> path, SqlType<TResult>? returning)
    {
        ArgumentNullException.ThrowIfNull(baseType);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(path);
        if (SqlSemanticBuilder.RelationalFieldType(prototype.Arguments[0]) != document.TypeDescriptor ||
            SqlSemanticBuilder.RelationalFieldType(prototype.Arguments[1]) != path.TypeDescriptor)
            throw SqlSemanticBuilder.TypeMismatch("Json.Operator.Arguments");
        if (returning is null && result.Descriptor != baseType.Descriptor)
            throw SqlSemanticBuilder.TypeMismatch("Json.Operator.Returning");
        var effective = returning ?? result;
        var call = SqlSemanticBuilder.DocumentCall(prototype.Operation, [], [document.Node, path.Node], effective.Descriptor) with
        {
            BaseType = prototype.BaseType, Returning = returning?.Descriptor, Wrapper = prototype.Wrapper
        };
        return new Field<TResult>(effective, call, ParameterValues.MergeCaptured(document.Captured, path.Captured)).WithJsonBaseType(baseType);
    }
}
