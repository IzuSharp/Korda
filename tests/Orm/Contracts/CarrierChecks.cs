using System.Runtime.InteropServices;

namespace Korda.Orm.Contracts.Tests;

internal static class CarrierChecks
{
    internal static void Run()
    {
        var tuple = new SqlTupleId(65537, 258);
        if (tuple is not { BlockNumber: 65537, OffsetNumber: 258 } || tuple != new SqlTupleId(65537, 258) ||
            tuple == new SqlTupleId(65536, 258) || tuple == new SqlTupleId(65537, 257) ||
            default(SqlTupleId) != new SqlTupleId(0, 0) || new SqlTupleId(uint.MaxValue, ushort.MaxValue) !=
            new SqlTupleId(4294967295, 65535) || new TypedLiteral.TupleIdValue(tuple).Value != tuple)
            throw new InvalidOperationException("Tuple location component identity changed.");

        var assembly = typeof(Query<>).Assembly;
        if (typeof(SqlArray<int>).Assembly != assembly || typeof(JsonText).Assembly != assembly ||
            typeof(JsonbText).Assembly != assembly || ClrTypeIdentity.FromRuntime(typeof(JsonText)) == ClrTypeIdentity.FromRuntime(typeof(JsonbText)))
            throw new InvalidOperationException("Shared carrier identity differs across array/JSON metadata.");

        var descriptor = new SqlTypeDescriptor(new("binary"), typeof(byte[]), SqlNullability.Nullable, new());
        int copies = 0, enumerations = 0;
        var type = new SqlType<byte[]?>(descriptor, v => { copies++; return v?.ToArray(); });
        var original = new byte[] { 7 };
        IEnumerable<byte[]?> Source()
        {
            if (++enumerations != 1) throw new InvalidOperationException("Array was re-enumerated.");
            yield return original;
            yield return null;
        }
        var array = SqlArray<byte[]?>.Create(type, Source());
        original[0] = 2;
        if (copies != 1 || array.Count != 2 || array[1] != null || array[0]![0] != 7) throw new InvalidOperationException("Element snapshot failed.");
        array[0]![0] = 9;
        if (array[0]![0] != 7 || copies != 4) throw new InvalidOperationException("An array read exposed a retained mutable element.");
        Reject("KORM-TYPE-001", () => _ = default(SqlArray<int>).Count);
        Reject("KORM-BIND-005", () => SqlArray<byte[]>.Create(new SqlType<byte[]>(descriptor), []));
        Reject("KORM-BIND-004", () => SqlArray<byte[]?>.Create(new SqlType<byte[]?>(descriptor with {Nullability = SqlNullability.NonNull}, v => v), [null]));

        var bytes = "[true,null]"u8.ToArray();
        var json = JsonText.ParseUtf8(bytes);
        bytes[1] = 0;
        if (MemoryMarshal.TryGetArray(json.Utf8, out var copy)) copy.Array![copy.Offset] = 0;
        if (json.ToString() != "[true,null]" || JsonbText.Parse("null").ToString() != "null")
            throw new InvalidOperationException("Retained JSON content changed.");
        Reject("KORM-TYPE-001", () => default(JsonbText).ToString());
        foreach (var input in new[] { "", "[] []", "{\"x\":1,}", "/*comment*/null", "\"\\uD800\"", "\"\uD800\"",
                     new string('[',65) + "0" + new string(']',65), new string(' ',1_048_576) + "0" })
            Reject("KORM-TYPE-002", () => JsonText.Parse(input));
        Reject("KORM-TYPE-002", () => JsonText.ParseUtf8([34, 0xff, 34]));
        if (JsonText.Parse(new string(' ',1_048_575) + "0").Utf8.Length != 1_048_576 ||
            JsonText.Parse(new string('[',64) + "0" + new string(']',64)).ToString().Length != 129)
            throw new InvalidOperationException("Inclusive JSON budgets rejected valid input.");
    }

    private static void Reject(string code, Action call)
    {
        try { call(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
