using System.Text.Json;
using System.Text.Json.Serialization;
using static Korda.Orm.AdvancedTypes.Tests.Program;

namespace Korda.Orm.AdvancedTypes.Tests;

internal sealed record Payload(List<int> Items);
[JsonSerializable(typeof(Payload))]
internal partial class PayloadJsonContext : JsonSerializerContext { }

internal static class ValueCases
{
    private enum Mood { Happy, Sad }

    internal static void Json()
    {
        var codec = JsonCodec<Payload>.Create(PayloadJsonContext.Default.Payload);
        var source = new Payload([1, 2]);
        var owned = codec.Snapshot(source);
        source.Items[0] = 9;
        Check(owned.Items.SequenceEqual([1, 2]));
        var written = codec.Write(owned);
        Check(codec.Read(written).Items.SequenceEqual([1, 2]));
        var slot = Sql.Param("payload", AdvancedTypeCatalog.JsonGraph(codec, SqlNullability.NonNull));
        _ = ParameterValues.Empty.With(slot, source).GetCaptured(slot);
        JsonText? sqlNull = null;
        Check(sqlNull is null && JsonText.Parse("null").ToString() == "null" && JsonText.Parse("\"null\"").ToString() == "\"null\"");
        Check(AdvancedTypeCatalog.Json.Descriptor.Id != AdvancedTypeCatalog.Jsonb.Descriptor.Id);
        Reject("KORM-TYPE-001", () => _ = default(JsonText).Utf8);
        Reject("KORM-TYPE-001", () => _ = default(JsonbText).Utf8);
        Reject("KORM-TYPE-002", () => JsonText.ParseUtf8([0x22, 0xff, 0x22]));
        Reject("KORM-TYPE-002", () => JsonText.Parse("[] {}"));
        Reject("KORM-TYPE-002", () => JsonText.Parse(new string('[', 65) + new string(']', 65)));
        Reject("KORM-TYPE-002", () => JsonText.Parse(new string(' ', 1_048_576) + "1"));
        Reject("KORM-TYPE-004", () => JsonCodec<Payload>.Create(null!));
    }

    internal static void Array()
    {
        int passes = 0, copies = 0;
        var type = SqlTypes.Define<byte[]>(SqlTypes.Binary.Descriptor, bytes => { copies++; return [.. bytes]; });
        byte[] original = [1, 2];
        IEnumerable<byte[]> Once()
        {
            if (++passes != 1) throw new InvalidOperationException("twice");
            yield return original;
        }
        var array = SqlArray<byte[]>.Create(type, Once());
        Check(copies == 1 && passes == 1);
        original[0] = 9;
        array[0][1] = 9;
        Check(array[0].SequenceEqual(new byte[] { 1, 2 }) && copies == 3);
        var slot = Sql.Param("values", AdvancedTypeCatalog.Array(type).Type);
        _ = ParameterValues.Empty.With(slot, array).GetCaptured(slot);
        Check(copies == 3);
        var nullable = SqlArray<int?>.Create(SqlTypes.NullableInt32, [null, 2, null]);
        Check(nullable.Count == 3 && nullable[0] is null && nullable[1] == 2 && nullable[2] is null);
        Check(SqlArray<int>.Create(SqlTypes.Int32, []).Count == 0);
        Reject("KORM-TYPE-001", () => _ = default(SqlArray<int>).Count);
        Reject("KORM-TYPE-006", () => AdvancedTypeCatalog.Array(type, 2));
    }

    internal static void EnumAndDomain()
    {
        var name = Sql.Name("public", "mood");
        var pairs = new[] { (Mood.Happy, "ok"), (Mood.Sad, "sad") };
        var map = EnumMap<Mood>.Create(name, pairs);
        Check(map.Type.Descriptor.Id.Value == "pg.enum|6:public|4:mood");
        pairs[0] = (Mood.Happy, "changed");
        Check(map.FromLabel("ok") == Mood.Happy && map.AsText("mood.text").ConvertToStore(Mood.Happy) == "ok");
        Reject("KORM-TYPE-008", () => map.FromLabel("OK"));
        Reject("KORM-TYPE-001", () => map.ToLabel((Mood)77));
        Reject("KORM-TYPE-001", () => EnumMap<Mood>.Create(name, [(Mood.Happy, "a"), (Mood.Happy, "b")]));
        Reject("KORM-TYPE-001", () => EnumMap<Mood>.Create(name, [(Mood.Happy, "a"), (Mood.Sad, "a")]));
        var invoice = DomainType<long>.Create(Sql.Name("public", "invoice_id"), SqlTypes.Int64, value => value > 0);
        var customer = DomainType<long>.Create(Sql.Name("public", "customer_id"), SqlTypes.Int64, value => value > 0);
        Check(invoice.Type.Descriptor != customer.Type.Descriptor && invoice.StoreType == customer.StoreType);
        Check(invoice.Validate(1) == 1 && invoice.AsConversion("domain.invoice").ConvertFromStore(1) == 1);
        var invalid = Reject("KORM-TYPE-003", () => invoice.AsConversion("domain.invoice").ConvertFromStore(-1));
        Check(invalid.ExpressionPath == "domain.value");
        Reject("KORM-TYPE-003", () => invoice.Validate(0));
        var slot = Sql.Param("invoice", invoice.Type);
        var rejected = Reject("KORM-BIND-005", () => ParameterValues.Empty.With(slot, 0L));
        Check(rejected.InnerException is KordaOrmException { Code: "KORM-TYPE-003" });
        Check(DomainType<int>.Create(Sql.Name("a.b", "é"), SqlTypes.Int32, _ => true).Type.Descriptor.Id.Value == "pg.domain|3:a.b|2:é");
    }

