using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralArrayLambdas
{
    internal sealed record Callback(ITypeSymbol Result, Func<IField, object?> Evaluate)
    {
        internal Field<TResult> Field<TResult>(IField argument, IOperation at) =>
            Evaluate(argument) as Field<TResult> ?? throw Unknown(at);

        internal Condition Predicate(IField argument, IOperation at) =>
            Evaluate(argument) as Condition ?? throw Unknown(at);

        internal bool IsPredicate => Result is INamedTypeSymbol { Name: nameof(Condition), Arity: 0 } type &&
            type.ContainingAssembly.Name == "Korda.Orm.Contracts";
    }

    internal static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The array operation requires a closed lexical SQL lambda.");

    internal static object? Apply(string owner, string name, object?[] args, IOperation at)
    {
        if (owner == nameof(ArrayModelOperations)) return StructuralArrayModel.Apply(name, args, at);
        if (owner != nameof(Sql)) throw Unknown(at);
        if (name is nameof(Sql.Lambda) or nameof(Sql.Variable))
        {
            if (args is [string variable, SqlTypeDescriptor declared, ..])
                return StructuralArrayType.Create(declared, at).DeclareLambda(name, variable, args, at);
            if (args is [IField field, var body])
                return StructuralFieldDispatch.Visit(field, new MakeLambda(body, at), at) ?? throw Unknown(at);
            throw Unknown(at);
        }
        if (args is [StructuralArrayType source, var array, ..])
            return source.ApplyLambda(name, array, args, at);
        throw Unknown(at);
    }

    internal static object Declare<T>(string name, string variable, SqlType<T> type, object?[] args, IOperation at)
    {
        var field = Sql.Variable(variable, type);
        if (name == nameof(Sql.Variable) && args.Length == 2) return field;
        if (name != nameof(Sql.Lambda) || args is not [_, _, Callback callback]) throw Unknown(at);
        return Make(field, callback.Evaluate(field), at);
    }

    private sealed record MakeLambda(object? Body, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> variable) => Make(variable, Body, At);
    }

    private static object Make<T>(Field<T> variable, object? body, IOperation at) => body is Condition condition
        ? Sql.Lambda(variable, condition)
        : StructuralFieldDispatch.Visit(body, new MapResult<T>(variable), at) ?? throw Unknown(at);

    private sealed record MapResult<T>(Field<T> Variable) : IStructuralFieldOperation
    {
        public object Run<TResult>(Field<TResult> result) => Sql.Lambda(Variable, result);
    }

    internal static object OnArray<T>(string name, SqlArrayType<SqlArray<T>, T> source, Field<SqlArray<T>> array,
        object?[] args, IOperation at)
    {
        if (name == nameof(Sql.ArrayMap) && args is [_, _, StructuralArrayType result, var mapper])
            return result.MapFrom(source, array, mapper, at);
        if (args is [_, _, Callback callback] && callback.IsPredicate)
        {
            Func<Field<T>, Condition> evaluate = argument => callback.Predicate(argument, at);
            return name switch
            {
                nameof(Sql.ArrayFilter) => Sql.ArrayFilter(source, array, evaluate),
                nameof(Sql.ArrayAnyMatch) => Sql.ArrayAnyMatch(source, array, evaluate),
                nameof(Sql.ArrayAllMatch) => Sql.ArrayAllMatch(source, array, evaluate),
                nameof(Sql.ArrayNoneMatch) => Sql.ArrayNoneMatch(source, array, evaluate),
                _ => throw Unknown(at)
            };
        }
        if (args is [_, _, SqlPredicateLambda<T> predicate])
            return name switch
            {
                nameof(Sql.ArrayFilter) => Sql.ArrayFilter(source, array, predicate),
                nameof(Sql.ArrayAnyMatch) => Sql.ArrayAnyMatch(source, array, predicate),
                nameof(Sql.ArrayAllMatch) => Sql.ArrayAllMatch(source, array, predicate),
                nameof(Sql.ArrayNoneMatch) => Sql.ArrayNoneMatch(source, array, predicate),
                _ => throw Unknown(at)
            };
        throw Unknown(at);
    }

    internal static Field<SqlArray<TResult>> Map<T, TResult>(SqlArrayType<SqlArray<T>, T> source, Field<SqlArray<T>> array,
        SqlArrayType<SqlArray<TResult>, TResult> result, object? mapper, IOperation at) => mapper switch
    {
        SqlLambda<T, TResult> declared => Sql.ArrayMap(source, array, result, declared),
        Callback callback => Sql.ArrayMap(source, array, result, x => callback.Field<TResult>(x, at)),
        _ => throw Unknown(at)
    };

    internal static object ReadProperty(string name, object? lambda, IOperation at) => lambda switch
    {
        SqlLambda<int, int> mapped => Part(name, mapped, at),
        SqlLambda<int, string> mapped => Part(name, mapped, at),
        SqlLambda<string, int> mapped => Part(name, mapped, at),
        SqlLambda<string, string> mapped => Part(name, mapped, at),
        SqlPredicateLambda<int> predicate => PredicatePart(name, predicate, at),
        SqlPredicateLambda<string> predicate => PredicatePart(name, predicate, at),
        _ => throw Unknown(at)
    };

    private static object Part<T, TResult>(string name, SqlLambda<T, TResult> model, IOperation at) => name switch
    {
        "get_Argument" => model.Argument,
        "get_Result" => model.Result,
        _ => throw Unknown(at)
    };

    private static object PredicatePart<T>(string name, SqlPredicateLambda<T> model, IOperation at) => name switch
    {
        "get_Argument" => model.Argument,
        "get_Result" => model.Result,
        _ => throw Unknown(at)
    };

    internal static Condition Compare(string name, object?[] operands, IOperation at) => operands switch
    {
        [Field<int> left, Field<int> right] => Compare(name, left, right, at),
        [Field<string> left, Field<string> right] => Compare(name, left, right, at),
        _ => throw Unknown(at)
    };

    private static Condition Compare<T>(string name, Field<T> left, Field<T> right, IOperation at) => name switch
    {
        "Eq" => left.Eq(right),
        "Ne" => left.Ne(right),
        "Lt" => left.Lt(right),
        "Le" => left.Le(right),
        "Gt" => left.Gt(right),
        "Ge" => left.Ge(right),
        _ => throw Unknown(at)
    };
}
