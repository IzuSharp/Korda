using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private IField ValueWindow(ScalarExpressionPlan expression)
    {
        var call = expression.Invocation;
        var window = (WindowValueCall)expression.ConstantValue!;
        object?[] arguments = new object?[call.TargetMethod.Parameters.Length];
        int nested = 0;
        for (int index = 0; index < arguments.Length; index++)
        {
            if (index == 1 && window.Specification is { } spec) arguments[index] = spec;
            else if (expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == index) is { } raw)
                arguments[index] = CapturedField(raw.CaptureOrdinal);
            else
            {
                var child = expression.Operands[nested++];
                arguments[index] = ProjectedField(child, FieldCarrier(child)!, null);
            }
        }
        try { return (IField)StructuralWindowOperations.Apply(call.TargetMethod.ContainingType.Name, call.TargetMethod.Name, null, arguments, call)!; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { throw new ScalarValidationException(call, error); }
    }

    private IField CapturedField(int ordinal)
    {
        var descriptor = captures[ordinal].Descriptor;
        return (descriptor.Id.Value, descriptor.Nullability == SqlNullability.Nullable) switch
        {
            ("int16", true) => RawRowField<short?>(ordinal, descriptor),
            ("int32", true) => RawRowField<int?>(ordinal, descriptor),
            ("int64", true) => RawRowField<long?>(ordinal, descriptor),
            ("float32", true) => RawRowField<float?>(ordinal, descriptor),
            ("float32", false) => RawRowField<float>(ordinal, descriptor),
            ("float64", true) => RawRowField<double?>(ordinal, descriptor),
            ("decimal", true) => RawRowField<decimal?>(ordinal, descriptor),
            _ => RawRowField(captures[ordinal].ValueType.SpecialType, ordinal, descriptor)
        };
    }
}
