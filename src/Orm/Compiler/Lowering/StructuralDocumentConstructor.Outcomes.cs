using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static partial class StructuralDocumentConstructor
{
    internal interface IDefaultStep { object Complete(string method); }
    private sealed record DefaultStep<T>(JsonValueDefaultStep<T> Step) : IDefaultStep
    {
        public object Complete(string method) => method == nameof(JsonValueDefaultStep<T>.OnEmpty) ? Step.OnEmpty() : Step.OnError();
    }

    internal static object? Outcome(string method, object?[] args, IOperation at) =>
        StructuralFieldDispatch.Visit(args[0], new OutcomeOperation(method, args, at), at);

    private sealed record OutcomeOperation(string Method, object?[] Arguments, IOperation At) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> field) => (Method, Arguments) switch
        {
            (nameof(Sql.Returning), [_, SqlTypeDescriptor type]) => WithType(type, new ResultType<T>(field, Clear: false), At),
            (nameof(JsonModelOperations.WithoutJsonReturning), [_, SqlTypeDescriptor type]) => WithType(type, new ResultType<T>(field, Clear: true), At),
            (nameof(JsonModelOperations.GetJsonReturning), [_]) => field.GetJsonReturning(),
            (nameof(JsonModelOperations.GetJsonOnEmpty), [_]) => field.GetJsonOnEmpty(),
            (nameof(JsonModelOperations.GetJsonOnError), [_]) => field.GetJsonOnError(),
            (nameof(JsonModelOperations.WithJsonOnEmpty), [_, JsonPathOutcome policy]) => field.WithJsonOnEmpty(policy),
            (nameof(JsonModelOperations.WithJsonOnError), [_, JsonPathOutcome policy]) => field.WithJsonOnError(policy),
            (nameof(JsonModelOperations.GetJsonOnEmptyDefault), [_]) => field.GetJsonOnEmptyDefault(),
            (nameof(JsonModelOperations.GetJsonOnErrorDefault), [_]) => field.GetJsonOnErrorDefault(),
            (nameof(JsonModelOperations.WithJsonOnEmptyDefault), [_, Field<T> fallback]) => field.WithJsonOnEmptyDefault(fallback),
            (nameof(JsonModelOperations.WithJsonOnErrorDefault), [_, Field<T> fallback]) => field.WithJsonOnErrorDefault(fallback),
            (nameof(JsonModelOperations.WithJsonOnEmptyDefault), [_, null]) => field.WithJsonOnEmptyDefault(null),
            (nameof(JsonModelOperations.WithJsonOnErrorDefault), [_, null]) => field.WithJsonOnErrorDefault(null),
            (nameof(Sql.NullOnEmpty), [_]) => field.NullOnEmpty(),
            (nameof(Sql.ErrorOnEmpty), [_]) => field.ErrorOnEmpty(),
            (nameof(Sql.NullOnError), [_]) => field.NullOnError(),
            (nameof(Sql.ErrorOnError), [_]) => field.ErrorOnError(),
            (nameof(Sql.DefaultOnEmpty), [_, Field<T> fallback]) => field.DefaultOnEmpty(fallback),
            (nameof(Sql.DefaultOnError), [_, Field<T> fallback]) => field.DefaultOnError(fallback),
            (nameof(Sql.Default), [_, Field<T> fallback]) => new DefaultStep<T>(field.Default(fallback)),
            _ => throw Unknown(At)
        };
    }

    private sealed record ResultType<TSource>(Field<TSource> Field, bool Clear) : ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Clear ? Field.WithoutJsonReturning(type) : Field.Returning(type);
    }
}
