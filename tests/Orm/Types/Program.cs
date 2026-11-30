using System.Numerics;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using Korda.Orm.Contracts.Tests;

namespace Korda.Orm.Types.Tests;

internal static class Program
{
    private sealed record Account(List<int> Codes);
    private readonly record struct MutableValue(List<int> Items);

    private static void Main()
    {
        Require(!RuntimeFeature.IsDynamicCodeSupported, "Expected native execution");
        Descriptors();
        OffsetTimes();
        DayToSecondIntervals();
        IntegerCarriers();
        TupleLocations();
        Snapshots();
        Conversions();
        Literals();
        Rows();

        // The Foundation vectors are shared verbatim for TYP-17..19,21,23..26.
        IdentityChecks.Run();
        ValueChecks.Run();
        Console.WriteLine("SQL type, capture, conversion, portable identity and literal checks passed.");
    }

    private static void Descriptors()
    {
        var invoice = SqlTypes.Define<string>(SqlTypes.Text.Descriptor with { Id = new("invoice") });
        var customer = SqlTypes.Define<string>(invoice.Descriptor with { Id = new("customer") }, invoice);
        Require(invoice.Descriptor != customer.Descriptor, "Distinct same-carrier SQL domains");
        var slot = new Param<string>("same", invoice);
        var other = new Param<string>(slot.Id, "same", customer);
        var values = ParameterValues.Empty.With(slot, "id");
        Fails("KORM-BIND-002", () => values.GetCaptured(other));

        var amount = SqlTypes.Define<decimal>(SqlTypes.Decimal.Descriptor with { Facets = new(Precision: 12, Scale: 2) });
        _ = ParameterCapture.Capture(amount, 9999999999.9900m);
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(amount, 10000000000m));
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(amount, 0.001m));

        foreach (var (precision, scale) in new (int?, int?)[] { (2, 12), (0, 0), (39, 1), (null, 1) })
            Fails("KORM-TYPE-001", () => SqlTypes.Define<decimal>(amount.Descriptor with { Facets = new(Precision: precision, Scale: scale) }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<string>(invoice.Descriptor with { Facets = new(Length: -1) }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<string>(invoice.Descriptor with { Facets = new(Length: 0) }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<string>(invoice.Descriptor with { Id = new("array") }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<int>(SqlTypes.Int64.Descriptor));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Facets = new(Length: 4) }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<string>(SqlTypes.Text.Descriptor with { Facets = new(Scale: 1, Precision: 4) }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Nullability = SqlNullability.Nullable }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<long?>(SqlTypes.NullableInt64.Descriptor with { Nullability = SqlNullability.NonNull }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<TimeOnly>(SqlTypes.Time.Descriptor with { Facets = new(Precision: 7) }));

        var optional = ParameterCapture.Capture(SqlTypes.NullableInt64, null);
        Require(optional.Value is null && optional.Type.Descriptor.Id == SqlTypes.Int64.Descriptor.Id &&
            optional.Type.Descriptor.ClrType == typeof(long?) && optional.Type.Descriptor.Nullability == SqlNullability.Nullable,
            "Nullable long retains its declared identity and NULL");
        Fails("KORM-BIND-004", () => ParameterCapture.Capture(SqlTypes.Text, null!));
        var unknown = SqlTypes.Define<string>(SqlTypes.Text.Descriptor with { Nullability = SqlNullability.Unknown });
        Require(unknown.Descriptor.Nullability == SqlNullability.Unknown, "Unknown SQL nullability must survive Define");

        Fails("KORM-BIND-005", () => ParameterCapture.Capture(SqlTypes.Timestamp, DateTime.UnixEpoch));
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(SqlTypes.TimestampTz, DateTimeOffset.UnixEpoch.ToOffset(TimeSpan.FromHours(2))));
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(SqlTypes.Time, new TimeOnly(1L)));
    }

    private static void OffsetTimes()
    {
        var type = SqlTypes.OffsetTime;
        var descriptor = type.Descriptor;
        Require(descriptor.Id.Value == "timetz" && descriptor.Facets.Precision == 6 &&
            descriptor.ClrType == typeof(SqlOffsetTime) && SqlTypes.NullableOffsetTime.Descriptor.ClrType == typeof(SqlOffsetTime?),
            "Offset-time SQL and CLR identities");
        Require(default(SqlOffsetTime) == new SqlOffsetTime(0, 0), "Midnight UTC");
        Require(new SqlOffsetTime(86_400_000_000_000L, 0) != default, "24:00:00 remains distinct from midnight");
        Require(new SqlOffsetTime(0, 1) != new SqlOffsetTime(0, -1), "Offset seconds participate in equality");
        foreach (int offset in new[] { -64_800, -1, 0, 1, 64_800 })
        {
            var end = new SqlOffsetTime(86_400_000_000_000L, offset);
            Require(ParameterCapture.Capture(type, end).Value == end &&
                ParameterCapture.Capture(SqlTypes.NullableOffsetTime, end).Value == end,
                "End-of-day and signed second offsets survive capture");
        }
        Fails("KORM-TYPE-001", () => new SqlOffsetTime(-1, 0));
        Fails("KORM-TYPE-001", () => new SqlOffsetTime(86_400_000_000_001L, 0));
        Fails("KORM-TYPE-001", () => new SqlOffsetTime(0, -64_801));
        Fails("KORM-TYPE-001", () => new SqlOffsetTime(0, 64_801));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<TimeOnly>(SqlTypes.Time.Descriptor with { Id = new("timetz") }));
        foreach (var invalid in new[] { new TypeFacets(Precision: 10), new TypeFacets(Length: 3), new TypeFacets(Precision: 2, Scale: 1) })
            Fails("KORM-TYPE-001", () => SqlTypes.Define(descriptor with { Facets = invalid }, type));

        long quantum = 1_000_000_000;
        for (int p = 0; p <= 9; p++, quantum /= 10)
        {
            var declared = SqlTypes.Define(descriptor with { Facets = new(Precision: p) }, type);
            var exact = new SqlOffsetTime(quantum, -1);
            Require(ParameterCapture.Capture(declared, exact).Value == exact, "Precision-aligned capture");
            Require(LiteralValue.Create(exact, declared) == new TypedLiteral.OffsetTimeValue(exact), "Precision-aligned literal");
            if (p < 9)
            {
                var invalid = new SqlOffsetTime(quantum - 1, 0);
                Fails("KORM-BIND-005", () => ParameterCapture.Capture(declared, invalid));
                Fails("KORM-BIND-005", () => LiteralValue.Create(invalid, declared));
            }
        }
        int calls = 0;
        var changed = SqlTypes.Define<SqlOffsetTime>(descriptor with { Facets = new() }, value =>
        {
            calls++;
            return new(value.NanosecondsOfDay + 1, value.OffsetSeconds);
        });
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(changed, new SqlOffsetTime(1, 0)));
        Require(calls == 0, "Default precision 6 rejects an invalid input before snapshot");
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(changed, default));
        Require(calls == 1, "Snapshot output is validated at the same precision");
        Require(ParameterCapture.Capture(SqlTypes.NullableOffsetTime, null).Value is null, "Nullable offset time");
        string Bytes<T>(T value, SqlType<T> declared) => Convert.ToHexStringLower(LiteralValue.CanonicalBytes(LiteralValue.Create(value, declared)));
        Require(Bytes(default, type) == "0f000000000000000000000000" &&
            Bytes(new SqlOffsetTime(0, -1), type) == "0f0000000000000000ffffffff" &&
            Bytes(null, SqlTypes.NullableOffsetTime) == "00",
            "Structural literal tag and signed offset are canonical; NULL keeps its own tag");
        var nanoType = SqlTypes.Define(descriptor with { Facets = new(Precision: 9) }, type);
        Require(Bytes(new SqlOffsetTime(0x010203040506L, 0x0102), nanoType) == "0f060504030201000002010000",
            "Little-endian nanoseconds and offset");
    }

    private static void DayToSecondIntervals()
    {
        var type = SqlTypes.DayToSecond;
        var nullable = SqlTypes.NullableDayToSecond;
        Require(type.Descriptor.Id.Value == "interval-day-second" && type.Descriptor.Facets.Precision == 6 &&
            type.Descriptor.ClrType == typeof(TimeSpan) && nullable.Descriptor.ClrType == typeof(TimeSpan?),
            "Signed day-to-second interval identity");
        foreach (var invalid in new[] { new TypeFacets(Precision: 8), new TypeFacets(Length: 3), new TypeFacets(Precision: 2, Scale: 1) })
            Fails("KORM-TYPE-001", () => SqlTypes.Define(type.Descriptor with { Facets = invalid }, type));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<long>(SqlTypes.Int64.Descriptor with { Id = type.Descriptor.Id }));

        long quantum = TimeSpan.TicksPerSecond;
        for (int p = 0; p <= 7; p++, quantum /= 10)
        {
            var declared = SqlTypes.Define(type.Descriptor with { Facets = new(Precision: p) }, type);
            foreach (long ticks in new[] { -quantum, 0, quantum })
            {
                var value = TimeSpan.FromTicks(ticks);
                Require(ParameterCapture.Capture(declared, value).Value == value &&
                    LiteralValue.Create(value, declared) == new TypedLiteral.IntervalValue(value), "Exact signed interval");
            }
            if (p < 7)
            {
                Fails("KORM-BIND-005", () => ParameterCapture.Capture(declared, TimeSpan.FromTicks(1 - quantum)));
                Fails("KORM-BIND-005", () => LiteralValue.Create(TimeSpan.FromTicks(quantum - 1), declared));
            }
        }
        var ticksType = SqlTypes.Define(type.Descriptor with { Facets = new(Precision: 7) }, type);
        Require(ParameterCapture.Capture(ticksType, TimeSpan.MinValue).Value == TimeSpan.MinValue &&
            ParameterCapture.Capture(ticksType, TimeSpan.MaxValue).Value == TimeSpan.MaxValue, "Full signed tick range");
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(type, TimeSpan.MinValue));

        int copies = 0;
        var changed = SqlTypes.Define<TimeSpan>(type.Descriptor with { Facets = new() }, value =>
        {
            copies++;
            return value.Add(TimeSpan.FromTicks(1));
        });
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(changed, TimeSpan.FromTicks(-1)));
        Require(copies == 0, "Validate input at default microsecond precision before snapshot");
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(changed, TimeSpan.Zero));
        Require(copies == 1, "Recheck snapshot precision");
        Require(ParameterCapture.Capture(nullable, null).Value is null, "Optional duration NULL");
        static string Bytes<T>(T value, SqlType<T> declared) =>
            Convert.ToHexStringLower(LiteralValue.CanonicalBytes(LiteralValue.Create(value, declared)));
        Require(Bytes(TimeSpan.Zero, type) == "0c0000000000000000" &&
            Bytes(TimeSpan.FromTicks(-1), ticksType) == "0cffffffffffffffff" && Bytes(null, nullable) == "00",
            "Little-endian tag 12 distinguishes signed ticks, zero and NULL");
    }

    private static void IntegerCarriers()
    {
        static void Check<T>(string id, SqlType<T> required, SqlType<T?> nullable, T min, T max) where T : struct, IEquatable<T>
        {
            Require(required.Descriptor.Id.Value == id && required.Descriptor.ClrType == typeof(T) &&
                required.Descriptor.Nullability == SqlNullability.NonNull && required.Descriptor.Facets == new TypeFacets() &&
                nullable.Descriptor.Id == required.Descriptor.Id && nullable.Descriptor.ClrType == typeof(T?) &&
                nullable.Descriptor.Nullability == SqlNullability.Nullable, "Exact integer descriptor and nullable lift: " + id);
            var slot = new Param<T>("value", required);
            var first = ParameterValues.Empty.With(slot, min);
            var next = first.With(slot, max);
            Require(first.GetCaptured(slot).Value.Equals(min) && next.GetCaptured(slot).Value.Equals(max) &&
                ParameterCapture.Capture(nullable, max).Value.Equals(max) &&
                ParameterCapture.Capture(nullable, null).Value is null, "Frozen exact integer endpoints and SQL NULL: " + id);
            Require(LiteralValue.Create<T?>(null, nullable) is TypedLiteral.NullValue, "Nullable literal: " + id);
            Fails("KORM-TYPE-001", () => SqlTypes.Define<T>(required.Descriptor with { Facets = new(Precision: 3) }));
            Fails("KORM-TYPE-001", () => SqlTypes.Define<T>(required.Descriptor with { Facets = new(Length: 16) }));
            Fails("KORM-TYPE-001", () => SqlTypes.Define<T>(required.Descriptor with { Facets = new(Domain: "other") }));
        }

        Check("int8", SqlTypes.Int8, SqlTypes.NullableInt8, sbyte.MinValue, sbyte.MaxValue);
        Check("uint8", SqlTypes.UInt8, SqlTypes.NullableUInt8, byte.MinValue, byte.MaxValue);
        Check("uint16", SqlTypes.UInt16, SqlTypes.NullableUInt16, ushort.MinValue, ushort.MaxValue);
        Check("uint32", SqlTypes.UInt32, SqlTypes.NullableUInt32, uint.MinValue, uint.MaxValue);
        var wide = BigInteger.One << 128;
        Check("decimal-integer", SqlTypes.DecimalInteger, SqlTypes.NullableDecimalInteger, -wide, wide);
        Fails("KORM-TYPE-001", () => SqlTypes.Define<byte>(SqlTypes.UInt8.Descriptor with { Id = SqlTypes.Int8.Descriptor.Id }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<decimal>(SqlTypes.Decimal.Descriptor with { Id = SqlTypes.DecimalInteger.Descriptor.Id }));
        Require(LiteralValue.Create(sbyte.MinValue, SqlTypes.Int8) == new TypedLiteral.IntegerValue(-128) &&
            LiteralValue.Create(byte.MaxValue, SqlTypes.UInt8) == new TypedLiteral.UnsignedValue(255) &&
            LiteralValue.Create(ushort.MaxValue, SqlTypes.UInt16) == new TypedLiteral.UnsignedValue(65535) &&
            LiteralValue.Create(uint.MaxValue, SqlTypes.UInt32) == new TypedLiteral.UnsignedValue(4294967295),
            "Small integer structural payloads preserve width in the containing descriptor and sign in their tag.");
        static string Bytes(BigInteger value) => Convert.ToHexStringLower(
            LiteralValue.CanonicalBytes(LiteralValue.Create(value, SqlTypes.DecimalInteger)));
        Require(Bytes(0) == "100100000000" && Bytes(-1) == "1001000000ff" && Bytes(127) == "10010000007f" &&
            Bytes(128) == "10020000008000" && Bytes(-128) == "100100000080" && Bytes(-129) == "10020000007fff" &&
            Bytes(255) == "1002000000ff00" && Bytes(256) == "10020000000001", "Shortest signed binary integer encodings.");
        Require(Bytes(wide) == "1011000000" + new string('0', 32) + "01" &&
            Bytes(-wide) == "1011000000" + new string('0', 32) + "ff" &&
            Bytes(BigInteger.Parse("000128", System.Globalization.CultureInfo.InvariantCulture)) == Bytes(128),
            "Canonical signed integers beyond 96 bits.");
        var nominal = SqlTypes.Define<BigInteger>(SqlTypes.DecimalInteger.Descriptor with { Id = new("custom-integer") });
        Fails("KORM-TYPE-005", () => LiteralValue.Create(wide, nominal));
    }

    private static void TupleLocations()
    {
        var type = SqlTypes.TupleId;
        var nullable = SqlTypes.NullableTupleId;
        var descriptor = type.Descriptor;
        Require(descriptor.Id.Value == "postgresql.tid" && descriptor.ClrType == typeof(SqlTupleId) &&
            descriptor.Nullability == SqlNullability.NonNull && descriptor.Facets == new TypeFacets() &&
            nullable.Descriptor.Id == descriptor.Id && nullable.Descriptor.Nullability == SqlNullability.Nullable &&
            nullable.Descriptor.ClrType == typeof(SqlTupleId?), "Exact tuple location descriptors.");
        var zero = new SqlTupleId(0, 0);
        var mixed = new SqlTupleId(65_537, 258);
        var max = new SqlTupleId(uint.MaxValue, ushort.MaxValue);
        var slot = new Param<SqlTupleId>("location", type);
        var list = new ListParam<SqlTupleId?>("locations", nullable);
        SqlTupleId?[] inputs = [null, zero, mixed, max];
        var parameters = ParameterValues.Empty.With(slot, mixed).WithList(list, inputs);
        inputs[2] = zero;
        Require(parameters.GetCaptured(slot).Value == mixed && parameters.GetCapturedElement(list, 4, 0).Value is null &&
            parameters.GetCapturedElement(list, 4, 1).Value == zero && parameters.GetCapturedElement(list, 4, 2).Value == mixed &&
            parameters.GetCapturedElement(list, 4, 3).Value == max, "Tuple scalar/list snapshots and present zero.");
        foreach (var facets in new TypeFacets[] { new(Length: 6), new(Precision: 6), new(Precision: 6, Scale: 0),
                     new(ElementType: new("int16")), new(Domain: "other") })
            Fails("KORM-TYPE-001", () => SqlTypes.Define<SqlTupleId>(descriptor with { Facets = facets }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<ulong>(SqlTypes.UInt64.Descriptor with { Id = descriptor.Id }));
        Fails("KORM-TYPE-001", () => SqlTypes.Define<SqlTupleId>(descriptor with { Nullability = SqlNullability.Nullable }));
        var foreign = SqlTypes.Define<SqlTupleId>(descriptor with { Id = new("custom-tuple-domain") });
        var foreignSlot = new Param<SqlTupleId>(slot.Id, "location", foreign);
        Fails("KORM-BIND-002", () => parameters.GetCaptured(foreignSlot));
        Fails("KORM-TYPE-005", () => LiteralValue.Create(mixed, foreign));
        static string Bytes<T>(T value, SqlType<T> t) => Convert.ToHexStringLower(LiteralValue.CanonicalBytes(LiteralValue.Create(value, t)));
        Require(Bytes<SqlTupleId?>(null, nullable) == "00" && Bytes(zero, type) == "11000000000000" &&
            Bytes(new SqlTupleId(1, 1), type) == "11010000000100" && Bytes(mixed, type) == "11010001000201" &&
            Bytes<SqlTupleId?>(max, nullable) == "11ffffffffffff", "Canonical little-endian tuple values and NULL.");
    }

    private static void Snapshots()
    {
        var binary = new byte[] { 1, 2 };
        var bytes = ParameterCapture.Capture(SqlTypes.Binary, binary);
        binary[0] = 9;
        Require(bytes.Value.SequenceEqual(new byte[] { 1, 2 }), "Default binary copy");

        var mutable = SqlTypes.Define<MutableValue>(new(new("codes"), typeof(MutableValue), SqlNullability.NonNull, new()));
        var input = new MutableValue([2, 5]);
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(mutable, input));
        var optional = SqlTypes.Nullable(mutable);
        Require(ParameterCapture.Capture(optional, null).Value is null, "Null bypass for result-only type");
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(optional, input));
        var derived = SqlTypes.Define<MutableValue>(mutable.Descriptor with { Id = new("other") }, mutable);
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(derived, input));

        int copies = 0;
        var type = SqlTypes.Define<Account>(new(new("account"), typeof(Account), SqlNullability.NonNull, new()), value =>
        {
            copies++;
            return new Account([.. value.Codes]);
        });
        var nullable = SqlTypes.NullableReference(type);
        Require(ParameterCapture.Capture(nullable, null).Value is null && copies == 0, "No callback for NULL");
        var slot = new Param<Account>("account", type);
        var source = new Account([1, 2]);
        var values = ParameterValues.Empty.With(slot, source);
        source.Codes[0] = 7;
        var frozen = values.GetCaptured(slot);
        var replay = ParameterValues.FromCaptured(new Param<Account>("replay", type), frozen);
        var merged = ParameterValues.MergeCaptured(values, replay);
        var occurrence = new ParameterOccurrence(slot.Id, -1, 0, "p0", type.Descriptor);
        merged.ValidateBinding([], [occurrence, occurrence]);
        Require(ReferenceEquals(merged.GetCaptured(slot).Value, frozen.Value) && frozen.Value.Codes[0] == 1 && copies == 1,
            "Merged/reused capture retained one private DTO");

        var arrayCopy = ValueSnapshots.Array(type);
        Account[] original = [source, new([3])];
        var copy = arrayCopy(original);
        source.Codes[0] = 11;
        original[1].Codes[0] = 13;
        Require(copy[0].Codes[0] == 7 && copy[1].Codes[0] == 3 && copies == 3, "Ordered element snapshots");
        Fails("KORM-BIND-004", () => arrayCopy([null!]));
        Fails("KORM-BIND-005", () => ValueSnapshots.Array(mutable)([input]));

        var text = SqlTypes.Define<string>(SqlTypes.Text.Descriptor, value => { copies++; return value; });
        var one = SqlTypes.Define<string>(text.Descriptor with { Facets = new(Length: 1) }, text);
        Require(ParameterCapture.Capture(one, "😀").Value == "😀", "Unicode scalar length");
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(one, "😀a"));
        Fails("KORM-BIND-005", () => ParameterCapture.Capture(one, "\uD800"));
        Require(copies == 4, "Only valid inputs reached the copied policy");

        var items = new ListParam<Account>("items", type);
        int enumerations = 0;
        IEnumerable<Account> Once()
        {
            if (++enumerations != 1) throw new InvalidOperationException("Repeated enumeration");
            yield return source;
            source.Codes[0] = 17;
            yield return source;
        }
        var list = ParameterValues.Empty.WithList(items, Once());
        Require(enumerations == 1 && copies == 6 && list.GetCapturedElement(items, 2, 0).Value.Codes[0] == 11 &&
            list.GetCapturedElement(items, 2, 1).Value.Codes[0] == 17, "WithList captured each yielded value once");

        var cause = new ArithmeticException();
        var throwing = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, _ => throw cause);
        bool evaluatedLater = false;
        void Later(CapturedParameter<int> first, bool next) => throw new InvalidOperationException("Unexpected later call");
        var error = Fails("KORM-BIND-005", () => Later(ParameterCapture.Capture(throwing, 3), evaluatedLater = true));
        Require(ReferenceEquals(error.InnerException, cause) && !evaluatedLater, "Preserve capture cause and evaluation order");
    }

    private static void Conversions()
    {
        var order = new List<string>();
        var storage = StaticConversion<long?, int?>.Create("storage", SqlTypes.NullableInt64, SqlTypes.NullableInt32,
            n => { order.Add("write storage"); return n; }, n => { order.Add("read storage"); return checked((int?)n); },
            NullConversionPolicy.Propagate);
        var application = StaticConversion<int?, string?>.Create("app", SqlTypes.NullableInt32, SqlTypes.NullableText,
            s => { order.Add("write app"); return int.Parse(s!, CultureInfo.InvariantCulture); },
            n => { order.Add("read app"); return n!.Value.ToString(CultureInfo.InvariantCulture); }, NullConversionPolicy.Propagate);
        var composed = SqlConversions.Compose("account-number", storage, application);
        Require(composed.Id == "account-number" && composed.ConvertToStore("42") == 42 && composed.ConvertFromStore(42) == "42",
            "Composed endpoints");
        Require(composed.ConvertToStore(null) is null && composed.ConvertFromStore(null) is null &&
            order.SequenceEqual(["write app", "write storage", "read storage", "read app"]), "Composition order and NULL bypass");
        var overflow = Fails("KORM-TYPE-005", () => storage.ConvertFromStore(long.MaxValue));
        Require(overflow.InnerException is OverflowException && ((KordaOrmException)overflow).Operation == "storage", "Checked conversion cause");

        var nestedOverflow = Fails("KORM-TYPE-005", () => composed.ConvertFromStore(long.MaxValue));
        Require(nestedOverflow is KordaOrmException { Operation: "storage", InnerException: OverflowException },
            "Composed conversions preserve the failing conversion and its original cause");

        var limited = SqlTypes.Define<string>(SqlTypes.Text.Descriptor with { Facets = new(Length: 1) });
        var convert = StaticConversion<string, int>.Create("digit", limited, SqlTypes.Int32, _ => "12", _ => 0);
        Fails("KORM-BIND-005", () => convert.ConvertToStore(1));
        Fails("KORM-BIND-005", () => convert.ConvertFromStore("12"));
        var reject = StaticConversion<string?, string?>.Create("reject", SqlTypes.NullableText, SqlTypes.NullableText,
            _ => throw new InvalidOperationException(), s => s);
        Fails("KORM-BIND-004", () => reject.ConvertToStore(null));
        var invoke = StaticConversion<string?, string?>.Create("default", SqlTypes.NullableText, SqlTypes.NullableText,
            s => s ?? "empty", _ => null, NullConversionPolicy.Invoke);
        Require(invoke.ConvertToStore(null) == "empty" && invoke.ConvertFromStore("x") is null, "Invoke accepts both null endpoints");
        Fails("KORM-TYPE-001", () => StaticConversion<string, int>.Create("invalid", limited, SqlTypes.Int32, _ => "", _ => 0, NullConversionPolicy.Invoke));
        Fails("KORM-TYPE-001", () => SqlConversions.Compose("mixed", invoke, reject));
        var differentFacets = SqlTypes.NullableReference(limited);
        var middle = StaticConversion<string?, string?>.Create("m", differentFacets, SqlTypes.NullableText, s => s, s => s,
            NullConversionPolicy.Invoke);
        Fails("KORM-TYPE-001", () => SqlConversions.Compose("facets", invoke, middle));
    }

    private static void Literals()
    {
        static string Hex<T>(T value, SqlType<T> type) => Convert.ToHexString(LiteralValue.CanonicalBytes(LiteralValue.Create(value, type)));
        var original = CultureInfo.CurrentCulture;
        try
        {
            foreach (var culture in new[] { CultureInfo.InvariantCulture, new CultureInfo("tr-TR"), new CultureInfo("fr-FR") })
            {
                CultureInfo.CurrentCulture = culture;
                Require(Hex("I😀", SqlTypes.Text) == "070500000049F09F9880", "UTF-8 byte length and invariant text");
                Require(Hex(1, SqlTypes.Int32) == "020100000000000000" && Hex(2, SqlTypes.Int32) == "020200000000000000",
                    "Structural literal values");
                Require(Hex(-0d, SqlTypes.Float64) == "050000000000000080", "Negative IEEE zero");
                Require(Hex(1.20m, SqlTypes.Decimal) == "0678000000000000000000000000000200", "Exact decimal bits");
            }
        }
        finally { CultureInfo.CurrentCulture = original; }
        byte[] source = [5, 6];
        var literal = LiteralValue.Create(source, SqlTypes.Binary);
        source[0] = 0;
        Require(Convert.ToHexString(LiteralValue.CanonicalBytes(literal)) == "0E020000000506", "Owned literal bytes");
        var unknown = SqlTypes.Define<object>(new(new("other"), typeof(object), SqlNullability.NonNull, new()));
        Fails("KORM-TYPE-005", () => LiteralValue.Create<object>(3, unknown));
    }

    private static void Rows()
    {
        var domain = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Id = new("invoice") });
        for (int degree = 9; degree <= 23; degree++)
        {
            var fields = Enumerable.Range(0, degree).Select(i =>
            {
                var type = i % 2 == 0 ? domain : SqlTypes.Int32;
                return new Field<int>(type, new LiteralNode(LiteralValue.Create(i, type), type.Descriptor), ParameterValues.Empty);
            }).ToImmutableArray();
            var conversions = Enumerable.Range(0, degree).Select(i => i % 2 == 0 ? "invoice.read" : null).ToImmutableArray();
            var node = new RowValueNode(fields.Select(f => f.Node).ToImmutableArray(),
                fields.Select(f => f.TypeDescriptor).ToImmutableArray(), conversions).RequireDegree(degree);
            var row = new RowExpressionN(node, ParameterValues.Empty);
            Require(row.Degree == degree && row.Types.SequenceEqual(fields.Select(f => f.TypeDescriptor)) &&
                row.Node.ConversionIds.SequenceEqual(conversions), "High-degree descriptor/conversion vector");
        }
    }

    private static Exception Fails(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == code) { return e; }
        catch (ArgumentException e) when (Equals(e.Data["KordaCode"], code)) { return e; }
        throw new InvalidOperationException($"Expected {code}");
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
