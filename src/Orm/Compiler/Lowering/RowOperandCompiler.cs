using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Compatibility;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    internal static bool OperandRead(IMethodSymbol method) => !method.IsStatic &&
        method.ContainingType is { Name: nameof(SqlRowOperand), ContainingAssembly.Name: "Korda.Orm.Language" } &&
        method.Name == nameof(SqlRowOperand.Field) && method.TypeArguments.Length == 1;

    internal static bool VariableAggregate(IMethodSymbol method) => method.ContainingType.Name == nameof(Sql) &&
        method.Name is nameof(Sql.MultisetAgg) or nameof(Sql.MultisetAggDistinct) &&
        method.Parameters is [var parameter] && FixedRowComparison.FieldSequence(parameter.Type) is not null;

    private Field<System.Collections.Immutable.ImmutableArray<DynamicRecord>> SourceBag(ScalarExpressionPlan source)
    {
        var query = Subquery(source.Operands[0]);
        var bag = source.Binding.OperationId == "nested.collect" ? Sql.Collect(query) : Sql.Multiset(query);
        if (source.Operands.Length == 2) return bag.As(Sql.ColumnName(Field(source.Operands[1])));
        return source.ConstantValue is string alias ? bag.As(alias) : bag;
    }

    private Field<T> ReadOperandField<T>(ScalarExpressionPlan expression)
    {
        var access = expression.Operands.Single();
        var source = access.Operands.Single();
        var scalar = ScalarValueType.Find(expression.Invocation.TargetMethod.TypeArguments.Single())!;
        try
        {
            SqlRowOperand operand;
            if (expression.ReceiverProperty?.OperationId == "model.n01.multisetsource.read-fields")
                operand = SourceBag(source).GetMultisetSource().Fields;
            else if (access.Invocation.TargetMethod.Name == nameof(ExtendedRowOperations.GetNullTestRow))
            {
                operand = RowComparison(source).GetNullTestRow();
            }
            else if (source.Binding.OperationId == "metadata.a01.row.field")
            {
                // Both public RowField constructors use ordinal aliases. The model getter reads only its ordered fields.
                operand = Sql.RowField(Sql.Row(RowFields(source.Operands.Single()))).GetRow();
            }
            else
            {
                var fields = source.Operands.Select(Field).ToArray();
                bool variable = VariableAggregate(source.Invocation.TargetMethod);
                var projected = variable ? Sql.SelectDynamic(fields).Projection : QueryProjection.Create<DynamicRecord>(fields, ordinalAliases: true);
                var collection = (INamedTypeSymbol)((INamedTypeSymbol)source.Invocation.Type!).TypeArguments.Single();
                var descriptor = SqlTypeDescriptor.FromMetadata(new("nested.collection"), new(PortableTypeIdentity.FromSymbol(collection)),
                    SqlNullability.NonNull, new());
                var aggregate = SqlSemanticBuilder.CollectionAggregate(QueryProjection.Items(projected),
                    PortableTypeIdentity.FromSymbol(collection.TypeArguments.Single()), null, descriptor, source.Binding.OperationId == "nested.multiset-agg-distinct");
                operand = ExtendedRowOperations.ReadRowOperand(aggregate, ParameterValues.Empty);
            }
            return operand.Field((int)expression.ConstantValue!, SqlTypes.Define<T>(scalar.Descriptor));
        }
        catch (Exception failure) when (failure is KordaOrmException or ArgumentOutOfRangeException ||
            failure is ArgumentException && failure.Data["KordaCode"] is string)
        {
            throw new ScalarValidationException(expression.Invocation, failure);
        }
    }
}
