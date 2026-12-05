namespace Korda.Orm;

// MySQL/MariaDB have no paired covariance aggregate. Exact sums for <=32-bit coordinates
// fit DECIMAL(65,0) even at the full 64-bit COUNT bound. Center before converting to DOUBLE.
internal sealed class IntegralRegressionWriter(AggregateCallNode call, ISqlWriter w, OverNode? window)
{
    private readonly SqlNode x = call.Arguments[1];
    private readonly SqlNode y = call.Arguments[0];

    internal static bool TryWrite(AggregateCallNode call, ISqlWriter writer, OverNode? window = null)
    {
        if (writer.Profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb) ||
            call.Operation is not (AggregateId.CovarPop or AggregateId.CovarSamp or AggregateId.Corr or
                AggregateId.RegrSlope or AggregateId.RegrR2 or AggregateId.RegrIntercept or AggregateId.RegrSXY))
            return false;
        for (int index = 0; index < call.Arguments.Length; index++)
        {
            var arg = call.Arguments[index];
            if (SqlSemanticBuilder.RelationalFieldType(arg)?.Id.Value is not
                ("int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32"))
                throw ExpansionSelect.Unsupported(writer.Profile, "regression.exact-decimal-width",
                    FormattableString.Invariant($"Arguments[{index}].Type"));
            SqlSemanticBuilder.RequireDuplicable(arg, "regression.pair-repeat", writer.Profile);
        }
        AggregateSqlWriter.RequireRepeatableWindow(window, "regression.pair-repeat", writer.Profile);
        new IntegralRegressionWriter(call, writer, window).Write();
        return true;
    }

    private void Write()
    {
        void Cross() => Center(x,y);
        void SquareX() => Center(x,x);
        void SquareY() => Center(y,y);
        void Correlation()
        {
            w.Write("("); Floating(Cross); w.Write(" / NULLIF(SQRT("); Floating(SquareX);
            w.Write("),0) / NULLIF(SQRT("); Floating(SquareY); w.Write("),0))");
        }
        switch (call.Operation)
        {
            case AggregateId.Corr:
                Correlation();
                return;
            case AggregateId.RegrR2:
                w.Write("(CASE WHEN "); SquareX(); w.Write(" = 0 THEN NULL WHEN "); SquareY();
                w.Write(" = 0 THEN 1.0 ELSE POW("); Correlation(); w.Write(",2) END)");
                return;
            case AggregateId.RegrIntercept:
                w.Write("("); InterceptNumerator(); w.Write(" / NULLIF("); SquareX(); w.Write(",0))");
                return;
            case AggregateId.RegrSlope:
                w.Write("("); Floating(Cross); w.Write(" / NULLIF("); SquareX(); w.Write(",0))");
                return;
            default:
                w.Write("("); Floating(Cross); w.Write(" / NULLIF("); Count();
                if (call.Operation is AggregateId.CovarPop or AggregateId.CovarSamp)
                {
                    w.Write(" * ("); Count();
                    w.Write(call.Operation == AggregateId.CovarSamp ? " - 1)" : ")");
                }
                w.Write(",0))");
                return;
        }
    }

    private void Center(SqlNode a, SqlNode b)
    {
        w.Write("("); Count(); w.Write(" * "); Sum(a,b); w.Write(" - "); Sum(a);
        w.Write(" * "); Sum(b); w.Write(")");
    }

    // SUM(y)*SUM(x*x) - SUM(x)*SUM(x*y) can exceed 65 digits when both the coordinates
    // and the group are large. Split the two linear totals in base 10^9. Combine the
    // signed carry before the last floating calculation, retaining even a unit intercept.
    private void InterceptNumerator()
    {
        void Part(bool high)
        {
            void EmitDigits(SqlNode a)
            {
                if (high) High(() => Sum(a)); else Low(() => Sum(a));
            }
            w.Write("("); EmitDigits(y); w.Write(" * "); Sum(x,x);
            w.Write(" - "); EmitDigits(x); w.Write(" * "); Sum(x,y); w.Write(")");
        }
        w.Write("(CAST(("); Part(true); w.Write(" + "); High(() => Part(false));
        w.Write(") AS DOUBLE) * 1E9 + "); Low(() => Part(false)); w.Write(")");
    }

    private void High(Action value)
    {
        w.Write("CAST(TRUNCATE(("); value(); w.Write(")*0.000000001,0) AS DECIMAL(65,0))");
    }

    private void Low(Action value)
    {
        w.Write("MOD("); value(); w.Write(",1000000000)");
    }

    private void Floating(Action value)
    {
        w.Write("CAST("); value(); w.Write(" AS DOUBLE)");
    }

    private void Count()
    {
        w.Write("CAST(COUNT(CASE WHEN "); w.Visit(y,0);
        w.Write(" IS NOT NULL THEN "); w.Visit(x,0); w.Write(" END)");
        Window(); w.Write(" AS DECIMAL(65,0))");
    }

    private void Sum(SqlNode a, SqlNode? b = null)
    {
        w.Write("SUM(CASE WHEN "); w.Visit(ReferenceEquals(a,x) ? y : x,0); w.Write(" IS NOT NULL THEN ");
        Decimal(a);
        if (b is not null) { w.Write(" * "); Decimal(b); }
        w.Write(" END)"); Window();
    }

    private void Decimal(SqlNode node)
    {
        w.Write("CAST("); w.Visit(node,0); w.Write(" AS DECIMAL(65,0))");
    }

    private void Window()
    {
        if (window is not null) AggregateSqlWriter.Over(window.WindowName, window.InlineWindow, w);
    }
}
