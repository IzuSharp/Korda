using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Korda.Orm.Contracts.Tests;

internal static class ValueChecks
{
    internal static void Run()
    {
        FrozenCells();
        ListsAndReplay();
        CaptureFailures();
        BindingAndAdmission();
        TemporalInputContext();
        NumericDates();
    }

    private static readonly SqlProfile Profile = new(DatabaseFamily.Sqlite, new Version(3, 0),
        new Version(4, 0), PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);

    private static SqlType<T> Type<T>(string id, Func<T, T>? snapshot, SqlNullability nullable = SqlNullability.NonNull,
        TypeFacets? facets = null) => new(new(new(id), typeof(T), nullable, facets ?? new()), snapshot);

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    private static KordaOrmException Fails(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == code) { return e; }
        throw new InvalidOperationException($"Expected {code}");
    }

    private static void NumericDates()
    {
        foreach (var (token, year, month, day) in new[]
        {
            ("690101", 2069, 1, 1), ("700101", 1970, 1, 1), ("2.0240229e7", 2024, 2, 29),
            ("2024.060", 2024, 2, 29), ("300.366", 301, 1, 1), ("700101.001", 700101, 1, 1),
            ("1.20240229e8", 12024, 2, 29)
        })
            Require(SqlJsonNumericDate.Classify(token) == new SqlJsonNumericDate(SqlJsonNumericDateKind.CalendarDate, year, month, day), token);
        foreach (string token in new[] { "20240229.0", "2.02402290e7", "-20240229", "5874897.366", "20230229" })
            Require(SqlJsonNumericDate.Classify(token).Kind == SqlJsonNumericDateKind.ConversionError, token);
        Require(SqlJsonNumericDate.Classify("0.001").Kind == SqlJsonNumericDateKind.NeedsDateOrder, "Two-digit ordinal date order");
        foreach (string token in new[] { "42949692960101", "2147483647.001" })
            Require(SqlJsonNumericDate.Classify(token).Kind == SqlJsonNumericDateKind.Unproven, "PostgreSQL year overflow");
    }

    private static void TemporalInputContext()
    {
        foreach (bool query in new[] { false, true })
        {
            foreach (string kind in new[] { "date", "time", "timestamp", "timestamptz" })
            {
                Require(SqlJsonTemporalContext.Missing(" now ", kind, query) == "temporal-transaction-start", "Missing transaction start");
                string? order = kind == "time" ? null : "temporal-date-order";
                Require(SqlJsonTemporalContext.Missing("04/02/29 04:05:06+00", kind, query) == order, "Date order or valid clock");
                Require(SqlJsonTemporalContext.Missing("02/29/04 04:05:06", kind, query) == "temporal-date-order", "Date-order validity");
                Require(SqlJsonTemporalContext.Missing("04/05/2001 06:07:08+00", kind, query) == "temporal-date-order", "Four-digit last year");
                Require(SqlJsonTemporalContext.Missing("02/30/2001 06:00:00", kind, query) is null, "Invalid date has no missing context");
            }
            Require(SqlJsonTemporalContext.Missing("today", "time", query) is null, "No clock value for today");
            Require(SqlJsonTemporalContext.Missing("2000-01-01T00:00:00", "timestamptz", query) == "temporal-session-zone", "Source zone");
            Require(SqlJsonTemporalContext.Missing("2000-01-01T00:00:00Z", "timestamptz", query) is null, "Absolute source");
            Require(SqlJsonTemporalContext.Missing("2000-01-01 00:00:00 America/New_York", "timestamptz", query) == "temporal-zone-rules", "Named zone");
            Require(SqlJsonTemporalContext.Missing("2000-01-01 00:00:00 Madeup/Zone", "timestamptz", query) is null, "Unknown zone spelling");
            Require(SqlJsonTemporalContext.Missing("\tNOW\n", "timestamptz", query) == (query ? null : "temporal-transaction-start"),
                "Decoded or serialized whitespace");
        }
    }

    private static void FrozenCells()
    {
        int copies = 0;
        var type = Type<byte[]>("binary", value => { copies++; return (byte[])value.Clone(); });
        var blob = new Param<byte[]>("blob", type);
        byte[] input = [13, 17];
        ParameterValuesBuilder? escaped = null;
        var values = ParameterValues.Build(builder => { escaped = builder; builder.Add(blob, input); });
        input[0] = 99;
        var first = values.GetCaptured(blob);
        var again = values.GetCaptured(blob);
        Require(copies == 1 && first.Value[0] == 13 && ReferenceEquals(first.Value, again.Value), "FND-02/17: frozen read");
        var changed = values.With(blob, input);
        Require(changed.GetCaptured(blob).Value[0] == 99 && values.GetCaptured(blob).Value[0] == 13, "FND-03: replacement");
        Fails("KORM-BIND-002", () => ParameterValues.MergeCaptured(values, changed));
        var newSlot = new Param<byte[]>("replayed", type);
        var replay = ParameterValues.FromCaptured(newSlot, first);
        var merged = ParameterValues.MergeCaptured(values, replay);
        Require(ReferenceEquals(ParameterValues.MergeCaptured(values, merged).GetCaptured(newSlot).Value, first.Value) && copies == 2,
            "FND-25: merge and replay must reuse the private frozen graph");

        Fails("KORM-BIND-002", () => ParameterValues.Build(b => { b.Add(blob, input); b.Add(blob, input); }));
        Require(copies == 3, "FND-04: conflict before the duplicate's callback");
        try { escaped!.Add(newSlot, input); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("FND-04: builder escaped its callback");
    }

    private static void ListsAndReplay()
    {
        int copies = 0, reads = 0;
        var type = Type<byte[]>("binary", value => { copies++; return (byte[])value.Clone(); });
        var slot = new ListParam<byte[]>("items", type);
        var input = new byte[] { 5 };
        IEnumerable<byte[]> Source()
        {
            if (++reads != 1) throw new InvalidOperationException("Re-enumeration");
            yield return input;
            input[0] = 8;
            yield return input;
        }

        var values = ParameterValues.Build(b => b.AddList(slot, Source()));
        var shape = new ListParameterShape(new SlotId(123456), type.Descriptor, 2);
        values.ValidateCapturedList(slot, shape);
        var first = values.GetCapturedElement(slot, 2, 0);
        var second = values.GetCapturedElement(slot, 2, 1);
        Require(first.Value[0] == 5 && second.Value[0] == 8, "FND-25: snapshot each yielded element at its original boundary");
        var again = values.GetCapturedElement(slot, 2, 1);
        ParameterCapture.Validate(again, new(shape.Slot, 1, 0, "p0", type.Descriptor));
        var replayedSlot = new ListParam<byte[]>("replay", type);
        var replay = ParameterValues.FromCaptured(replayedSlot, [first, second]);
        Require(ReferenceEquals(first.Value, replay.GetCapturedElement(replayedSlot, 2, 0).Value) && copies == 2 && reads == 1,
            "FND-25: token reads/original identity and replay");

        var empty = ParameterValues.Empty.WithList(slot, []);
        empty.ValidateCapturedList(slot, shape with { Count = 0 });
        Fails("KORM-BIND-001", () => ParameterValues.Empty.ValidateCapturedList(slot, 0));
        Fails("KORM-BIND-003", () => empty.ValidateCapturedList(slot, 2));
        Fails("KORM-BIND-003", () => values.GetCapturedElement(slot, 1, 0));
        var other = Type<long>("int64", x => x);
        Fails("KORM-BIND-002", () => empty.ValidateCapturedList(slot, shape with { Count = 0, ElementType = other.Descriptor }));
        Fails("KORM-BIND-002", () => empty.ValidateCapturedList(new ListParam<long>(slot.Id, "forged", other), 0));
        Fails("KORM-BIND-002", () => values.GetCaptured(new Param<byte[]>(slot.Id, "forged", type)));

        var logical = new ListParameterShape(slot.Id, type.Descriptor, 0);
        var mutation = new RenderedMutationTemplate(new("empty"), "delete from t where false", Profile, [], [logical]);
        string[] originalRules = ["query.qualify", "query.qualify", "array.ordered-unnest"];
        var rules = ImmutableCollectionsMarshal.AsImmutableArray(originalRules);
        var rewritten = new RenderedMutationTemplate(new("rules"), "select 1", Profile, [], [],
            StatementSessionRequirement.None, rules);
        originalRules[0] = "changed";
        Require(rewritten.AppliedRuleIds.AsSpan().SequenceEqual(["query.qualify", "query.qualify", "array.ordered-unnest"]) &&
            mutation.AppliedRuleIds.IsEmpty, "Applied rule history must preserve order and own its input.");
        _ = mutation.Bind(empty);
        Fails("KORM-BIND-001", () => mutation.Bind(ParameterValues.Empty));
        Fails("KORM-BIND-003", () => mutation.Bind(values));
        Fails("KORM-BIND-002", () => new RenderedMutationTemplate(new("duplicate"), "select 1", Profile, [], [logical, logical]));
        Fails("KORM-BIND-002", () => new RenderedMutationTemplate(new("unshaped"), "select @p0", Profile,
            [new(slot.Id, 0, 0, "p0", type.Descriptor)]));
    }

    private static void CaptureFailures()
    {
        int copies = 0;
        var optional = Type<string?>("text", s => { copies++; return s; }, SqlNullability.Nullable);
        Require(ParameterCapture.Capture(optional, null).IsInitialized && copies == 0, "FND-27: typed NULL bypass");
        var required = Type<string>("text", x => x);
        Fails("KORM-BIND-004", () => ParameterCapture.Capture(required, null!));
        Fails("KORM-BIND-004", () => ParameterCapture.Capture(Type<string>("text", _ => null!), "a"));
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(Type<string>("text", null), "a"));
        var sentinel = new InvalidOperationException("copy policy");
        var failure = Fails("KORM-BIND-005", () => ParameterCapture.Capture(Type<string>("text", _ => throw sentinel), "a"));
        Require(ReferenceEquals(failure.InnerException, sentinel), "FND-27: snapshot cause");
        var bounded = Type<string>("text", s => { copies++; return s; }, facets: new(Length: 1));
        _ = ParameterCapture.Capture(bounded, "😀");
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(bounded, "😀x"));
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(bounded, "\uD800"));
        Require(copies == 1, "Input Unicode validation must precede the snapshot");
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(Type<string>("text", _ => "xx", facets: new(Length: 1)), "x"));

        var amount = Type<decimal>("decimal", d => d, facets: new(Precision: 3, Scale: 2));
        _ = ParameterCapture.Capture(amount, 9.9900m);
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(amount, 10m));
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(amount, 0.001m));
        var occurrence = new ParameterOccurrence(new SlotId(55), -1, 0, "p0", required.Descriptor);
        Fails("KORM-BIND-001", () => ParameterCapture.Validate(default(CapturedParameter<string>), occurrence));
        var binary = Type<byte[]>("binary", b => (byte[])b.Clone());
        Fails("KORM-BIND-002", () => ParameterCapture.Validate(ParameterCapture.Capture(binary, new byte[] { 1 }), occurrence));
    }

    private static void BindingAndAdmission()
    {
        var type = Type<long>("int64", value => value);
        var p = new Param<long>("offset", type);
        var negative = ParameterValues.Empty.With(p, -1);
        var ordinary = new ParameterOccurrence(p.Id, -1, 0, "p0", type.Descriptor);
        var constrained = ordinary with { Constraint = ParameterValueConstraint.NonNegativeInt64 };
        Require(ordinary.Constraint == ParameterValueConstraint.None, "FND-22: the five-field constructor remains unconstrained");
        ParameterCapture.Validate(negative.GetCaptured(p), ordinary);
        Fails("KORM-BIND-005", () => ParameterCapture.Validate(negative.GetCaptured(p), constrained));
        Fails("KORM-BIND-002", () => ParameterCapture.Validate(negative.GetCaptured(p), constrained with { ElementIndex = 0 }));
        Fails("KORM-BIND-002", () => ParameterCapture.Validate(negative.GetCaptured(p), ordinary with { Constraint = (ParameterValueConstraint)99 }));
        var alternate = Type<long>("another-sql-type", x => x);
        Fails("KORM-BIND-002", () => ParameterCapture.Validate(ParameterCapture.Capture(alternate, 0L),
            constrained with { Type = alternate.Descriptor }));
        var result = ResultShape.Flat([new(0, "v", type.Descriptor)]);
        ParameterOccurrence[] backing = [constrained];
        var row = new RenderedTemplate<long>(new("row"), "select @p0", Profile, ImmutableCollectionsMarshal.AsImmutableArray(backing), result);
        backing[0] = ordinary;
        bool laterArgument = false;
        Fails("KORM-BIND-005", () =>
        {
            _ = new BoundCommand<long>(row, negative);
            laterArgument = true;
            throw new InvalidOperationException("A later session expression must never be evaluated.");
        });
        Require(!laterArgument, "FND-26: bind before the session expression");

        var zero = negative.With(p, 0);
        var bound = new BoundCommand<long>(row, zero);
        var alias = bound;
        int claims = 0;
        Parallel.For(0, 100, _ => { if (alias.TryConsume()) Interlocked.Increment(ref claims); });
        Require(claims == 1 && !bound.TryConsume() && new BoundCommand<long>(row, zero).TryConsume(), "FND-09: shared single-use row state");
        var mutation = new RenderedMutationTemplate(new("mutation"), "delete from t where x=@p0", Profile, [ordinary]);
        var invocation = mutation.Bind(negative);
        Require(invocation.TryConsume() && !invocation.TryConsume() && mutation.Bind(negative).TryConsume(), "FND-09: fresh mutation Bind");
    }
}
