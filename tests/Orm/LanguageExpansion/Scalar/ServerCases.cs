using System.Text.Json;

namespace Korda.Orm.ScalarTests;

internal static partial class Program
{
    private static void WriteServerCases(string path, DatabaseFamily? selected = null)
    {
        using var file = File.Create(path);
        using var json = new Utf8JsonWriter(file);
        json.WriteStartArray();
        var origin = new DateOnly(2024, 2, 28);
        var bytes = new byte[] { 0, 255, 65, 0 };
        var guid = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            if (selected.HasValue && family != selected.Value) continue;
            if (family == DatabaseFamily.PostgreSql)
            {
                Add("portable-index-positive", Sql.SubstringIndex("a::b::::c", "::", 2), "a::b");
                Add("portable-index-negative", Sql.SubstringIndex("a::b::::c", "::", -2), "::c");
                Add("portable-index-outside", Sql.SubstringIndex("ab", ":", int.MinValue), "ab");
                Add("portable-index-empty", Sql.SubstringIndex("ab", "", 2), "");
            }
            else
            {
                Add("portable-translate", Sql.Translate("a🎉b🎉c", "🎉acab", "😀X"), "X😀😀");
                Add("portable-translate-nul", Sql.Translate("a\0b","\0","★"), "a★b");
                Add("portable-translate-overlap", Sql.Translate("abBAab","abBA","baAB"), "baABba");
                Add("portable-translate-empty", Sql.Translate("","x","y"), "");
                Add("portable-translate-remove", Sql.Translate("axb🎉","ab🎉",""), "x");
                Add("portable-translate-long", Sql.Translate(new string('a', 1500),"a","🎉"), string.Concat(Enumerable.Repeat("🎉",1500)));
                var fixtureColumn = Table.Define(new SqlName(["fixture"])).Column("scalar_value", SqlTypes.Text);
                Add("portable-translate-correlated-static", Sql.Translate(fixtureColumn,Sql.Literal("ab",SqlTypes.Text),Sql.Literal("ba",SqlTypes.Text)),"ba😀");
                if (family == DatabaseFamily.MySql)
                    Add("portable-translate-correlated-dynamic",Sql.Translate(fixtureColumn,"ab","ba"),"ba😀");
                Add("portable-translate-recursion-limit", Sql.Translate("q", "aaab", "x"), family == DatabaseFamily.MySql ? "error-3636" : "error-1242");
                Add("portable-translate-static", Sql.Translate(ExpressionOperand.Capture("ba🎉a",SqlTypes.Text), Sql.Literal("a🎉ba",SqlTypes.Text), Sql.Literal("😀Y",SqlTypes.Text)), "😀Y😀");
                Add("portable-split", Sql.SplitPart("a::😀::::c","::",2),"😀");
                Add("portable-split-outside", Sql.SplitPart("a::b","::",4),"");
                Add("portable-binary-ltrim", Sql.BinaryLtrim(new byte[]{0,255,65,255,0},new byte[]{255,0}),"41ff00");
                Add("portable-binary-rtrim", Sql.BinaryRtrim(new byte[]{0,255,65,255,0},new byte[]{255,0}),"00ff41");
                Add("portable-binary-trim", Sql.BinaryTrim(new byte[]{0,255,65,255,0},new byte[]{255,0}),"41");
                Add("portable-binary-all", Sql.BinaryTrim(new byte[]{0,255,0},new byte[]{255,0}),"");
                Add("portable-binary-mask-empty", Sql.BinaryTrim(new byte[]{0,255,0},Array.Empty<byte>()),"00ff00");
                Add("portable-epoch", Sql.Epoch(new DateOnly(1969,12,31)),"-86400");
                Add("portable-epoch-large", Sql.EpochLarge(new DateOnly(2100,1,1)),"4102444800");
                Add("portable-epoch-overflow", Sql.Epoch(new DateOnly(2100,1,1)),"error-22003");
                Add("portable-acosh", Sql.Acosh(1D), "0");
                Add("portable-asinh", Sql.Asinh(0D), "0");
                Add("portable-atanh", Sql.Atanh(0D), "0");
                Add("portable-acoth", Sql.Acoth(2D), "0.5493061443340548");
                Add("portable-cosh", Sql.Cosh(0D), "1");
                Add("portable-coth", Sql.Coth(1D), "1.3130352854993313");
                Add("portable-sinh", Sql.Sinh(0D), "0");
                Add("portable-tanh", Sql.Tanh(0D), "0");
                Add("portable-cbrt", Sql.Cbrt(8D), "2");
                Add("portable-bucket", Sql.WidthBucket(5D,0D,10D,5), "3");
                Add("portable-bucket-outer", Sql.WidthBucket(-2D,0D,10D,5), "0");
                Add("portable-bit-set", Sql.BitSet(0,31), "-2147483648");
                Add("portable-bit-clear", Sql.BitSet(-1,31,0), "2147483647");
                Add("portable-hex", Sql.ToHex(-1), "FFFFFFFFFFFFFFFF");
                if (family == DatabaseFamily.MariaDb)
                    Add("portable-uuid", Sql.BinToUuid(Convert.FromHexString("00112233445566778899AABBCCDDEEFF")), guid.ToString());
            }
            var integer = ExpressionOperand.Capture(-7, SqlTypes.Int32);
            Add("arithmetic-divide", integer.IntegerDivide(2), "-3");
            Add("arithmetic-zero", integer.IntegerDivide(0), family == DatabaseFamily.PostgreSql ? "error-22012" : null);
            Add("arithmetic-remainder", integer.Modulo(2), "-1");
            Add("promoted-abs-overflow", ExpressionOperand.Capture(long.MinValue, SqlTypes.Int64).Abs(), "error-22003");
            Add("promoted-abs-min-int", ExpressionOperand.Capture(int.MinValue, SqlTypes.Int32).Abs(), "2147483648");
            Add("promoted-abs-float", ExpressionOperand.Capture(-2.75D, SqlTypes.Float64).Abs(), "2.75");
            Add("promoted-abs-null", ExpressionOperand.Capture((int?)null, SqlTypes.NullableInt32).Abs(), null);
            Add("promoted-abs-decimal", ExpressionOperand.Capture(decimal.MinValue, SqlTypes.Decimal).Abs(), "79228162514264337593543950335");
            Add("promoted-abs-scale", ExpressionOperand.Capture(-0.0000000000000000000000000001m, SqlTypes.Decimal).Abs(), "0.0000000000000000000000000001");
            Add("text-length64", ExpressionOperand.Capture("a😀é", SqlTypes.Text).Length(), "3");
            Add("text-length64-null", ExpressionOperand.Capture((string?)null, SqlTypes.NullableText).LengthNullable(), null);
            Add("arithmetic-negative", integer.Negate(), "7");
            Add("arithmetic-add", integer.Add(9), "2");
            Add("arithmetic-subtract", integer.Subtract(3), "-10");
            Add("arithmetic-multiply", integer.Multiply(3), "-21");
            Add("arithmetic-float-divide", ExpressionOperand.Capture(7D, SqlTypes.Float64).Divide(2D), "3.5");
            var op = Sql.Power(2D, 3D).GetScalarOperator(SqlTypes.Float64, SqlTypes.Float64);
            Add("model-operator-power", op.GetConstructor()((op.GetArg2(), Sql.Value(2D, SqlTypes.Float64))), "9");
            Add("model-operator-bit-swap", Sql.BitXor(5, 3).Swap(), "6");
            Add("power", Sql.Power(2D, 3D), "8");
            Add("atan2", Sql.Atan2(0D, 4D), "0");
            Add("round", Sql.Round(1.125, 2), "1.13");
            Add("root", Sql.Root(81D, 4D), "3");
            Add("null-sin", Sql.SinNullable((double?)null), null);
            Add("bits", Sql.BitAnd(-7, 3), "1");
            Add("xor", Sql.BitXor(int.MinValue, 3), "-2147483645");
            Add("bit-count", Sql.BitCount(-1), "32");
            Add("left-shift", Sql.Shl(1, 31), "-2147483648");
            Add("right-shift", Sql.Shr(-8, 2), "-2");
            Add("substring", Sql.Substring("a😀bc", 2, 2), "😀b");
            Add("ws-frozen", Sql.ConcatWs(":", new string?[] { null, "x", "", "y" }), "x::y");
            Add("ws-null-separator", Sql.ConcatWs((string?)null, new string?[] { "a", "b" }), null);
            Add("ws-null-values", Sql.ConcatWs(":", new string?[] { null, null }), "");
            Add("empty-concat", Sql.Concat(), null);
            Add("concat-many", Sql.Concat(new string?[] { "a", "😀", "b" }), "a😀b");
            Add("concat-characters", Sql.Concat(Sql.Upper("a"), "😀".ToCharArray()), "A😀");
            Add("concat-null", Sql.ConcatNullable("x", (string?)null), null);
            Add("concat-number-text", NumberAndText(-42, "λ"), "-42λ");
            Add("concat-null-number", NumberAndText(null, "λ"), null);
            Add("concat-null-text", NumberAndText(-42, null), null);
            Add("position", Sql.Position("abcabc", "b", 4), "5");
            Add("overlay", Sql.Overlay("abc", "z", 2), "azc");
            Add("digits", Sql.Digits(-43), "0000000043");
            Add("digits-min", Sql.Digits(int.MinValue), "2147483648");
            Add("digits-null", Sql.DigitsNullable((int?)null), null);
            Add("length-alias", Sql.Length("a😀c"), "3");
            Add("trim-chars", Sql.Trim("..inner..", "."), "inner");
            Add("ltrim-chars", Sql.Ltrim("..inner..", "."), "inner..");
            Add("rtrim-chars", Sql.Rtrim("..inner..", "."), "..inner");
            Add("octets", Sql.OctetLength("😀"), "4");
            Add("binary-length", Sql.BinaryLength(bytes), "4");
            Add("binary-slice", Sql.BinarySubstring(bytes, 2, 2), "ff41");
            Add("binary-overlay", Sql.BinaryOverlay(bytes, new byte[] { 95 }, 2, 1), "005f4100");
            Add("binary-concat", Sql.BinaryConcat(new byte[] { 0, 255 }, new byte[] { 0, 7 }), "00ff0007");
            Add("trunc-date-month", Sql.Trunc(origin, SqlDatePart.Month), "2024-02-01");
            var timestamp = new DateTime(2024, 2, 29, 23, 59, 59).AddTicks(9_999_990);
            var boundary = new DateTime(2024, 2, 29, 23, 59, 59).AddTicks(9_999_990);
            Add("duration-midnight-positive", Sql.TimestampDiff(boundary.AddTicks(10), boundary), "1");
            Add("duration-midnight-negative", Sql.LocalDateTimeDiff(boundary, boundary.AddTicks(10)), "-1");
            Add("duration-negative-days", Sql.TimestampDiff(boundary, boundary.AddDays(3).AddTicks(10)), "-259200000001");
            Add("duration-zero", Sql.LocalDateTimeDiff(boundary, boundary), "0");
            Add("duration-null", Sql.TimestampDiffNullable((DateTime?)null, boundary), null);
            Add("difference-calendar-year", Sql.DateDiff(SqlDatePart.Year, new DateOnly(2023, 12, 31), new DateOnly(2024, 1, 1)), "1");
            Add("difference-calendar-month", Sql.LocalDateDiff(SqlDatePart.Month, new DateOnly(2024, 1, 31), new DateOnly(2023, 12, 31)), "-1");
            Add("difference-negative-minute", Sql.TimestampDiff(SqlDatePart.Minute, timestamp, timestamp.AddSeconds(-119)), "-1");
            Add("difference-cross-midnight", Sql.LocalDateTimeDiff(SqlDatePart.Second, timestamp, timestamp.AddTicks(10)), "0");
            Add("difference-null", Sql.DateDiffNullable(SqlDatePart.Day, (DateOnly?)null, origin), null);
            Add("shift-month-boundary", Sql.DateAdd(new DateOnly(2024, 1, 31), 1, SqlDatePart.Month), "2024-02-29");
            Add("shift-year-boundary", Sql.LocalDateAdd(new DateOnly(2000, 2, 29), 1, SqlDatePart.Year), "2001-02-28");
            Add("shift-sub-month", Sql.DateSub(new DateOnly(2024, 3, 31), 1, SqlDatePart.Month), "2024-02-29");
            Add("shift-below-midnight", Sql.LocalDateSub(origin, 1, SqlDatePart.Hour), "2024-02-27");
            Add("shift-ts-second", Sql.TimestampAdd(timestamp, 1, SqlDatePart.Second), "2024-03-01 00:00:00.999999");
            Add("shift-ts-day", Sql.LocalDateTimeSub(timestamp, 1), "2024-02-28 23:59:59.999999");
            Add("shift-ts-leap", Sql.TimestampSub(timestamp, 1, SqlDatePart.Year), "2023-02-28 23:59:59.999999");
            Add("shift-ts-null", Sql.LocalDateTimeAddNullable(timestamp, (int?)null, SqlDatePart.Month), null);
            Add("trunc-timestamp-month", Sql.Trunc(timestamp, SqlDatePart.Month), "2024-02-01 00:00:00");
            Add("trunc-timestamp-second", Sql.Trunc(timestamp, SqlDatePart.Second), "2024-02-29 23:59:59");
            Add("trunc-timestamp-null", Sql.TruncNullable((DateTime?)null, SqlDatePart.Minute), null);
            var fractional = new TimeOnly(1, 2, 3).Add(TimeSpan.FromTicks(4_567_890));
            Add("extract-calendar-quarter", Sql.Extract(origin, SqlDatePart.Quarter), "1");
            Add("extract-iso-week", Sql.ExtractLarge(new DateOnly(2019, 12, 30), SqlDatePart.Week), "1");
            Add("extract-fraction", Sql.Extract(fractional, SqlDatePart.Microsecond, SqlTypes.Int64), family == DatabaseFamily.PostgreSql ? "3456789" : "456789");
            Add("extract-optional", Sql.ExtractNullable((DateOnly?)null, SqlDatePart.Year, SqlTypes.NullableInt32), null);
            Add("extract-float", Sql.Extract(origin, SqlDatePart.Day, SqlTypes.Float64), "28");
            Add("microsecond", Sql.Microsecond(fractional), family == DatabaseFamily.PostgreSql ? "3456789" : "456789");
            Add("text-date", Sql.Date("2024-2-29"), "2024-02-29");
            Add("text-clock", Sql.LocalTime("23:59:59.123456000"), "23:59:59.123456");
            Add("text-invalid", Sql.LocalDateTime("not-a-timestamp"), null);
            Add("clock-precision-3", Sql.CurrentTimestamp(3), "true");
            Add("clock-precision-literal", Sql.CurrentLocalDateTime(Sql.Literal(5, SqlTypes.Int32)), "true");
            Add("clock-precision-6", Sql.Now(ExpressionOperand.Capture(6, SqlTypes.Int32)), "true");
            Add("clock-precision-invalid", Sql.Now(ExpressionOperand.Capture(7, SqlTypes.Int32)), "error-21000");
            Add("date-add", Sql.DateAdd(origin, 1), "2024-02-29");
            Add("date-diff", Sql.DateDiff(origin, origin.AddDays(1)), "-1");
            Add("iso-week", Sql.Week(new DateOnly(2019, 12, 30)), "1");
            Add("sunday", Sql.DayOfWeek(new DateOnly(2021, 1, 3)), "1");
            Add("iso-sunday", Sql.IsoDayOfWeek(new DateOnly(2021, 1, 3)), "7");
            Add("format-date-text", Sql.ToChar(origin), "2024-02-28");
            Add("quarter", Sql.Quarter(origin), "1");
            Add("century", Sql.Century(new DateOnly(2000, 1, 1)), "20");
            Add("uuid-to-bytes", Sql.UuidToBin(guid), "00112233445566778899aabbccddeeff");
            if (family != DatabaseFamily.MariaDb)
                Add("uuid-roundtrip", Sql.BinToUuid(Sql.UuidToBin(guid)), guid.ToString("D"));
            if (family == DatabaseFamily.PostgreSql)
            {
                Add("mask-date", Sql.ToDate("29/02/2024", "DD/MM/YYYY"), "2024-02-29");
                Add("mask-localdate-null", Sql.ToLocalDateNullable((string?)null, "DD/MM/YYYY"), null);
                Add("mask-time", Sql.ToTimestamp("2024/02/29-12:34:56", "YYYY/MM/DD-HH24:MI:SS"), "2024-02-29 12:34:56");
                Add("mask-local-timestamp", Sql.ToLocalDateTime("2024/02/29-12:34:56", "YYYY/MM/DD-HH24:MI:SS"), "2024-02-29 12:34:56");
                Add("mask-text", Sql.ToChar(origin, "DD/MM/YYYY"), "28/02/2024");
                Add("timetz-midnight", Sql.OffsetTime("00:00Z"), "00:00:00+00");
                Add("timetz-24", Sql.OffsetTime("24:00Z"), "24:00:00+00");
                Add("timetz-microsecond", Sql.OffsetTime("01:02:03.000001-00:00:01"), "01:02:03.000001-00:00:01");
                Add("timetz-offset-boundary", Sql.OffsetTime("12:34:56.123456+15:59:59"), "12:34:56.123456+15:59:59");
                Add("timetz-null", Sql.OffsetTimeNullable((SqlOffsetTime?)null), null);
                Add("timetz-clock", Sql.CurrentOffsetTime(), "true");
                Add("epoch32", Sql.Epoch(new DateOnly(1969, 12, 31)), "-86400");
                Add("millisecond", Sql.Millisecond(fractional), "3456");
                Add("text-offset-date-time-utc", Sql.OffsetDateTime("2024-02-29T12:34:56.123456Z"), "2024-02-29 12:34:56.123456+00");
                Add("text-offset-date-time-null", Sql.OffsetDateTime("not-a-date"), null);
                Add("offset-date-time-utc", Sql.OffsetDateTime(DateTimeOffset.UnixEpoch), "1970-01-01 00:00:00+00");
                Add("current-offset-date-time-utc", Sql.CurrentOffsetDateTime(), "true");
                var offsetClock = new SqlOffsetTime(123_456_000, -3_723);
                var fixedPoint = SqlTypes.Define(SqlTypes.Decimal.Descriptor with { Facets = new(Precision: 12, Scale: 6) }, SqlTypes.Decimal);
                Add("extract-numeric-seconds", Sql.Extract(fractional, SqlDatePart.Second, fixedPoint), "3.456789");
                Add("extract-timezone", Sql.Extract(offsetClock, SqlDatePart.Timezone), "-3723");
                Add("timezone", Sql.Timezone(offsetClock), "-3723");
                Add("timezone-hour", Sql.TimezoneHour(offsetClock), "-1");
                Add("timezone-minute", Sql.TimezoneMinute(offsetClock), "-2");
                Add("timezone-null", Sql.TimezoneNullable((SqlOffsetTime?)null), null);
                Add("epoch64", Sql.EpochLarge(new DateOnly(2100, 1, 1)), "4102444800");
                Add("binary-trim", Sql.BinaryTrim(bytes, new byte[] { 0, 255 }), "41");
                Add("split-part", Sql.SplitPart("a:b:c", ":", 2), "b");
            }
            else
            {
                Add("extract-small-overflow", Sql.Extract(fractional, SqlDatePart.Microsecond, SqlTypes.Int16), "error-21000");
                byte[] message = [0, 255];
                byte[] key = [1, 2, 3];
                Add("vendor-aes", Sql.VendorAesEncrypt(message, key), "7ecd59cddc9526916c61d0ff8455cf68");
                Add("vendor-aes-roundtrip", Sql.VendorAesDecryptNullable(Sql.VendorAesEncrypt(message, key), key), "00ff");
                Add("vendor-deflate-empty", Sql.VendorUncompressNullable(Sql.VendorCompress(Array.Empty<byte>())), "");
                Add("vendor-deflate-null", Sql.VendorCompressNullable((byte[]?)null), null);
                Add("vendor-aes-empty", Sql.VendorAesDecryptNullable(Sql.VendorAesEncrypt(Array.Empty<byte>(), key), key), "");
                Add("vendor-deflate-roundtrip", Sql.VendorUncompressNullable(Sql.VendorCompress(message)), "00ff");
                Add("vendor-deflate-length", Sql.VendorUncompressedLengthNullable(Sql.VendorCompress(message)), "2");
                Add("vendor-sha1-text", Sql.VendorSha1("abc"), "a9993e364706816aba3e25717850c26c9cd0d89d");
                Add("vendor-sha1-binary", Sql.VendorSha1(message),
                    Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes("aa3e5dcdd77b153f2e59bd0d8794fde33cb4e486")).ToLowerInvariant());
                Add("vendor-sha2-text", Sql.VendorSha2("abc", 256), "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
                Add("vendor-bad-sha2-size", Sql.VendorSha2(message, 255), null);
                Add("substring-index", Sql.SubstringIndex("a:b:c", ":", 2), "a:b");
                if (family == DatabaseFamily.MariaDb)
                {
                    Add("vendor-des-roundtrip", Sql.VendorDesDecryptNullable(Sql.VendorDesEncrypt(message, key), key), "00ff");
                    Add("vendor-des-keyfile-roundtrip", Sql.VendorDesDecryptNullable(Sql.VendorDesEncrypt(message)), "00ff");
                    Add("vendor-legacy-codec-roundtrip", Sql.VendorDecode(Sql.VendorEncode(message, key), key), "00ff");
                    Add("vendor-password", Sql.VendorPassword("hello"), "*6B4F89A54E2D27ECD7E8DA05B4AB8FD9D1D8B119");
                }
            }

            void Add<T>(string id, Field<T> field, string? expected)
            {
                var writer = new Writer(family, numbered: family == DatabaseFamily.PostgreSql, rules: new TemporalGrammarRules(), vendorSettings: true);
                writer.Visit(field.Node, 0);
                json.WriteStartObject();
                json.WriteString("engine", family.ToString());
                json.WriteString("case", id);
                json.WriteString("sql", writer.Sql);
                json.WriteString("type", field.TypeDescriptor.Id.Value);
                json.WriteString("expected", expected);
                json.WriteStartArray("arguments");
                var visitor = new Arguments(json);
                foreach (var occurrence in writer.Parameters)
                    field.Captured.Accept(occurrence, visitor);
                json.WriteEndArray();
                json.WriteEndObject();
            }
        }
        json.WriteEndArray();
    }
}
