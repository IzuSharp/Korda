using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static Query<DynamicRecord>? ReadTableRow(ILocalReferenceOperation source, KnownMethodMatcher matcher) =>
        ReadTableRowDeclaration(source, matcher)?.Query();

    internal static SqlTableRow<DynamicRecord>? ReadTableRowDeclaration(ILocalReferenceOperation source, KnownMethodMatcher matcher)
    {
        try
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            return RetainedLocal(source, matcher, bindings) as SqlTableRow<DynamicRecord>;
        }
        catch (UnprovenOperand) { return null; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { return null; }
    }

    internal static bool TableCollection(IMethodSymbol method) => method.ContainingAssembly.Name == "Korda.Orm.Language" &&
        (method.ContainingType is { Name: "SqlTableRow", Arity: 1 } && method.Name == nameof(SqlTableRow<int>.AsMultiset) ||
         method.ContainingType.Name == nameof(Sql) && method.Name == nameof(Sql.Multiset) &&
             method.Parameters is [{ Type: INamedTypeSymbol { Name: "SqlTableRow", Arity: 1 } }]);

    internal static string? DeclaredBagAlias(IArgumentOperation argument, KnownMethodMatcher matcher, out string reason)
    {
        try
        {
            reason = string.Empty;
            return BagAlias(argument, matcher, ImmutableArray.CreateBuilder<MethodBinding>());
        }
        catch (UnprovenOperand) { reason = "ORMPC004"; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { reason = "ORMPC008"; }
        return null;
    }

    private static string BagAlias(IArgumentOperation a, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        string alias = a.Parameter!.Type.Name switch
        {
            nameof(SqlName) => Sql.ColumnSegment(Name(a.Value, matcher, bindings) ?? throw new UnprovenOperand()),
            nameof(IField) => Sql.ColumnName(ClosedField(a.Value, matcher, bindings)),
            _ when a.Parameter.Type.SpecialType == SpecialType.System_String => Text(a.Value),
            _ => throw new UnprovenOperand()
        };
        _ = Sql.One().As(alias);
        return alias;
    }

    internal static RetainedTableBag? ReadTableBag(IInvocationOperation call, KnownMethodMatcher matcher, out string reason)
    {
        reason = "ORMPC003";
        if (!TableCollection(call.TargetMethod)) return null;
        var source = call.Instance ?? call.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value;
        if (source is not ILocalReferenceOperation local ||
            local.Type is not INamedTypeSymbol { Name: "SqlTableRow", TypeArguments: [var item] })
            return null;
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        try
        {
            if (RetainedLocal(local, matcher, bindings) is not SqlTableRow<DynamicRecord> table) return null;
            var query = table.Query();
            var carriers = item is INamedTypeSymbol { Name: "Row", ContainingAssembly.Name: "Korda.Orm.Contracts" } row
                ? row.TypeArguments : [item];
            if (query.Projection.Shape.Columns.Length != carriers.Length || !carriers.Zip(query.Projection.Shape.Columns,
                    (type, column) => ScalarValueType.Find(type)?.Descriptor.ClrIdentity == column.Type.ClrIdentity).All(match => match))
            { reason = "ORMPC014"; return null; }
            // The table row was constructed by ordinary C# before this region. Only alias expressions execute here.
            bindings.Clear();
            string? alias = null;
            if (call.Instance is not null && call.Arguments is [var a])
            {
                alias = BagAlias(a, matcher, bindings);
            }
            return new(local, query, alias, bindings.ToImmutable());
        }
        catch (UnprovenOperand) { reason = "ORMPC004"; return null; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { reason = "ORMPC008"; return null; }
    }
}
