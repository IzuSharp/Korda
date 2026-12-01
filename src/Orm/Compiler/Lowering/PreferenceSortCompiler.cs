using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private SortField PreferenceKey(ScalarExpressionPlan expression, ConstantPreference preference)
    {
        var field = Int32(expression.Operands.Single());
        if (preference.Entries.IsEmpty) return field.SortAsc();
        return preference.Rank.Member switch
        {
            nameof(SqlTypes.Int32) => Build(SqlTypes.Int32).End().Asc(),
            nameof(SqlTypes.NullableInt32) => Build(SqlTypes.NullableInt32).End().Asc(),
            nameof(SqlTypes.Text) => Build(SqlTypes.Text).EndReference().Asc(),
            _ => throw new InvalidOperationException("Unknown preference rank type.")
        };

        SimpleCaseBuilder<int, T> Build<T>(SqlType<T> rank)
        {
            var builder = Sql.Case(field, rank);
            for (int i = 0; i < preference.Entries.Length; i++)
            {
                var key = RawRowField<int>(expression.RawOperands[2 * i].CaptureOrdinal, SqlTypes.Int32.Descriptor);
                var value = RawRowField<T>(expression.RawOperands[2 * i + 1].CaptureOrdinal, rank.Descriptor);
                builder = builder.When(key, value);
            }
            return builder;
        }
    }
}
