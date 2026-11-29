using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Calls the named routine after matching the structural identifier to its declaration.</summary>
    public static Field<T> Function<T>(SqlName name, SqlFunctionSignature<T> declaration, params IField[] arguments) =>
        Function(CheckRoutineName(name, declaration), arguments);
    /// <summary>Calls a routine identified by a single quoted name.</summary>
    public static Field<T> Function<T>(string name, SqlFunctionSignature<T> declaration, params IField[] arguments) =>
        Function(new SqlName([name]), declaration, arguments);
    /// <summary>Calls the declared routine with an ordered sequence of SQL arguments.</summary>
    public static Field<T> Function<T>(SqlName name, SqlFunctionSignature<T> declaration, IEnumerable<IField> arguments) =>
        Function(name, declaration, arguments.ToArray());
    /// <summary>Calls a named routine with an ordered sequence of SQL arguments.</summary>
    public static Field<T> Function<T>(string name, SqlFunctionSignature<T> declaration, IEnumerable<IField> arguments) =>
        Function(new SqlName([name]), declaration, arguments.ToArray());
    /// <summary>Evaluates a named aggregate using the declared SQL signature.</summary>
    public static Field<T> Aggregate<T>(SqlName name, SqlFunctionSignature<T> declaration, params IField[] arguments) =>
        Aggregate(CheckRoutineName(name, declaration), arguments);
    /// <summary>Evaluates an aggregate identified by a single quoted name.</summary>
    public static Field<T> Aggregate<T>(string name, SqlFunctionSignature<T> declaration, params IField[] arguments) =>
        Aggregate(new SqlName([name]), declaration, arguments);
    /// <summary>Evaluates a named aggregate over distinct input tuples.</summary>
    public static Field<T> AggregateDistinct<T>(SqlName name, SqlFunctionSignature<T> declaration, params IField[] arguments) =>
        AggregateDistinct(CheckRoutineName(name, declaration), arguments);
    /// <summary>Evaluates a single-name aggregate over its distinct input tuples.</summary>
    public static Field<T> AggregateDistinct<T>(string name, SqlFunctionSignature<T> declaration, params IField[] arguments) =>
        AggregateDistinct(new SqlName([name]), declaration, arguments);

    private static SqlFunctionSignature<T> CheckRoutineName<T>(SqlName name, SqlFunctionSignature<T> declaration)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(declaration);
        if (!name.Segments.SequenceEqual(declaration.Name.Segments, StringComparer.Ordinal))
            throw new KordaOrmException("KORM-SCOPE-001", "Function.Name", "The supplied name differs from the declared SQL routine.");
        return declaration;
    }
}

/// <summary>Reads the frozen arguments of a declared SQL routine.</summary>
public static class RoutineModelOperations
{
    /// <summary>Returns the routine's scalar operands in signature order, each with its own captured slots.</summary>
    public static ImmutableArray<SqlFieldOperand> GetFunctionArguments<T>(this Field<T> model) =>
        model.Node is NamedFunctionNode { Category: FunctionCategory.Scalar } function
            ? [.. function.Arguments.Select(n => new SqlFieldOperand(n, model.Captured))]
            : throw new KordaOrmException("KORM-QUERY-004", "Function.Arguments", "The expression is not a declared scalar routine.");
}
