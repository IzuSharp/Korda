using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private SortField SortKey(ScalarExpressionPlan expression)
    {
        if (expression.Binding.OperationId != "order.key")
            return new(Field(expression), SortDirection.Default, NullOrder.Unspecified);
        var source = SortKey(expression.Operands[0]);
        T Policy<T>() where T : struct, Enum
        {
            var argument = expression.Invocation.Arguments.SingleOrDefault(a => a.Parameter?.Type.Name == typeof(T).Name);
            return argument is null ? default : (T)Enum.ToObject(typeof(T), QueryOrderProof.EnumValue(argument));
        }
        return expression.Invocation.TargetMethod.Name switch
        {
            nameof(FieldOperations.Asc) => FieldOperations.Order(source.Field, SortDirection.Ascending, Policy<NullOrder>()),
            nameof(FieldOperations.Desc) => FieldOperations.Order(source.Field, SortDirection.Descending, Policy<NullOrder>()),
            nameof(OrderFields.Order) => source.WithSortOrder(Policy<SortDirection>()).WithNullOrdering(Policy<NullOrder>()),
            nameof(SortFieldModel.Sort) or nameof(SortFieldModel.WithSortOrder) => source.WithSortOrder(Policy<SortDirection>()),
            nameof(SortFieldModel.SortDefault) => source,
            nameof(SortFieldModel.NullsFirst) => source.NullsFirst(),
            nameof(SortFieldModel.NullsLast) => source.NullsLast(),
            nameof(SortFieldModel.WithNullOrdering) => source.WithNullOrdering(Policy<NullOrder>()),
            nameof(SortFieldModel.WithField) => source with { Field = Field(expression.Operands[1]) },
            _ => throw new InvalidOperationException("Unknown SQL sort constructor.")
        };
    }
}
