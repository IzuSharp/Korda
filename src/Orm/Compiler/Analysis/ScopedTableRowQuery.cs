using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record ScopedTableRowQuery(Query<DynamicRecord> Query, ImmutableArray<ILocalReferenceOperation> Reads,
    ImmutableArray<MethodBinding> Methods);

internal static partial class NameInspectionLiteral
{
    internal static bool IsScopedRowQuery(IInvocationOperation call)
    {
        if (call.TargetMethod.ContainingType.Name == "SqlTableRow") return call.TargetMethod.Name == "Query";
        if (call.TargetMethod.ContainingType.Name != nameof(QueryOperations) || call.Arguments.Length != 2) return false;
        return call.TargetMethod.Name switch
        {
            nameof(QueryOperations.Where) => Arg(0) is IInvocationOperation origin && IsScopedRowQuery(origin),
            nameof(QueryOperations.From) => Arg(1) is IPropertyReferenceOperation { Property.ContainingType.Name: "SqlNestedTableField" },
            _ => false
        };
        IOperation Arg(int ordinal) => call.Arguments.Single(a => a.Parameter!.Ordinal == ordinal).Value;
    }

    internal static ScopedTableRowQuery? ReadScopedQuery(IInvocationOperation root, KnownMethodMatcher matcher, out string diagnostic)
    {
        diagnostic = "ORMPC003";
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        var reads = ImmutableArray.CreateBuilder<ILocalReferenceOperation>();
        try
        {
            var source = root;
            bool filtered = root.TargetMethod.Name == nameof(QueryOperations.Where);
            if (filtered) source = Argument(root, 0) as IInvocationOperation ?? throw new UnprovenOperand();
            Query<DynamicRecord> query;
            TableLike relation;
            if (source.Instance is not null)
            {
                var row = Row(source.Instance);
                if (source.TargetMethod.Name != "Query" || source.Arguments.Length != 0) throw new UnprovenOperand();
                query = row.Query();
                relation = row.Relation;
            }
            else
            {
                if (Argument(source, 0) is not IInvocationOperation { Arguments.Length: 1 } select ||
                    Argument(select, 0) is not IInvocationOperation { Instance: IInvocationOperation getRow } component ||
                    component.Arguments.Length != 2 || getRow.Arguments.Length != 1 ||
                    Argument(component, 0).ConstantValue is not { HasValue: true, Value: int index }) throw new UnprovenOperand();
                var nested = Nested(Argument(getRow, 0), "model.n01.tableasfield.read-field");
                var operand = nested.Field.GetRow();
                Bound(getRow.TargetMethod, "model.n01.multisetagg.read-row");
                var descriptor = ClosedDescriptor(Argument(component, 1), matcher, bindings);
                IField field = descriptor.ClrType == typeof(int) ? operand.Field(index, SqlTypes.Define(descriptor, SqlTypes.Int32)) :
                    descriptor.ClrType == typeof(int?) ? operand.Field(index, SqlTypes.Define(descriptor, SqlTypes.NullableInt32)) :
                    descriptor.ClrType == typeof(long) ? operand.Field(index, SqlTypes.Define(descriptor, SqlTypes.Int64)) :
                    descriptor.ClrType == typeof(bool) ? operand.Field(index, SqlTypes.Define(descriptor, SqlTypes.Boolean)) :
                    descriptor.ClrType == typeof(string) ? operand.Field(index, SqlTypes.Define(descriptor, SqlTypes.Text)) : throw new UnprovenOperand();
                Bound(component.TargetMethod, "row.components");
                Bound(select.TargetMethod, "select.projection");
                relation = Nested(Argument(source, 1), "model.n01.tableasfield.read-table").Table;
                if (nested.Table.Id != relation.Id) throw new UnprovenOperand();
                query = Sql.Select(Sql.Project<DynamicRecord>(field)).From(relation);
            }
            Bound(source.TargetMethod, "select.from");
            if (filtered)
            {
                if (Argument(root, 1) is not IInvocationOperation { Instance: { } receiver, Arguments.Length: 1 } compare)
                    throw new UnprovenOperand();
                var left = Row(receiver);
                var right = Row(Argument(compare, 0));
                if (left.Relation.Id != relation.Id || right.Relation.Id != relation.Id) throw new UnprovenOperand();
                Condition predicate = compare.TargetMethod.Name switch
                {
                    nameof(SqlTableRow<int>.Eq) => left.Eq(right),
                    nameof(SqlTableRow<int>.Ne) => left.Ne(right),
                    _ => throw new UnprovenOperand()
                };
                Bound(compare.TargetMethod, "row.compare");
                query = query.Where(predicate);
                Bound(root.TargetMethod, "select.where");
            }
            if (root.TargetMethod.ReturnType is not INamedTypeSymbol { TypeArguments: [var carrier] } ||
                query.Projection.Shape.Columns is not [var column] || ScalarValueType.Find(carrier)?.Descriptor.ClrIdentity != column.Type.ClrIdentity)
            { diagnostic = "ORMPC014"; return null; }
            return new(query, reads.ToImmutable(), bindings.ToImmutable());
        }
        catch (UnprovenOperand) { return null; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        { diagnostic = "ORMPC008"; return null; }

        SqlTableRow<DynamicRecord> Row(IOperation source)
        {
            if (source is not ILocalReferenceOperation read ||
                RetainedLocal(read, matcher, ImmutableArray.CreateBuilder<MethodBinding>()) is not SqlTableRow<DynamicRecord> row)
                throw new UnprovenOperand();
            reads.Add(read);
            return row;
        }
        SqlNestedTableField<DynamicRecord> Nested(IOperation value, string getterId)
        {
            if (value is not IPropertyReferenceOperation { Property.GetMethod: { } getter, Instance: IInvocationOperation { Instance: { } receiver } field } ||
                field.Arguments.Any(a => a.Value.ConstantValue is not { HasValue: true, Value: null })) throw new UnprovenOperand();
            var nested = Row(receiver).AsField();
            Bound(field.TargetMethod, "nested.table-field");
            Bound(getter, getterId);
            return nested;
        }
        void Bound(IMethodSymbol method, string operation)
        {
            if (matcher.Match(method).Binding is not { ReplayRecipeId: not null } binding || binding.OperationId != operation)
                throw new UnprovenOperand();
            bindings.Add(binding);
        }
        static IOperation Argument(IInvocationOperation call, int ordinal) => call.Arguments.Single(a => a.Parameter!.Ordinal == ordinal).Value;
    }
}