    internal static void Ranges()
    {
        var bound = RangeBound<long>.Finite(long.MinValue, true);
        var high = RangeBound<long>.Finite(long.MaxValue, false);
        var range = SqlRange<long>.Create(bound, high, Comparer<long>.Default);
        Check(!range.IsEmpty && range.Lower.Value == long.MinValue && range.Upper.Value == long.MaxValue && !range.Upper.IsInclusive);
        range = SqlRange<long>.Create(RangeBound<long>.Infinite, high, Comparer<long>.Default);
        Check(range.Lower.IsInfinite && !range.Lower.IsInclusive);
        Check(SqlRange<long>.Create(high, high, Comparer<long>.Default).IsEmpty);
        Check(!SqlRange<long>.Create(bound, bound, Comparer<long>.Default).IsEmpty);
        Reject("KORM-TYPE-001", () => _ = SqlRange<long>.Empty.Lower);
        Reject("KORM-TYPE-001", () => _ = default(SqlRange<long>).IsEmpty);
        Reject("KORM-TYPE-001", () => SqlRange<long>.Create(high, bound, Comparer<long>.Default));
        Reject("KORM-TYPE-006", () => SqlRange<long>.Create(bound, high, Comparer<long>.Create((x, y) => x.CompareTo(y))));
        Reject("KORM-TYPE-006", () => _ = SqlRange<string>.Empty);
        Check(AdvancedTypeCatalog.Int8Range.Type.Descriptor.Id.Value == "pg.range|10:pg_catalog|9:int8range");
        _ = AdvancedTypeCatalog.Int8Range.Value(range);
    }

    internal static void Precision()
    {
        var money = SqlTypes.Define<decimal>(SqlTypes.Decimal.Descriptor with { Facets = new(Precision: 5, Scale: 2) });
        Check(AdvancedTypeCatalog.Validate(money, 999.9900m, "price") == 999.99m);
        Reject("KORM-TYPE-003", () => AdvancedTypeCatalog.Validate(money, 1000m, "price"));
        Check(Reject("KORM-TYPE-003", () => AdvancedTypeCatalog.Validate(money, 1.001m, "price")).ExpressionPath == "price");
        var local = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Unspecified).AddTicks(10);
        Check(AdvancedTypeCatalog.Validate(SqlTypes.Timestamp, local, "time") == local);
        Reject("KORM-TYPE-003", () => AdvancedTypeCatalog.Validate(SqlTypes.Timestamp, local.AddTicks(1), "time"));
        Reject("KORM-TYPE-003", () => AdvancedTypeCatalog.Validate(SqlTypes.Timestamp, DateTime.SpecifyKind(local, DateTimeKind.Utc), "time"));
        Reject("KORM-TYPE-003", () => AdvancedTypeCatalog.Validate(SqlTypes.Time, new TimeOnly(1), "time"));
        var instant = new DateTimeOffset(local, TimeSpan.Zero);
        Check(AdvancedTypeCatalog.Validate(SqlTypes.TimestampTz, instant, "instant") == instant);
        Reject("KORM-TYPE-003", () => AdvancedTypeCatalog.Validate(SqlTypes.TimestampTz, instant.ToOffset(TimeSpan.FromHours(1)), "instant"));
    }

    internal static void Conversions()
    {
        var calls = new List<string>();
        string? Write(int? value) { calls.Add("write"); return value?.ToString() ?? "0"; }
        int? Read(string? text) { calls.Add("read"); return text == null ? 0 : int.Parse(text); }
        var propagated = StaticConversion<string?,int?>.Create("integer.text", SqlTypes.NullableText, SqlTypes.NullableInt32, Write, Read, NullConversionPolicy.Propagate);
        Check(propagated.ConvertToStore(null) == null && propagated.ConvertFromStore(null) == null && calls.Count == 0);
        var invoked = StaticConversion<string?,int?>.Create("integer.invoke", SqlTypes.NullableText, SqlTypes.NullableInt32, Write, Read, NullConversionPolicy.Invoke);
        Check(invoked.ConvertToStore(null) == "0" && invoked.ConvertFromStore(null) == 0 && calls.SequenceEqual(["write", "read"]));
        var limited = SqlTypes.Define<string>(SqlTypes.Text.Descriptor with { Facets = new(Length: 1) });
        var tooLong = StaticConversion<string,int>.Create("int.text1", limited, SqlTypes.Int32, _ => "10", int.Parse);
        Reject("KORM-BIND-005", () => tooLong.ConvertToStore(10));
    }
}
