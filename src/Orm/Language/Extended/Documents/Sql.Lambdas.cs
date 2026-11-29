using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A typed SQL lambda with one lexical variable and an immutable field-valued body.</summary>
public sealed class SqlLambda<T, TResult>
{
    /// <summary>The symbolic variable of the SQL expression.</summary>
    public Field<T> Argument { get; }
    /// <summary>The typed SQL result of applying this expression to its symbolic variable.</summary>
    public Field<TResult> Result { get; }
    internal SQLLambdaNode Node { get; }
    internal SqlLambda(Field<T> argument, Field<TResult> result) =>
        (Argument, Result, Node) = (argument, result, SqlSemanticBuilder.LambdaBody(argument.Node, result.Node, result.TypeDescriptor));
}

/// <summary>A typed SQL lambda whose body is a predicate and can evaluate to UNKNOWN.</summary>
public sealed class SqlPredicateLambda<T>
{
    /// <summary>The symbolic variable of the SQL predicate.</summary>
    public Field<T> Argument { get; }
    /// <summary>The frozen predicate, including its SQL three-valued semantics.</summary>
    public Condition Result { get; }
    internal SQLLambdaNode Node { get; }
    internal SqlPredicateLambda(Field<T> argument, Condition result) =>
        (Argument, Result, Node) = (argument, result, SqlSemanticBuilder.LambdaBody(argument.Node, result.Node, SqlTypes.NullableBoolean.Descriptor));
}

public static partial class Sql
{
    /// <summary>Creates a fresh, typed SQL variable for the explicit lambda construction API.</summary>
    public static Field<T> Variable<T>(string name, SqlType<T> type)
    {
        var variable = SqlSemanticBuilder.DeclareVariable(SqlName.Segment(name), type.Descriptor);
        return new(type, new SqlVariableNode(variable.Id, variable.Type) { DeclaredName = variable.Name }, ParameterValues.Empty);
    }

    /// <summary>Forms a SQL expression lambda from a declared variable and a completed SQL field.</summary>
    public static SqlLambda<T, TResult> Lambda<T, TResult>(Field<T> variable, Field<TResult> result) => new(variable, result);

    /// <summary>Forms a SQL predicate lambda from a declared variable and a completed condition.</summary>
    public static SqlPredicateLambda<T> Lambda<T>(Field<T> variable, Condition result) => new(variable, result);

    /// <summary>Invokes the construction callback once to freeze its field-valued SQL body.</summary>
    public static SqlLambda<T, TResult> Lambda<T, TResult>(string name, SqlType<T> type, Func<Field<T>, Field<TResult>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var variable = Variable(name, type);
        return Lambda(variable, build(variable));
    }

    /// <summary>Invokes the construction callback once to freeze its SQL predicate.</summary>
    public static SqlPredicateLambda<T> Lambda<T>(string name, SqlType<T> type, Func<Field<T>, Condition> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var variable = Variable(name, type);
        return Lambda(variable, build(variable));
    }
}

internal static partial class SqlSemanticBuilder
{
    private static int nextVariable;

    internal static SqlVariable DeclareVariable(string name, SqlTypeDescriptor type) =>
        new(new SqlVariableId(Interlocked.Increment(ref nextVariable)), name, type);

    // jOOQ LambdaImpl1.$arg1/$result, version 3.21.10, commit 3c58109e7ab69772de75e640852935ee7e284177.
    // Lexical IDs are scoped by the binder. Independent C# captures remain typed slots.
    internal static SQLLambdaNode LambdaBody(SqlNode parameter, SqlNode body, SqlTypeDescriptor resultType)
    {
        if (parameter is not SqlVariableNode variable)
            throw new KordaOrmException("KORM-SCOPE-001", "Lambda", "A SQL lambda requires a declared variable.");
        var seen = new HashSet<SlotId>();
        var captures = ImmutableArray.CreateBuilder<SlotId>();
        Visit(body);
        return SqlLambda([new(variable.Id, variable.DeclaredName ?? "v", variable.Type)], body, captures.ToImmutable(), resultType);

        void Visit(SqlNode child)
        {
            SlotId? id = child switch { ParameterNode p => p.Slot, InNode list => list.ListSlot, _ => null };
            if (id is SlotId slot && seen.Add(slot)) captures.Add(slot);
            foreach (var nested in QueryExpressions.Children(child)) Visit(nested);
        }
    }
}
