using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private Condition AdvancedRangeContains(ScalarExpressionPlan expression)
    {
        var range = expression.Operands[0];
        var value = expression.Operands[1];
        var elementType = FieldCarrier(value)!;
        IField source = range.Declaration!.Member == nameof(AdvancedTypeCatalog.Int4Range)
            ? Declared(range, AdvancedTypeCatalog.Int4Range) : Declared(range, AdvancedTypeCatalog.Int8Range);
        return SqlSemanticBuilder.RangeMembership(source, For(elementType).Field(value));
    }

    private Condition PostgresRangeContains(ScalarExpressionPlan expression)
    {
        var element = For(ScalarValueType.Find(expression.Invocation.TargetMethod.TypeArguments[1])!).Field(expression.Operands[1]);
        try
        {
            if (expression.RangePredicate is { DriverRange: { } driver } predicate)
            {
                var value = expression.Operands[0];
                if (value.Declaration != predicate || value.CaptureOrdinal is not int ordinal)
                    throw SqlSemanticBuilder.TypeMismatch("RangeContains");
                var parameter = Captured(ordinal, predicate.ValueType.Descriptor) with { ConversionId = predicate.CodecId };
                return SqlSemanticBuilder.RangeContains(parameter, ParameterValues.Empty, driver.Element, element);
            }
            return expression.RangePredicate?.Member switch
            {
                nameof(AdvancedTypeCatalog.Int4Range) => AdvancedTypeCatalog.Int4Range.Contains(Declared(expression.Operands[0], AdvancedTypeCatalog.Int4Range), element),
                nameof(AdvancedTypeCatalog.Int8Range) => AdvancedTypeCatalog.Int8Range.Contains(Declared(expression.Operands[0], AdvancedTypeCatalog.Int8Range), element),
                _ => throw new InvalidOperationException("The range predicate requires a closed PostgreSQL range.")
            };
        }
        catch (KordaOrmException invalid) when (invalid.Code == "KORM-TYPE-003")
        {
            throw new ScalarValidationException(expression.Invocation, invalid);
        }
    }
}
