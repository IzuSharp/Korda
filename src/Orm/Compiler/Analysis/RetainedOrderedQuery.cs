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
        var layers = new Stack<(IInvocationOperation Call, MethodBinding Binding)>();
        var from = order;
        while (QueryOrderProof.Supported(from.TargetMethod) && matcher.Match(from.TargetMethod).Binding is { OperationId: "query.order" } layer)
        {
            layers.Push((from, layer));
            if (Argument(from, 0) is not IInvocationOperation receiver) return null;
            from = receiver;
        }
        if (layers.Count == 0 || from.Arguments.Length != 2 || matcher.Match(from.TargetMethod).Binding is not { OperationId: "select.from" } fromBinding ||
            Argument(from, 0) is not IInvocationOperation { Arguments.Length: 1 } select ||
            matcher.Match(select.TargetMethod).Binding is not { OperationId: "select.projection" } selectBinding ||
            Argument(from, 1) is not ILocalReferenceOperation source) return null;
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
            var query = Sql.Select(QueryProjection.Create<object>([column], ordinalAliases: false)).From(table);
            foreach (var (call, binding) in layers)
            {
                var keys = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Skip(1).Select(a => a.Value).ToImmutableArray();
                bool append = call.TargetMethod.Name == nameof(OrderFields.AddOrderBy);
                if (call.TargetMethod.Parameters is [_, var collection] &&
                    (QueryOrderProof.Sequence(collection.Type) is not null || QueryOrderProof.Positions(collection.Type)))
                {
                    keys = FixedRowComparison.SequenceElements(keys.Single()) ?? throw new UnprovenOperand();
                    if (QueryOrderProof.Positions(collection.Type))
                    {
                        int[] positions = [.. keys.Select(k => k.ConstantValue is { HasValue: true, Value: int n } ? n : throw new UnprovenOperand())];
                        query = append ? OrderFields.AddOrderBy(query, positions) : OrderFields.OrderBy(query, positions);
                        if (call != order) bindings.Add(binding);
                        continue;
                    }
                }
                SortField[] terms = [.. keys.Select(ReadKey)];
                query = append ? QueryOrderModel.AddOrderBy(query, terms) : query.WithOrderBy(terms);
                if (call != order) bindings.Add(binding);
            }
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

        SortField ReadKey(IOperation input)
        {
            var expression = AsReference(input);
            if (expression is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { OperationId: "order.key" } binding)
                return new(ReadColumn(expression), SortDirection.Default, NullOrder.Unspecified);
            var field = ReadColumn(Argument(call, 0));
            var direction = call.TargetMethod.ContainingType.Name switch
            {
                nameof(FieldOperations) when call.TargetMethod.Name == nameof(FieldOperations.Asc) => SortDirection.Ascending,
                nameof(FieldOperations) when call.TargetMethod.Name == nameof(FieldOperations.Desc) => SortDirection.Descending,
                nameof(OrderFields) when call.TargetMethod.Name == nameof(OrderFields.Order) => (SortDirection)Policy(call, 1, typeof(SortDirection)),
                _ => throw new UnprovenOperand()
            };
            var nulls = (NullOrder)Policy(call, call.Arguments.Length - 1, typeof(NullOrder));
            bindings.Add(binding);
            return FieldOperations.Order(field, direction, nulls);
        }

        static int Policy(IInvocationOperation call, int ordinal, Type type)
        {
            var argument = call.Arguments.Single(a => a.Parameter!.Ordinal == ordinal);
            if (argument.Parameter!.Type.ToDisplayString() != type.FullName || !argument.Value.ConstantValue.HasValue) throw new UnprovenOperand();
            return QueryOrderProof.EnumValue(argument);
        }

        static IOperation AsReference(IOperation value) =>
            value is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } cast ? cast.Operand : value;
        static IOperation Argument(IInvocationOperation call, int ordinal) => AsReference(call.Arguments.Single(a => a.Parameter!.Ordinal == ordinal).Value);
    }
}
