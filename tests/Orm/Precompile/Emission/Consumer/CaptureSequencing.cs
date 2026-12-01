using System;
using System.Collections.Generic;
using Korda.Orm;
using Korda.Orm.Execution;

internal static partial class Program
{
    private static DynamicRecord PredicateRow(OrmSession session) =>
        Sql.SelectDynamic(Sql.Literal(3).As("first"), Sql.Literal((short)4).As("second")).First(session);

    private static DynamicRecord ConvertedPredicateRow(OrmSession session) =>
        Sql.SelectDynamic(Sql.Literal(3L).Cast(SqlTypes.Int32).As("a"), Sql.Literal(4L).Cast(SqlTypes.Int16).As("b")).First(session);

    private sealed class CaptureProbe(OrmSession session, bool throwOnSession = false)
    {
        private readonly List<string> events = [];
        private int reads;

        internal OrmSession Session
        {
            get
            {
                events.Add("session");
                return throwOnSession ? throw new FormatException("session getter") : session;
            }
        }

        internal readonly record struct Integer(CaptureProbe Owner, int Value)
        {
            public static implicit operator int(Integer input)
            {
                input.Owner.events.Add("convert " + input.Value);
                return input.Value;
            }
        }

        internal readonly record struct ConvertedText(CaptureProbe Owner, string? Value)
        {
            public static implicit operator string(ConvertedText input)
            {
                input.Owner.events.Add("convert text");
                return input.Value!;
            }
        }

        internal Integer Next()
        {
            events.Add("next");
            return new(this, ++reads);
        }

        internal long Wide(long value)
        {
            events.Add("wide");
            return value;
        }

        internal ConvertedText Text(string? value)
        {
            events.Add("text");
            return new(this, value);
        }

        internal void Check(string expected)
        {
            string actual = string.Join(",", events);
            if (actual != expected) throw new Exception($"Capture trace '{actual}', expected '{expected}'.");
        }
    }

    private static void CheckScalarComparisons(OrmSession session, bool matched)
    {
        foreach (bool original in new[] { true, false })
        {
            void Check(Func<string?> query, string? expected, string order)
            {
                Events.Clear();
                long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                string? result = query();
                long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
                if (result != expected || string.Join(",", Events) != order || slots != (original || !matched ? 2 : 0))
                    throw new Exception($"Scalar comparison returned '{result}', slots={slots}, reads={string.Join(",", Events)}.");
            }

            Check(() => original ? OriginalWideScalarComparison(session, long.MinValue, long.MaxValue) :
                WideScalarComparison(session, long.MinValue, long.MaxValue), "row", "B,A,session");
            Check(() => original ? OriginalWideScalarComparison(session, long.MaxValue, long.MinValue) :
                WideScalarComparison(session, long.MaxValue, long.MinValue), null, "B,A,session");
            Check(() => original ? OriginalNullableRawComparison(session, null, null) :
                NullableRawComparison(session, null, null), "row", "B,A,session");
            Check(() => original ? OriginalNullableRawComparison(session, null, "other") :
                NullableRawComparison(session, null, "other"), null, "B,A,session");
            Check(() => original ? OriginalNullableFieldComparison(session, null, "other") :
                NullableFieldComparison(session, null, "other"), "row", "A,B,session");

            Events.Clear();
            try
            {
                _ = original ? OriginalRequiredRawComparison(session, "required", null) :
                    RequiredRawComparison(session, "required", null);
                throw new Exception("A required SQL text comparison accepted a null operand.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-004") { }
            if (string.Join(",", Events) != "B,A") throw new Exception("A rejected comparison evaluated the session.");
        }
    }

    private static void CheckCaptureSequencing(OrmSession session, int limit)
    {
        foreach (bool original in new[] { true, false })
        {
            var probe = new CaptureProbe(session);
            long before = Sql.Param("count", SqlTypes.Int32).Id.Value;
            long value = original ? OriginalCapturePair(probe) : CapturePair(probe);
            long slots = Sql.Param("count", SqlTypes.Int32).Id.Value - before - 1;
            if (value != 3 || slots != (original || limit != 32766 ? 2 : 0))
                throw new Exception($"Two identical Next calls returned {value} with {slots} runtime slots.");
            probe.Check("next,convert 1,next,convert 2,session");

            probe = new CaptureProbe(session, throwOnSession: true);
            try
            {
                _ = original ? OriginalCapturePair(probe) : CapturePair(probe);
                throw new Exception("The throwing session getter returned.");
            }
            catch (FormatException error) when (error.Message == "session getter") { }
            probe.Check("next,convert 1,next,convert 2,session");

            probe = new CaptureProbe(session, throwOnSession: true);
            try
            {
                _ = original ? OriginalCaptureOverflow(probe, long.MaxValue) : CaptureOverflow(probe, long.MaxValue);
                throw new Exception("The checked capture did not overflow.");
            }
            catch (OverflowException) { }
            probe.Check("wide");

            probe = new CaptureProbe(session);
            var text = original ? OriginalCaptureConvertedText(probe, "kept") : CaptureConvertedText(probe, "kept");
            if (text != "kept") throw new Exception("The result lost the converted capture.");
            probe.Check("text,convert text,session");
            probe = new CaptureProbe(session, throwOnSession: true);
            try
            {
                _ = original ? OriginalCaptureConvertedText(probe, null!) : CaptureConvertedText(probe, null!);
                throw new Exception("The required capture accepted null after conversion.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-004") { }
            probe.Check("text,convert text");

            // The inferred generic text descriptor accepts NULL, while SqlTypes.Text rejects it above.
            probe = new CaptureProbe(session, throwOnSession: true);
            try
            {
                _ = original ? OriginalCaptureInferredText(probe, null!) : CaptureInferredText(probe, null!);
                throw new Exception("The throwing session getter returned after a nullable capture.");
            }
            catch (FormatException error) when (error.Message == "session getter") { }
            probe.Check("text,convert text,session");
            probe = new CaptureProbe(session);
            var nullable = original ? OriginalCaptureInferredText(probe, null!) : CaptureInferredText(probe, null!);
            if (nullable is not null) throw new Exception("The inferred SQL NULL did not survive execution.");
            probe.Check("text,convert text,session");
            probe = new CaptureProbe(session);
            var literal = original ? OriginalInferredNullLiteral(probe) : InferredNullLiteral(probe);
            if (literal is not null) throw new Exception("The generic structural text literal lost SQL NULL.");
            probe.Check("session");
        }
    }
}
