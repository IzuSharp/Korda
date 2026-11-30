using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The volatility promised by the database declaration of a user-defined routine.</summary>
public enum RoutineVolatility
{
    /// <summary>The routine is deterministic and has no side effects.</summary>
    Immutable,
    /// <summary>The result is stable within one statement.</summary>
    StablePerStatement,
    /// <summary>The result can change between evaluations.</summary>
    Volatile,
    /// <summary>No volatility guarantee has been established.</summary>
    Unknown
}

/// <summary>The database name, complete SQL signature and capability required to call a routine.</summary>
public sealed class SqlFunctionSignature<T>
{
    /// <summary>The quoted database identifier segments.</summary>
    public SqlName Name { get; }
    /// <summary>The SQL type and carrier returned by the routine.</summary>
    public SqlType<T> Result { get; }
    /// <summary>The exact SQL types expected in argument order.</summary>
    public ImmutableArray<SqlTypeDescriptor> ParameterTypes { get; }
    /// <summary>The identity under which the selected profile declares this routine.</summary>
    public string CapabilityId { get; }
    /// <summary>The declared stability of a call.</summary>
    public RoutineVolatility Volatility { get; }

    /// <summary>Declares a SQL routine without discovering CLR methods, codecs or database metadata.</summary>
    public SqlFunctionSignature(SqlName name, SqlType<T> result, string capabilityId,
        RoutineVolatility volatility, params SqlTypeDescriptor[] parameterTypes)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(parameterTypes);
        if (string.IsNullOrWhiteSpace(capabilityId) || !Enum.IsDefined(volatility) || parameterTypes.Any(p => p is null))
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(parameterTypes), "A routine requires a capability, volatility and complete signature.");
        Name = name;
        Result = result;
        CapabilityId = capabilityId;
        Volatility = volatility;
        ParameterTypes = [.. parameterTypes];
    }
}

public static partial class Sql
{
    /// <summary>Calls a declared scalar SQL routine using its ordered typed arguments.</summary>
    public static Field<T> Function<T>(SqlFunctionSignature<T> routine, params IField[] arguments) =>
        Routine(routine, FunctionCategory.Scalar, false, arguments);

    /// <summary>Calls a declared SQL aggregate over all matching input rows.</summary>
    public static Field<T> Aggregate<T>(SqlFunctionSignature<T> routine, params IField[] arguments) =>
        Routine(routine, FunctionCategory.Aggregate, false, arguments);

    /// <summary>Calls a declared SQL aggregate over distinct input tuples.</summary>
    public static Field<T> AggregateDistinct<T>(SqlFunctionSignature<T> routine, params IField[] arguments) =>
        Routine(routine, FunctionCategory.Aggregate, true, arguments);

    private static Field<T> Routine<T>(SqlFunctionSignature<T> routine, FunctionCategory category, bool distinct, IField[] arguments)
    {
        ArgumentNullException.ThrowIfNull(routine);
        ArgumentNullException.ThrowIfNull(arguments);
        var (nodes, types, captures) = DocumentArguments.Freeze(arguments);
        var call = SqlSemanticBuilder.DeclaredRoutine(routine.Name, category, distinct, routine.ParameterTypes, routine.Result.Descriptor,
            nodes, types, (SqlVolatility)routine.Volatility, routine.CapabilityId);
        return new(routine.Result, call, captures);
    }
}

internal static partial class SqlSemanticBuilder
{
    // Public jOOQ 3.21.10 DSL.function, DSL.aggregate and DSL.aggregateDistinct
    // (3c58109e7ab69772de75e640852935ee7e284177). The frozen signature and capability
    // replace late SQL type discovery; the renderer quotes each database name segment.
    internal static NamedFunctionNode DeclaredRoutine(SqlName name, FunctionCategory category, bool distinct,
        ImmutableArray<SqlTypeDescriptor> parameters, SqlTypeDescriptor result, ImmutableArray<SqlNode> arguments,
        ImmutableArray<SqlTypeDescriptor> argumentTypes, SqlVolatility volatility, string capability)
    {
        if (arguments.Length != parameters.Length || !parameters.SequenceEqual(argumentTypes))
            throw new KordaOrmException("KORM-TYPE-003", "Function", "SQL routine arguments do not match the declared signature.");
        if (distinct && (category != FunctionCategory.Aggregate || arguments.IsEmpty))
            throw new KordaOrmException("KORM-QUERY-004", "AggregateDistinct", "A distinct aggregate requires at least one input.");
        return NamedFunction(name, category, parameters, result, arguments, volatility, capability) with { Distinct = distinct };
    }
}

internal static class DocumentArguments
{
    internal static void RequireFallbacks(JsonConstructionNode node, SqlTypeDescriptor result)
    {
        Validate(node.OnEmpty);
        Validate(node.OnError);
        void Validate(DocumentOutcome outcome)
        {
            if (outcome.Policy == DocumentOnOutcome.Value &&
                (outcome.DefaultValue == null || SqlSemanticBuilder.RelationalFieldType(outcome.DefaultValue) != result))
                throw SqlSemanticBuilder.TypeMismatch("Json.Default");
        }
    }

    internal static ParameterValues WithoutFallback(JsonConstructionNode node, bool empty, ParameterValues source)
    {
        var retained = empty ? node with { OnEmpty = node.OnEmpty with { DefaultValue = null } }
            : node with { OnError = node.OnError with { DefaultValue = null } };
        return ModelCaptures.From(source, [retained]);
    }

    internal static (ImmutableArray<SqlNode> Nodes, ImmutableArray<SqlTypeDescriptor> Types, ParameterValues Captured)
        Freeze(IEnumerable<IField> arguments)
    {
        var nodes = ImmutableArray.CreateBuilder<SqlNode>();
        var types = ImmutableArray.CreateBuilder<SqlTypeDescriptor>();
        var captured = ParameterValues.Empty;
        foreach (var field in arguments)
        {
            var payload = QueryProjection.Payload(field);
            nodes.Add(payload.Node);
            types.Add(field.TypeDescriptor);
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        return (nodes.ToImmutable(), types.ToImmutable(), captured);
    }
}
