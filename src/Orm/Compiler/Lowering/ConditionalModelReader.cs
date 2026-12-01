using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private interface IFieldReader<out TResult>
    {
        TResult Read<T>(Field<T> source);
    }

    private sealed record ProjectedAlias(string? Alias) : IFieldReader<IField>
    {
        public IField Read<T>(Field<T> source) => Alias is null ? source : source.As(Alias);
    }

    private object ReadConditionalModel(ScalarExpressionPlan expression)
    {
        var receiver = ((ScalarFieldModel)expression.ConstantValue!).Receiver;
        try
        {
            return VisitField<object?>(expression.Operands[0], receiver, new ConditionalOperation(this, expression)) ??
                throw new ScalarValidationException(expression.Invocation,
                    new InvalidOperationException("The operand getter returned no ELSE field to read."));
        }
        catch (KordaOrmException invalid)
        {
            throw new ScalarValidationException(expression.Invocation, invalid);
        }
    }

    private sealed record ConditionalOperation(ScalarFieldCompiler Compiler, ScalarExpressionPlan Expression) : IFieldReader<object?>
    {
        public object? Read<T>(Field<T> source)
        {
            var replacement = Expression.Operands.Length == 2 ? Expression.Operands[1] : null;
            IField Field() => Compiler.ProjectedField(replacement!, FieldCarrier(replacement!)!, null);
            return Expression.Binding.OperationId switch
            {
                "model.a07.nullfunctionmodel.getnullfunctionvalue" => source.GetNullFunctionValue(),
                "model.a07.nullfunctionmodel.getnullifother" => source.GetNullIfOther(),
                "model.a07.nullfunctionmodel.getnvldefault" => source.GetNvlDefault(),
                "model.a07.nullfunctionmodel.withnullfunctionvalue" => source.WithNullFunctionValue(Field()),
                "model.a07.nullfunctionmodel.withnullifother" => source.WithNullIfOther(Field()),
                "model.a07.nullfunctionmodel.withnvldefault" => source.WithNvlDefault(Field()),
                "model.a07.casemodel.getcasevalue" => source.GetCaseValue(),
                "model.a07.casemodel.getcaseelse" => source.GetCaseElse(),
                "model.a07.casemodel.getifcondition" => source.GetIfCondition(),
                "model.a07.casemodel.getiftrue" => source.GetIfTrue(),
                "model.a07.casemodel.getiffalse" => source.GetIfFalse(),
                "model.a07.casemodel.getnvl2value" => source.GetNvl2Value(),
                "model.a07.casemodel.withcasevalue" => source.WithCaseValue(Field()),
                "model.a07.casemodel.withcaseelse" => source.WithCaseElse(replacement is null ? null : Field()),
                "model.a07.casemodel.withifcondition" => source.WithIfCondition(Compiler.Predicate(replacement!)),
                "model.a07.casemodel.withiftrue" => source.WithIfTrue(Field()),
                "model.a07.casemodel.withiffalse" => source.WithIfFalse(Field()),
                "model.a07.casemodel.withnvl2value" => source.WithNvl2Value(Field()),
                _ => throw new InvalidOperationException("Unsupported conditional model operation.")
            };
        }
    }
}
