using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private sealed record RequiredFallback<T>(Field<T> Alternative) : IFieldReader<Field<T>>
    {
        public Field<T> Read<TValue>(Field<TValue> value) => FieldOperations.Fallback(value, Alternative, Alternative.Type);
    }

    private Field<T> ConditionalFields<T>(ScalarExpressionPlan expression)
    {
        var operands = expression.Operands;
        try
        {
            if (expression.Binding.ResultRuleId == "scalar.choose-fields")
                return ChooseFields<T>(expression);
            if (expression.Binding.ResultRuleId == "scalar.decode-tail")
            {
                var result = Field(operands[2]);
                var output = new SqlType<T>(new(result.TypeDescriptor.Id, typeof(T), SqlNullability.Nullable, result.TypeDescriptor.Facets));
                return Sql.VariadicDecode(Field(operands[0]), Field(operands[1]), result, output, [.. operands.Skip(3).Select(Field)]);
            }
            if (expression.Binding.ResultRuleId == "scalar.decode-fields")
                return DecodeFields<T>(expression);
            if (expression.Binding.ResultRuleId == "scalar.required-value")
            {
                var raw = expression.RawOperands.Single();
                var alternative = RawRowField<T>(raw.CaptureOrdinal, captures[raw.CaptureOrdinal].Descriptor);
                return VisitField(operands[0], FieldCarrier(operands[0])!, new RequiredFallback<T>(alternative));
            }
            if (expression.Binding.ResultRuleId == "scalar.required-fallback")
            {
                var alternative = (Field<T>)Field(operands[1]);
                return VisitField(operands[0], FieldCarrier(operands[0])!, new RequiredFallback<T>(alternative));
            }
            var fields = operands.Select(item => (Field<T>)Field(item)).Concat(expression.RawOperands.Select(raw =>
                RawRowField<T>(raw.CaptureOrdinal, captures[raw.CaptureOrdinal].Descriptor))).ToArray();
            return expression.Binding.OperationId switch
            {
                "atom.a07.coalesce" => Sql.Coalesce(fields),
                "atom.a07.greatest" => Sql.Greatest(fields[0], fields[1..]),
                "atom.a07.least" => Sql.Least(fields[0], fields[1..]),
                "model.a07.sql.firstnonnull.fields" or "model.a07.sql.firstnonnull.values" => Sql.FirstNonNull(fields[0], fields[1..]),
                _ => throw new InvalidOperationException("Unknown conditional field-list operation.")
            };
        }
        catch (Exception failure) when (failure is KordaOrmException or ArgumentException)
        {
            throw new ScalarValidationException(expression.Invocation, failure);
        }
    }

    private sealed record Choice<TResult>(Field<int> Index, SqlTypeDescriptor? Declared, IField[] Others) : IFieldReader<Field<TResult>>
    {
        public Field<TResult> Read<TSource>(Field<TSource> first)
        {
            var result = Declared ?? new SqlTypeDescriptor(first.TypeDescriptor.Id, typeof(TResult), SqlNullability.Nullable, first.TypeDescriptor.Facets);
            return Sql.Choose<TSource, TResult>(Index, new(result), [first, .. Others.Cast<Field<TSource>>()]);
        }
    }

    private Field<TResult> ChooseFields<TResult>(ScalarExpressionPlan expression)
    {
        bool rawIndex = !expression.RawOperands.IsEmpty;
        var index = rawIndex ? RawRowField<int>(expression.RawOperands.Single().CaptureOrdinal, SqlTypes.Int32.Descriptor) :
            (Field<int>)Field(expression.Operands[0]);
        var choices = rawIndex ? expression.Operands : expression.Operands[1..];
        var declared = expression.ConstantValue as SqlTypeDescriptor;
        if (choices.IsEmpty)
            return Sql.Choose(index, new SqlType<TResult>(declared!), Array.Empty<Field<object>>());
        return VisitField(choices[0], FieldCarrier(choices[0])!, new Choice<TResult>(index, declared, [.. choices.Skip(1).Select(Field)]));
    }

    private Field<T> DecodeFields<T>(ScalarExpressionPlan expression)
    {
        var operands = expression.Operands;
        var test = Field(operands[0]);
        var search = Field(operands[1]);
        var result = Field(operands[2]);
        var comparison = SqlSemanticBuilder.CheckedCompare(ComparisonKind.IsNotDistinctFrom, QueryProjection.Payload(test).Node,
            test.TypeDescriptor, QueryProjection.Payload(search).Node, search.TypeDescriptor);
        var start = SqlSemanticBuilder.Case(CaseKind.Searched, null, [], null, result.TypeDescriptor, null);
        var branch = SqlSemanticBuilder.CaseWhen(start, comparison, QueryProjection.Payload(result).Node, result.TypeDescriptor);
        if (operands.Length == 4)
        {
            var fallback = Field(operands[3]);
            return new(((Field<T>)result).Type, SqlSemanticBuilder.CaseElse(branch, QueryProjection.Payload(fallback).Node, fallback.TypeDescriptor), ParameterValues.Empty);
        }
        var nullable = new SqlTypeDescriptor(result.TypeDescriptor.Id, typeof(T), SqlNullability.Nullable, result.TypeDescriptor.Facets);
        return new(new SqlType<T>(nullable), SqlSemanticBuilder.CaseEnd(branch, nullable), ParameterValues.Empty);
    }
}
