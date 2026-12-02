using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record RetainedOrderedQuery(Query<object> Query, ImmutableArray<ILocalReferenceOperation> Reads,
    ImmutableArray<MethodBinding> Methods);

internal static partial class NameInspectionLiteral
{
    internal static RetainedOrderedQuery? ReadOrderedQuery(IInvocationOperation order, KnownMethodMatcher matcher)
    {
        if (order.Parent is not IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation cursor } ||
            !QueryOrderProof.Cursor(cursor.TargetMethod) || order.TargetMethod.ContainingType.Name != nameof(QueryOperations) ||
            order.TargetMethod.Name != nameof(QueryOperations.OrderBy) || order.Arguments.Length != 2 ||
            Argument(order, 0) is not IInvocationOperation { Arguments.Length: 2 } from ||
            matcher.Match(from.TargetMethod).Binding is not { OperationId: "select.from" } fromBinding ||
            Argument(from, 0) is not IInvocationOperation { Arguments.Length: 1 } select ||
            matcher.Match(select.TargetMethod).Binding is not { OperationId: "select.projection" } selectBinding ||
            Argument(from, 1) is not ILocalReferenceOperation source ||
            FixedRowComparison.SequenceElements(Argument(order, 1)) is not { Length: > 0 } keys) return null;

        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        var reads = ImmutableArray.CreateBuilder<ILocalReferenceOperation>();
        using var ids = new RelationId.AllocationScope();
        try
        {
            var column = ReadColumn(Argument(select, 0));
            bindings.Add(selectBinding);
            var table = ReadRetainedPhysicalTable(source, matcher, bindings);
            if (table is null) return null;
            reads.Add(source);
            bindings.Add(fromBinding);
            var ordering = new List<SortField>();
            foreach (var key in keys)
            {
                if (key is not IInvocationOperation direction ||
                    matcher.Match(direction.TargetMethod).Binding is not { OperationId: "order.key" } binding ||
                    direction.TargetMethod.ContainingType.Name != nameof(FieldOperations) ||
                    direction.TargetMethod.Name is not (nameof(FieldOperations.Asc) or nameof(FieldOperations.Desc)) ||
                    direction.Arguments.Length != 2) return null;
                var policy = direction.Arguments.Single(a => a.Parameter!.Ordinal == 1);
                if (policy.Parameter!.Type.ToDisplayString() != typeof(NullOrder).FullName || !policy.Value.ConstantValue.HasValue)
                    return null;
                var keyColumn = ReadColumn(Argument(direction, 0));
                ordering.Add(FieldOperations.Order(keyColumn, direction.TargetMethod.Name == nameof(FieldOperations.Asc)
                    ? SortDirection.Ascending : SortDirection.Descending, (NullOrder)QueryOrderProof.EnumValue(policy)));
                bindings.Add(binding);
            }
            var query = Sql.Select(QueryProjection.Create<object>([column], ordinalAliases: false)).From(table).OrderBy([.. ordering]);
            return ids.Used == 0 ? new(query, reads.ToImmutable(), bindings.ToImmutable()) : null;
        }
        catch (UnprovenOperand) { return null; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { return null; }

        IField ReadColumn(IOperation expression)
        {
            if (expression is not IInvocationOperation { Instance: ILocalReferenceOperation local } column ||
                !SymbolEqualityComparer.Default.Equals(local.Local, source.Local)) throw new UnprovenOperand();
            reads.Add(local);
            return PhysicalColumn(column, matcher, bindings);
        }

        static IOperation Argument(IInvocationOperation call, int ordinal)
        {
            var value = call.Arguments.Single(a => a.Parameter!.Ordinal == ordinal).Value;
            return value is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } cast ? cast.Operand : value;
        }
    }
}
