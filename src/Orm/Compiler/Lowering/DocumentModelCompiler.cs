using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private sealed record ReadDocumentOperand(string Method) : IFieldReader<SqlFieldOperand?>
    {
        public SqlFieldOperand? Read<T>(Field<T> source) => Method switch
        {
            nameof(JsonModelOperations.GetJsonOnEmptyDefault) => source.GetJsonOnEmptyDefault(),
            nameof(JsonModelOperations.GetJsonOnErrorDefault) => source.GetJsonOnErrorDefault(),
            nameof(JsonModelOperations.GetJsonArrayLengthField) => source.GetJsonArrayLengthField(),
            nameof(JsonModelOperations.GetJsonValueJson) => source.GetJsonValueJson(),
            nameof(JsonModelOperations.GetJsonValuePath) => source.GetJsonValuePath(),
            _ => throw new InvalidOperationException("Unknown document field accessor.")
        };
    }

    private sealed record ReplaceDocumentOperand<T>(Field<T> Source, string Method) : IFieldReader<Field<T>>
    {
        public Field<T> Read<TValue>(Field<TValue> replacement) => Method switch
        {
            nameof(JsonModelOperations.WithJsonArrayLengthField) => Source.WithJsonArrayLengthField(replacement),
            nameof(JsonModelOperations.WithJsonValueJson) => Source.WithJsonValueJson(replacement),
            nameof(JsonModelOperations.WithJsonValuePath) => Source.WithJsonValuePath(replacement),
            _ => throw new InvalidOperationException("Unknown document field replacement.")
        };
    }

    private sealed record ReplaceDocumentTest(Condition Source, string Method) : IFieldReader<Condition>
    {
        public Condition Read<T>(Field<T> replacement) => Method == nameof(JsonModelOperations.WithJsonKeyExistsKey)
            ? Source.WithJsonKeyExistsKey(replacement) : Source.WithJsonKeyExistsJson(replacement);
    }

    private SqlFieldOperand ReadDocumentModel(ScalarExpressionPlan expression)
    {
        var source = expression.Operands[0];
        return expression.Invocation.TargetMethod.Name switch
        {
            nameof(JsonModelOperations.GetJsonKeyExistsKey) => Predicate(source).GetJsonKeyExistsKey(),
            nameof(JsonModelOperations.GetJsonKeyExistsJson) => Predicate(source).GetJsonKeyExistsJson(),
            var method => VisitField(source, FieldCarrier(source)!, new ReadDocumentOperand(method)) ??
                throw new ScalarValidationException(expression.Invocation, new NullReferenceException("The document default operand is absent."))
        };
    }

    private Field<T> ReplaceDocumentModel<T>(ScalarExpressionPlan expression)
    {
        var original = expression.Operands[0];
        try
        {
            var source = (Field<T>)ProjectedField(original, FieldCarrier(original)!, null);
            if (DocumentScalar.OptionalDefault(expression.Binding.OperationId))
            {
                var value = expression.Operands.Length == 1 ? null :
                    (Field<T>)ProjectedField(expression.Operands[1], FieldCarrier(original)!, null);
                return expression.Invocation.TargetMethod.Name == nameof(JsonModelOperations.WithJsonOnEmptyDefault)
                    ? source.WithJsonOnEmptyDefault(value) : source.WithJsonOnErrorDefault(value);
            }
            var replacement = expression.Operands[1];
            return VisitField(replacement, FieldCarrier(replacement)!, new ReplaceDocumentOperand<T>(source, expression.Invocation.TargetMethod.Name));
        }
        catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
    }

    private Condition ReplaceDocumentKeyTest(ScalarExpressionPlan expression)
    {
        var replacement = expression.Operands[1];
        try
        {
            var source = Predicate(expression.Operands[0]);
            return VisitField(replacement, FieldCarrier(replacement)!, new ReplaceDocumentTest(source, expression.Invocation.TargetMethod.Name));
        }
        catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
    }
}
