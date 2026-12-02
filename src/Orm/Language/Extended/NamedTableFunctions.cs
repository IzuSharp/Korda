using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The parameter types and ordered record fields returned by a database set-returning function.</summary>
public sealed class SqlTableFunctionSignature<TRow>
{
    internal TableRoutineDeclaration Declaration { get; }

    /// <summary>Declares a function without executing SQL or discovering database metadata.</summary>
    public SqlTableFunctionSignature(SqlName name, SqlRecordType<TRow> result, string capabilityId,
        RoutineVolatility volatility, params SqlTypeDescriptor[] parameterTypes)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(parameterTypes);
        if (string.IsNullOrWhiteSpace(capabilityId) || !Enum.IsDefined(volatility) || parameterTypes.Any(t => t is null))
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(parameterTypes), "A table function requires a capability, volatility and complete parameter types.");
        var columns = QueryProjection.Create<TRow>(result.Fields.ToArray(), ordinalAliases: false).Shape.Columns;
        if (columns.Select(column => column.Alias).Distinct(StringComparer.Ordinal).Count() != columns.Length)
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(result), "The declared output column names must be distinct.");
        Declaration = new(name, [.. parameterTypes], columns, (SqlVolatility)volatility, capabilityId);
    }

    /// <summary>Applies the set-returning function to SQL fields in parameter order.</summary>
    public SqlTableFunctionCall<TRow> Call(params IField[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var (nodes, types, captures) = DocumentArguments.Freeze(arguments);
        if (!types.SequenceEqual(Declaration.ParameterTypes))
            throw new KordaOrmException("KORM-TYPE-003", "FunctionTable", "SQL arguments do not match the declared table function signature.");
        return new(Declaration, nodes, captures);
    }
}

/// <summary>An unevaluated function call whose SQL result has an ordered record shape.</summary>
public sealed class SqlTableFunctionCall<TRow>
{
    internal TableRoutineDeclaration Declaration { get; }
    internal ImmutableArray<SqlNode> Arguments { get; }
    internal ParameterValues Captured { get; }

    internal SqlTableFunctionCall(TableRoutineDeclaration declaration, ImmutableArray<SqlNode> arguments, ParameterValues captured) =>
        (Declaration, Arguments, Captured) = (declaration, arguments, captured);
}

public static partial class Sql
{
    // jOOQ DSL.unnest0 dispatches a Result-valued function to FunctionTable at 3c58109e7ab69772de75e640852935ee7e284177.
    /// <summary>Uses the rows returned by a declared set-returning function as a table source.</summary>
    public static TableFunction Unnest<TRow>(SqlTableFunctionCall<TRow> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var declaration = result.Declaration;
        var node = SqlSemanticBuilder.TableFunction(declaration.Name, TableFunctionKind.Named, result.Arguments,
            declaration.Columns, false, null, false, declaration.Name.Segments[^1], RelationId.Allocate(), "relation.function-table");
        return new(node with { Routine = declaration }, result.Captured);
    }
}
