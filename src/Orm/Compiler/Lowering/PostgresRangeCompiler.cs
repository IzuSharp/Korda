using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private Condition PostgresRangeContains(ScalarExpressionPlan expression)
    {
        var element = For(ScalarValueType.Find(expression.Invocation.TargetMethod.TypeArguments[1])!).Field(expression.Operands[1]);
        try
        {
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
