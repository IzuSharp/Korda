using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ScalarFunctionCases
{
    private sealed record Shape(string Name, string Arguments, IField Field, int FieldOnlyOperands = 0, string? ModelFactory = null, IField? ModelOperand = null, string? OperandType = null);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, bool bitPositionsOnly = false)
    {
        var advertised = profiles.Where(p => p.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            .Select(p => p with { Name = p.Name + "-vendor", Profile = p.Profile with
            {
                Settings = p.Profile.Settings.SetItem("block_encryption_mode", "aes-128-ecb")
                    .SetItem("have_compress", "YES").SetItem("old_passwords", "0")
            } });
        profiles = [.. profiles, .. advertised];
        var indices = new Dictionary<SlotId, int>();
        Field<T>[] Fields<T>(SqlType<T> type) => Enumerable.Range(0, 5).Select(index =>
        {
            var parameter = Sql.Param("p" + index, type);
            indices.Add(parameter.Id, index);
            return Sql.Value(parameter);
        }).ToArray();
        var binaries = Fields(SqlTypes.Binary);
        var nullableBinaries = Fields(SqlTypes.NullableBinary);
        var texts = Fields(SqlTypes.Text);
        var nullableTexts = Fields(SqlTypes.NullableText);
        var integers = Fields(SqlTypes.Int32);
        var doubles = Fields(SqlTypes.Float64);
        var liftedIntegers = Fields(SqlTypes.NullableInt32);
        var liftedDoubles = Fields(SqlTypes.NullableFloat64);
        var dates = Fields(SqlTypes.Date);
        var nullableDates = Fields(SqlTypes.NullableDate);
        var times = Fields(SqlTypes.Time);
        var nullableTimes = Fields(SqlTypes.NullableTime);
        var timestamps = Fields(SqlTypes.Timestamp);
        var nullableTimestamps = Fields(SqlTypes.NullableTimestamp);
        var instants = Fields(SqlTypes.TimestampTz);
        var nullableInstants = Fields(SqlTypes.NullableTimestampTz);
        var uuids = Fields(SqlTypes.Uuid);
        var nullableUuids = Fields(SqlTypes.NullableUuid);
        var offsets = Fields(SqlTypes.OffsetTime);
        var nullableOffsets = Fields(SqlTypes.NullableOffsetTime);
        var shorts = Fields(SqlTypes.Int16);
        var nullableShorts = Fields(SqlTypes.NullableInt16);
        var longs = Fields(SqlTypes.Int64);
        var nullableLongs = Fields(SqlTypes.NullableInt64);
        var singles = Fields(SqlTypes.Float32);
        var nullableSingles = Fields(SqlTypes.NullableFloat32);
        var decimals = Fields(SqlTypes.Decimal);
        var nullableDecimals = Fields(SqlTypes.NullableDecimal);
        Shape[] shapes = [
            new("WithAbsValue", "dd", Sql.Abs(doubles[0]).WithAbsValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Abs", ModelOperand: Sql.Abs(doubles[0]).GetAbsValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAcosValue", "dd", Sql.Acos(doubles[0]).WithAcosValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Acos", ModelOperand: Sql.Acos(doubles[0]).GetAcosValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAcoshValue", "dd", Sql.Acosh(doubles[0]).WithAcoshValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Acosh", ModelOperand: Sql.Acosh(doubles[0]).GetAcoshValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAcotValue", "dd", Sql.Acot(doubles[0]).WithAcotValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Acot", ModelOperand: Sql.Acot(doubles[0]).GetAcotValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAcothValue", "dd", Sql.Acoth(doubles[0]).WithAcothValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Acoth", ModelOperand: Sql.Acoth(doubles[0]).GetAcothValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAsciiString", "ss", Sql.Ascii(texts[0]).WithAsciiString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Ascii", ModelOperand: Sql.Ascii(texts[0]).GetAsciiString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithAsinValue", "dd", Sql.Asin(doubles[0]).WithAsinValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Asin", ModelOperand: Sql.Asin(doubles[0]).GetAsinValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAsinhValue", "dd", Sql.Asinh(doubles[0]).WithAsinhValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Asinh", ModelOperand: Sql.Asinh(doubles[0]).GetAsinhValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAtan2X", "ddd", Sql.Atan2(doubles[0], doubles[1]).WithAtan2X(doubles[2]), FieldOnlyOperands: 7, ModelFactory: "Atan2", ModelOperand: Sql.Atan2(doubles[0], doubles[1]).GetAtan2X()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAtan2Y", "ddd", Sql.Atan2(doubles[0], doubles[1]).WithAtan2Y(doubles[2]), FieldOnlyOperands: 7, ModelFactory: "Atan2", ModelOperand: Sql.Atan2(doubles[0], doubles[1]).GetAtan2Y()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAtanValue", "dd", Sql.Atan(doubles[0]).WithAtanValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Atan", ModelOperand: Sql.Atan(doubles[0]).GetAtanValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithAtanhValue", "dd", Sql.Atanh(doubles[0]).WithAtanhValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Atanh", ModelOperand: Sql.Atanh(doubles[0]).GetAtanhValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithBinToUuidBytes", "bb", Sql.BinToUuid(binaries[0]).WithBinToUuidBytes(binaries[1]), FieldOnlyOperands: 3, ModelFactory: "BinToUuid", ModelOperand: Sql.BinToUuid(binaries[0]).GetBinToUuidBytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryBitLengthBytes", "bb", Sql.BinaryBitLength(binaries[0]).WithBinaryBitLengthBytes(binaries[1]), FieldOnlyOperands: 3, ModelFactory: "BinaryBitLength", ModelOperand: Sql.BinaryBitLength(binaries[0]).GetBinaryBitLengthBytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryConcatBytes1", "bbb", Sql.BinaryConcat(binaries[0], binaries[1]).WithBinaryConcatBytes1(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryConcat", ModelOperand: Sql.BinaryConcat(binaries[0], binaries[1]).GetBinaryConcatBytes1()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryConcatBytes2", "bbb", Sql.BinaryConcat(binaries[0], binaries[1]).WithBinaryConcatBytes2(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryConcat", ModelOperand: Sql.BinaryConcat(binaries[0], binaries[1]).GetBinaryConcatBytes2()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryLengthBytes", "bb", Sql.BinaryLength(binaries[0]).WithBinaryLengthBytes(binaries[1]), FieldOnlyOperands: 3, ModelFactory: "BinaryLength", ModelOperand: Sql.BinaryLength(binaries[0]).GetBinaryLengthBytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryLtrimBytes", "bbb", Sql.BinaryLtrim(binaries[0], binaries[1]).WithBinaryLtrimBytes(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryLtrim", ModelOperand: Sql.BinaryLtrim(binaries[0], binaries[1]).GetBinaryLtrimBytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryLtrimCharacters", "bbb", Sql.BinaryLtrim(binaries[0], binaries[1]).WithBinaryLtrimCharacters(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryLtrim", ModelOperand: Sql.BinaryLtrim(binaries[0], binaries[1]).GetBinaryLtrimCharacters()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryMd5Bytes", "bb", Sql.BinaryMd5(binaries[0]).WithBinaryMd5Bytes(binaries[1]), FieldOnlyOperands: 3, ModelFactory: "BinaryMd5", ModelOperand: Sql.BinaryMd5(binaries[0]).GetBinaryMd5Bytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryOctetLengthBytes", "bb", Sql.BinaryOctetLength(binaries[0]).WithBinaryOctetLengthBytes(binaries[1]), FieldOnlyOperands: 3, ModelFactory: "BinaryOctetLength", ModelOperand: Sql.BinaryOctetLength(binaries[0]).GetBinaryOctetLengthBytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryOverlayIn", "bbib", Sql.BinaryOverlay(binaries[0], binaries[1], integers[2]).WithBinaryOverlayIn(binaries[3]), FieldOnlyOperands: 15, ModelFactory: "BinaryOverlay", ModelOperand: Sql.BinaryOverlay(binaries[0], binaries[1], integers[2]).GetBinaryOverlayIn()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryOverlayLength", "bbiii", Sql.BinaryOverlay(binaries[0], binaries[1], integers[2], integers[3]).WithBinaryOverlayLength(integers[4]), FieldOnlyOperands: 31, ModelFactory: "BinaryOverlay", ModelOperand: Sql.BinaryOverlay(binaries[0], binaries[1], integers[2], integers[3]).GetBinaryOverlayLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBinaryOverlayPlacing", "bbib", Sql.BinaryOverlay(binaries[0], binaries[1], integers[2]).WithBinaryOverlayPlacing(binaries[3]), FieldOnlyOperands: 15, ModelFactory: "BinaryOverlay", ModelOperand: Sql.BinaryOverlay(binaries[0], binaries[1], integers[2]).GetBinaryOverlayPlacing()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryOverlayStartIndex", "bbii", Sql.BinaryOverlay(binaries[0], binaries[1], integers[2]).WithBinaryOverlayStartIndex(integers[3]), FieldOnlyOperands: 15, ModelFactory: "BinaryOverlay", ModelOperand: Sql.BinaryOverlay(binaries[0], binaries[1], integers[2]).GetBinaryOverlayStartIndex()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBinaryPositionIn", "bbb", Sql.BinaryPosition(binaries[0], binaries[1]).WithBinaryPositionIn(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryPosition", ModelOperand: Sql.BinaryPosition(binaries[0], binaries[1]).GetBinaryPositionIn()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryPositionSearch", "bbb", Sql.BinaryPosition(binaries[0], binaries[1]).WithBinaryPositionSearch(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryPosition", ModelOperand: Sql.BinaryPosition(binaries[0], binaries[1]).GetBinaryPositionSearch()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryPositionStartIndex", "bbii", Sql.BinaryPosition(binaries[0], binaries[1], integers[2]).WithBinaryPositionStartIndex(integers[3]), FieldOnlyOperands: 15, ModelFactory: "BinaryPosition", ModelOperand: Sql.BinaryPosition(binaries[0], binaries[1], integers[2]).GetBinaryPositionStartIndex()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBinaryRtrimBytes", "bbb", Sql.BinaryRtrim(binaries[0], binaries[1]).WithBinaryRtrimBytes(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryRtrim", ModelOperand: Sql.BinaryRtrim(binaries[0], binaries[1]).GetBinaryRtrimBytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryRtrimCharacters", "bbb", Sql.BinaryRtrim(binaries[0], binaries[1]).WithBinaryRtrimCharacters(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryRtrim", ModelOperand: Sql.BinaryRtrim(binaries[0], binaries[1]).GetBinaryRtrimCharacters()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinarySubstringLength", "biii", Sql.BinarySubstring(binaries[0], integers[1], integers[2]).WithBinarySubstringLength(integers[3]), FieldOnlyOperands: 15, ModelFactory: "BinarySubstring", ModelOperand: Sql.BinarySubstring(binaries[0], integers[1], integers[2]).GetBinarySubstringLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBinarySubstringStartingPosition", "bii", Sql.BinarySubstring(binaries[0], integers[1]).WithBinarySubstringStartingPosition(integers[2]), FieldOnlyOperands: 7, ModelFactory: "BinarySubstring", ModelOperand: Sql.BinarySubstring(binaries[0], integers[1]).GetBinarySubstringStartingPosition()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBinarySubstringString", "bib", Sql.BinarySubstring(binaries[0], integers[1]).WithBinarySubstringString(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinarySubstring", ModelOperand: Sql.BinarySubstring(binaries[0], integers[1]).GetBinarySubstringString()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryTrimBytes", "bbb", Sql.BinaryTrim(binaries[0], binaries[1]).WithBinaryTrimBytes(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryTrim", ModelOperand: Sql.BinaryTrim(binaries[0], binaries[1]).GetBinaryTrimBytes()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBinaryTrimCharacters", "bbb", Sql.BinaryTrim(binaries[0], binaries[1]).WithBinaryTrimCharacters(binaries[2]), FieldOnlyOperands: 7, ModelFactory: "BinaryTrim", ModelOperand: Sql.BinaryTrim(binaries[0], binaries[1]).GetBinaryTrimCharacters()!.AsField(SqlTypes.Binary), OperandType: nameof(SqlTypes.Binary)),
            new("WithBitCountValue", "ii", Sql.BitCount(integers[0]).WithBitCountValue(integers[1]), FieldOnlyOperands: 3, ModelFactory: "BitCount", ModelOperand: Sql.BitCount(integers[0]).GetBitCountValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBitLengthString", "ss", Sql.BitLength(texts[0]).WithBitLengthString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "BitLength", ModelOperand: Sql.BitLength(texts[0]).GetBitLengthString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithCbrtValue", "dd", Sql.Cbrt(doubles[0]).WithCbrtValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Cbrt", ModelOperand: Sql.Cbrt(doubles[0]).GetCbrtValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithCeilValue", "dd", Sql.Ceil(doubles[0]).WithCeilValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Ceil", ModelOperand: Sql.Ceil(doubles[0]).GetCeilValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithCharLengthString", "ss", Sql.CharLength(texts[0]).WithCharLengthString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "CharLength", ModelOperand: Sql.CharLength(texts[0]).GetCharLengthString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithChrValue", "ii", Sql.Chr(integers[0]).WithChrValue(integers[1]), FieldOnlyOperands: 3, ModelFactory: "Chr", ModelOperand: Sql.Chr(integers[0]).GetChrValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithCosValue", "dd", Sql.Cos(doubles[0]).WithCosValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Cos", ModelOperand: Sql.Cos(doubles[0]).GetCosValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithCoshValue", "dd", Sql.Cosh(doubles[0]).WithCoshValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Cosh", ModelOperand: Sql.Cosh(doubles[0]).GetCoshValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithCotValue", "dd", Sql.Cot(doubles[0]).WithCotValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Cot", ModelOperand: Sql.Cot(doubles[0]).GetCotValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithCothValue", "dd", Sql.Coth(doubles[0]).WithCothValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Coth", ModelOperand: Sql.Coth(doubles[0]).GetCothValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithDateAddDate", "aia", Sql.DateAdd(dates[0], integers[1]).WithDateAddDate(dates[2]), FieldOnlyOperands: 7, ModelFactory: "DateAdd", ModelOperand: Sql.DateAdd(dates[0], integers[1]).GetDateAddDate()!.AsField(SqlTypes.Date), OperandType: nameof(SqlTypes.Date)),
            new("WithDateAddInterval", "aii", Sql.DateAdd(dates[0], integers[1]).WithDateAddInterval(integers[2]), FieldOnlyOperands: 7, ModelFactory: "DateAdd", ModelOperand: Sql.DateAdd(dates[0], integers[1]).GetDateAddInterval()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithDegreesRadians", "dd", Sql.Deg(doubles[0]).WithDegreesRadians(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Deg", ModelOperand: Sql.Deg(doubles[0]).GetDegreesRadians()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithDigitsValue", "ii", Sql.Digits(integers[0]).WithDigitsValue(integers[1]), FieldOnlyOperands: 3, ModelFactory: "Digits", ModelOperand: Sql.Digits(integers[0]).GetDigitsValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithExpValue", "dd", Sql.Exp(doubles[0]).WithExpValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Exp", ModelOperand: Sql.Exp(doubles[0]).GetExpValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithFloorValue", "dd", Sql.Floor(doubles[0]).WithFloorValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Floor", ModelOperand: Sql.Floor(doubles[0]).GetFloorValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithLeftLength", "sii", Sql.Left(texts[0], integers[1]).WithLeftLength(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Left", ModelOperand: Sql.Left(texts[0], integers[1]).GetLeftLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithLeftString", "sis", Sql.Left(texts[0], integers[1]).WithLeftString(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Left", ModelOperand: Sql.Left(texts[0], integers[1]).GetLeftString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithLnValue", "dd", Sql.Ln(doubles[0]).WithLnValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Ln", ModelOperand: Sql.Ln(doubles[0]).GetLnValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithLog10Value", "dd", Sql.Log10(doubles[0]).WithLog10Value(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Log10", ModelOperand: Sql.Log10(doubles[0]).GetLog10Value()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithLogBase", "dii", Sql.Log(doubles[0], integers[1]).WithLogBase(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Log", ModelOperand: Sql.Log(doubles[0], integers[1]).GetLogBase()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithLogValue", "did", Sql.Log(doubles[0], integers[1]).WithLogValue(doubles[2]), FieldOnlyOperands: 7, ModelFactory: "Log", ModelOperand: Sql.Log(doubles[0], integers[1]).GetLogValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithLowerString", "ss", Sql.Lower(texts[0]).WithLowerString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Lower", ModelOperand: Sql.Lower(texts[0]).GetLowerString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithLpadCharacter", "siss", Sql.Lpad(texts[0], integers[1], texts[2]).WithLpadCharacter(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Lpad", ModelOperand: Sql.Lpad(texts[0], integers[1], texts[2]).GetLpadCharacter()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithLpadLength", "sii", Sql.Lpad(texts[0], integers[1]).WithLpadLength(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Lpad", ModelOperand: Sql.Lpad(texts[0], integers[1]).GetLpadLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithLpadString", "sis", Sql.Lpad(texts[0], integers[1]).WithLpadString(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Lpad", ModelOperand: Sql.Lpad(texts[0], integers[1]).GetLpadString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithLtrimCharacters", "sss", Sql.Ltrim(texts[0], texts[1]).WithLtrimCharacters(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Ltrim", ModelOperand: Sql.Ltrim(texts[0], texts[1]).GetLtrimCharacters()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithLtrimString", "ss", Sql.Ltrim(texts[0]).WithLtrimString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Ltrim", ModelOperand: Sql.Ltrim(texts[0]).GetLtrimString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithMd5String", "ss", Sql.Md5(texts[0]).WithMd5String(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Md5", ModelOperand: Sql.Md5(texts[0]).GetMd5String()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithOctetLengthString", "ss", Sql.OctetLength(texts[0]).WithOctetLengthString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "OctetLength", ModelOperand: Sql.OctetLength(texts[0]).GetOctetLengthString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithOverlayIn", "ssis", Sql.Overlay(texts[0], texts[1], integers[2]).WithOverlayIn(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Overlay", ModelOperand: Sql.Overlay(texts[0], texts[1], integers[2]).GetOverlayIn()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithOverlayLength", "ssiii", Sql.Overlay(texts[0], texts[1], integers[2], integers[3]).WithOverlayLength(integers[4]), FieldOnlyOperands: 31, ModelFactory: "Overlay", ModelOperand: Sql.Overlay(texts[0], texts[1], integers[2], integers[3]).GetOverlayLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithOverlayPlacing", "ssis", Sql.Overlay(texts[0], texts[1], integers[2]).WithOverlayPlacing(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Overlay", ModelOperand: Sql.Overlay(texts[0], texts[1], integers[2]).GetOverlayPlacing()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithOverlayStartIndex", "ssii", Sql.Overlay(texts[0], texts[1], integers[2]).WithOverlayStartIndex(integers[3]), FieldOnlyOperands: 15, ModelFactory: "Overlay", ModelOperand: Sql.Overlay(texts[0], texts[1], integers[2]).GetOverlayStartIndex()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithPositionIn", "sss", Sql.Position(texts[0], texts[1]).WithPositionIn(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Position", ModelOperand: Sql.Position(texts[0], texts[1]).GetPositionIn()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithPositionSearch", "sss", Sql.Position(texts[0], texts[1]).WithPositionSearch(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Position", ModelOperand: Sql.Position(texts[0], texts[1]).GetPositionSearch()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithPositionStartIndex", "ssii", Sql.Position(texts[0], texts[1], integers[2]).WithPositionStartIndex(integers[3]), FieldOnlyOperands: 15, ModelFactory: "Position", ModelOperand: Sql.Position(texts[0], texts[1], integers[2]).GetPositionStartIndex()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithPowerBase", "ddd", Sql.Power(doubles[0], doubles[1]).WithPowerBase(doubles[2]), FieldOnlyOperands: 7, ModelFactory: "Power", ModelOperand: Sql.Power(doubles[0], doubles[1]).GetPowerBase()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithPowerExponent", "ddd", Sql.Power(doubles[0], doubles[1]).WithPowerExponent(doubles[2]), FieldOnlyOperands: 7, ModelFactory: "Power", ModelOperand: Sql.Power(doubles[0], doubles[1]).GetPowerExponent()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithRadiansDegrees", "dd", Sql.Rad(doubles[0]).WithRadiansDegrees(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Rad", ModelOperand: Sql.Rad(doubles[0]).GetRadiansDegrees()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithRepeatCount", "sii", Sql.Repeat(texts[0], integers[1]).WithRepeatCount(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Repeat", ModelOperand: Sql.Repeat(texts[0], integers[1]).GetRepeatCount()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithRepeatString", "sis", Sql.Repeat(texts[0], integers[1]).WithRepeatString(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Repeat", ModelOperand: Sql.Repeat(texts[0], integers[1]).GetRepeatString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithReplaceReplace", "ssss", Sql.Replace(texts[0], texts[1], texts[2]).WithReplaceReplace(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Replace", ModelOperand: Sql.Replace(texts[0], texts[1], texts[2]).GetReplaceReplace()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithReplaceSearch", "sss", Sql.Replace(texts[0], texts[1]).WithReplaceSearch(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Replace", ModelOperand: Sql.Replace(texts[0], texts[1]).GetReplaceSearch()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithReplaceString", "sss", Sql.Replace(texts[0], texts[1]).WithReplaceString(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Replace", ModelOperand: Sql.Replace(texts[0], texts[1]).GetReplaceString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithReverseString", "ss", Sql.Reverse(texts[0]).WithReverseString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Reverse", ModelOperand: Sql.Reverse(texts[0]).GetReverseString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithRightLength", "sii", Sql.Right(texts[0], integers[1]).WithRightLength(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Right", ModelOperand: Sql.Right(texts[0], integers[1]).GetRightLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithRightString", "sis", Sql.Right(texts[0], integers[1]).WithRightString(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Right", ModelOperand: Sql.Right(texts[0], integers[1]).GetRightString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithRootDegree", "ddd", Sql.Root(doubles[0], doubles[1]).WithRootDegree(doubles[2]), FieldOnlyOperands: 7, ModelFactory: "Root", ModelOperand: Sql.Root(doubles[0], doubles[1]).GetRootDegree()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithRootValue", "ddd", Sql.Root(doubles[0], doubles[1]).WithRootValue(doubles[2]), FieldOnlyOperands: 7, ModelFactory: "Root", ModelOperand: Sql.Root(doubles[0], doubles[1]).GetRootValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithRoundDecimals", "dii", Sql.Round(doubles[0], integers[1]).WithRoundDecimals(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Round", ModelOperand: Sql.Round(doubles[0], integers[1]).GetRoundDecimals()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithRoundValue", "dd", Sql.Round(doubles[0]).WithRoundValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Round", ModelOperand: Sql.Round(doubles[0]).GetRoundValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithRpadCharacter", "siss", Sql.Rpad(texts[0], integers[1], texts[2]).WithRpadCharacter(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Rpad", ModelOperand: Sql.Rpad(texts[0], integers[1], texts[2]).GetRpadCharacter()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithRpadLength", "sii", Sql.Rpad(texts[0], integers[1]).WithRpadLength(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Rpad", ModelOperand: Sql.Rpad(texts[0], integers[1]).GetRpadLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithRpadString", "sis", Sql.Rpad(texts[0], integers[1]).WithRpadString(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Rpad", ModelOperand: Sql.Rpad(texts[0], integers[1]).GetRpadString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithRtrimCharacters", "sss", Sql.Rtrim(texts[0], texts[1]).WithRtrimCharacters(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Rtrim", ModelOperand: Sql.Rtrim(texts[0], texts[1]).GetRtrimCharacters()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithRtrimString", "ss", Sql.Rtrim(texts[0]).WithRtrimString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Rtrim", ModelOperand: Sql.Rtrim(texts[0]).GetRtrimString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithSignValue", "dd", Sql.Sign(doubles[0]).WithSignValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Sign", ModelOperand: Sql.Sign(doubles[0]).GetSignValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithSinValue", "dd", Sql.Sin(doubles[0]).WithSinValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Sin", ModelOperand: Sql.Sin(doubles[0]).GetSinValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithSinhValue", "dd", Sql.Sinh(doubles[0]).WithSinhValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Sinh", ModelOperand: Sql.Sinh(doubles[0]).GetSinhValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithSpaceCount", "ii", Sql.Space(integers[0]).WithSpaceCount(integers[1]), FieldOnlyOperands: 3, ModelFactory: "Space", ModelOperand: Sql.Space(integers[0]).GetSpaceCount()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithSplitPartDelimiter", "ssis", Sql.SplitPart(texts[0], texts[1], integers[2]).WithSplitPartDelimiter(texts[3]), FieldOnlyOperands: 15, ModelFactory: "SplitPart", ModelOperand: Sql.SplitPart(texts[0], texts[1], integers[2]).GetSplitPartDelimiter()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithSplitPartN", "ssii", Sql.SplitPart(texts[0], texts[1], integers[2]).WithSplitPartN(integers[3]), FieldOnlyOperands: 15, ModelFactory: "SplitPart", ModelOperand: Sql.SplitPart(texts[0], texts[1], integers[2]).GetSplitPartN()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithSplitPartString", "ssis", Sql.SplitPart(texts[0], texts[1], integers[2]).WithSplitPartString(texts[3]), FieldOnlyOperands: 15, ModelFactory: "SplitPart", ModelOperand: Sql.SplitPart(texts[0], texts[1], integers[2]).GetSplitPartString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithSqrtValue", "dd", Sql.Sqrt(doubles[0]).WithSqrtValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Sqrt", ModelOperand: Sql.Sqrt(doubles[0]).GetSqrtValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithSquareValue", "dd", Sql.Square(doubles[0]).WithSquareValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Square", ModelOperand: Sql.Square(doubles[0]).GetSquareValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithSubstringIndexDelimiter", "ssis", Sql.SubstringIndex(texts[0], texts[1], integers[2]).WithSubstringIndexDelimiter(texts[3]), FieldOnlyOperands: 15, ModelFactory: "SubstringIndex", ModelOperand: Sql.SubstringIndex(texts[0], texts[1], integers[2]).GetSubstringIndexDelimiter()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithSubstringIndexN", "ssii", Sql.SubstringIndex(texts[0], texts[1], integers[2]).WithSubstringIndexN(integers[3]), FieldOnlyOperands: 15, ModelFactory: "SubstringIndex", ModelOperand: Sql.SubstringIndex(texts[0], texts[1], integers[2]).GetSubstringIndexN()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithSubstringIndexString", "ssis", Sql.SubstringIndex(texts[0], texts[1], integers[2]).WithSubstringIndexString(texts[3]), FieldOnlyOperands: 15, ModelFactory: "SubstringIndex", ModelOperand: Sql.SubstringIndex(texts[0], texts[1], integers[2]).GetSubstringIndexString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithSubstringLength", "siii", Sql.Substring(texts[0], integers[1], integers[2]).WithSubstringLength(integers[3]), FieldOnlyOperands: 15, ModelFactory: "Substring", ModelOperand: Sql.Substring(texts[0], integers[1], integers[2]).GetSubstringLength()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithSubstringStartingPosition", "sii", Sql.Substring(texts[0], integers[1]).WithSubstringStartingPosition(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Substring", ModelOperand: Sql.Substring(texts[0], integers[1]).GetSubstringStartingPosition()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithSubstringString", "sis", Sql.Substring(texts[0], integers[1]).WithSubstringString(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Substring", ModelOperand: Sql.Substring(texts[0], integers[1]).GetSubstringString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithTanValue", "dd", Sql.Tan(doubles[0]).WithTanValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Tan", ModelOperand: Sql.Tan(doubles[0]).GetTanValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithTanhValue", "dd", Sql.Tanh(doubles[0]).WithTanhValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Tanh", ModelOperand: Sql.Tanh(doubles[0]).GetTanhValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithToCharFormatMask", "ass", Sql.ToChar(dates[0], texts[1]).WithToCharFormatMask(texts[2]), FieldOnlyOperands: 7, ModelFactory: "ToChar", ModelOperand: Sql.ToChar(dates[0], texts[1]).GetToCharFormatMask()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithToCharValue", "aa", Sql.ToChar(dates[0]).WithToCharValue(dates[1]), FieldOnlyOperands: 3, ModelFactory: "ToChar", ModelOperand: Sql.ToChar(dates[0]).GetToCharValue()!.AsField(SqlTypes.Date), OperandType: nameof(SqlTypes.Date)),
            new("WithToDateFormatMask", "sss", Sql.ToDate(texts[0], texts[1]).WithToDateFormatMask(texts[2]), FieldOnlyOperands: 7, ModelFactory: "ToDate", ModelOperand: Sql.ToDate(texts[0], texts[1]).GetToDateFormatMask()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithToDateValue", "sss", Sql.ToDate(texts[0], texts[1]).WithToDateValue(texts[2]), FieldOnlyOperands: 7, ModelFactory: "ToDate", ModelOperand: Sql.ToDate(texts[0], texts[1]).GetToDateValue()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithToHexValue", "ii", Sql.ToHex(integers[0]).WithToHexValue(integers[1]), FieldOnlyOperands: 3, ModelFactory: "ToHex", ModelOperand: Sql.ToHex(integers[0]).GetToHexValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithToTimestampFormatMask", "sss", Sql.ToTimestamp(texts[0], texts[1]).WithToTimestampFormatMask(texts[2]), FieldOnlyOperands: 7, ModelFactory: "ToTimestamp", ModelOperand: Sql.ToTimestamp(texts[0], texts[1]).GetToTimestampFormatMask()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithToTimestampValue", "sss", Sql.ToTimestamp(texts[0], texts[1]).WithToTimestampValue(texts[2]), FieldOnlyOperands: 7, ModelFactory: "ToTimestamp", ModelOperand: Sql.ToTimestamp(texts[0], texts[1]).GetToTimestampValue()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithTranslateFrom", "ssss", Sql.Translate(texts[0], texts[1], texts[2]).WithTranslateFrom(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Translate", ModelOperand: Sql.Translate(texts[0], texts[1], texts[2]).GetTranslateFrom()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithTranslateString", "ssss", Sql.Translate(texts[0], texts[1], texts[2]).WithTranslateString(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Translate", ModelOperand: Sql.Translate(texts[0], texts[1], texts[2]).GetTranslateString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithTranslateTo", "ssss", Sql.Translate(texts[0], texts[1], texts[2]).WithTranslateTo(texts[3]), FieldOnlyOperands: 15, ModelFactory: "Translate", ModelOperand: Sql.Translate(texts[0], texts[1], texts[2]).GetTranslateTo()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithTrimCharacters", "sss", Sql.Trim(texts[0], texts[1]).WithTrimCharacters(texts[2]), FieldOnlyOperands: 7, ModelFactory: "Trim", ModelOperand: Sql.Trim(texts[0], texts[1]).GetTrimCharacters()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithTrimString", "ss", Sql.Trim(texts[0]).WithTrimString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Trim", ModelOperand: Sql.Trim(texts[0]).GetTrimString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithTruncDecimals", "dii", Sql.Trunc(doubles[0], integers[1]).WithTruncDecimals(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Trunc", ModelOperand: Sql.Trunc(doubles[0], integers[1]).GetTruncDecimals()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithTruncValue", "dd", Sql.Trunc(doubles[0]).WithTruncValue(doubles[1]), FieldOnlyOperands: 3, ModelFactory: "Trunc", ModelOperand: Sql.Trunc(doubles[0]).GetTruncValue()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithUpperString", "ss", Sql.Upper(texts[0]).WithUpperString(texts[1]), FieldOnlyOperands: 3, ModelFactory: "Upper", ModelOperand: Sql.Upper(texts[0]).GetUpperString()!.AsField(SqlTypes.Text), OperandType: nameof(SqlTypes.Text)),
            new("WithUuidToBinUuid", "gg", Sql.UuidToBin(uuids[0]).WithUuidToBinUuid(uuids[1]), FieldOnlyOperands: 3, ModelFactory: "UuidToBin", ModelOperand: Sql.UuidToBin(uuids[0]).GetUuidToBinUuid()!.AsField(SqlTypes.Uuid), OperandType: nameof(SqlTypes.Uuid)),
            new("WithWidthBucketBuckets", "dddii", Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).WithWidthBucketBuckets(integers[4]), FieldOnlyOperands: 31, ModelFactory: "WidthBucket", ModelOperand: Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).GetWidthBucketBuckets()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithWidthBucketField", "dddid", Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).WithWidthBucketField(doubles[4]), FieldOnlyOperands: 31, ModelFactory: "WidthBucket", ModelOperand: Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).GetWidthBucketField()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithWidthBucketHigh", "dddid", Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).WithWidthBucketHigh(doubles[4]), FieldOnlyOperands: 31, ModelFactory: "WidthBucket", ModelOperand: Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).GetWidthBucketHigh()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("WithWidthBucketLow", "dddid", Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).WithWidthBucketLow(doubles[4]), FieldOnlyOperands: 31, ModelFactory: "WidthBucket", ModelOperand: Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3]).GetWidthBucketLow()!.AsField(SqlTypes.Float64), OperandType: nameof(SqlTypes.Float64)),
            new("ApproxCountDistinct", "i", Sql.ApproxCountDistinct(integers[0]), FieldOnlyOperands: 1),
            new("ApproxCountLargeDistinct", "i", Sql.ApproxCountLargeDistinct(integers[0]), FieldOnlyOperands: 1),
            new("Avg", "D", Sql.Avg(liftedDoubles[0]), FieldOnlyOperands: 1),
            new("Avg", "E", Sql.Avg(nullableDecimals[0]), FieldOnlyOperands: 1),
            new("Avg", "F", Sql.Avg(nullableSingles[0]), FieldOnlyOperands: 1),
            new("Avg", "I", Sql.Avg(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("Avg", "K", Sql.Avg(nullableShorts[0]), FieldOnlyOperands: 1),
            new("Avg", "L", Sql.Avg(nullableLongs[0]), FieldOnlyOperands: 1),
            new("Avg", "d", Sql.Avg(doubles[0]), FieldOnlyOperands: 1),
            new("Avg", "e", Sql.Avg(decimals[0]), FieldOnlyOperands: 1),
            new("Avg", "f", Sql.Avg(singles[0]), FieldOnlyOperands: 1),
            new("Avg", "i", Sql.Avg(integers[0]), FieldOnlyOperands: 1),
            new("Avg", "k", Sql.Avg(shorts[0]), FieldOnlyOperands: 1),
            new("Avg", "l", Sql.Avg(longs[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "D", Sql.AvgDistinct(liftedDoubles[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "E", Sql.AvgDistinct(nullableDecimals[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "F", Sql.AvgDistinct(nullableSingles[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "I", Sql.AvgDistinct(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "K", Sql.AvgDistinct(nullableShorts[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "L", Sql.AvgDistinct(nullableLongs[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "d", Sql.AvgDistinct(doubles[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "e", Sql.AvgDistinct(decimals[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "f", Sql.AvgDistinct(singles[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "i", Sql.AvgDistinct(integers[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "k", Sql.AvgDistinct(shorts[0]), FieldOnlyOperands: 1),
            new("AvgDistinct", "l", Sql.AvgDistinct(longs[0]), FieldOnlyOperands: 1),
            new("Corr", "ID", Sql.Corr(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("Corr", "Id", Sql.Corr(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("Corr", "iD", Sql.Corr(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("Corr", "id", Sql.Corr(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("Count", "", Sql.Count(), FieldOnlyOperands: 0),
            new("Count", "i", Sql.Count(integers[0]), FieldOnlyOperands: 1),
            new("CountDistinct", "i", Sql.CountDistinct(integers[0]), FieldOnlyOperands: 1),
            new("CountLarge", "", Sql.CountLarge(), FieldOnlyOperands: 0),
            new("CountLarge", "i", Sql.CountLarge(integers[0]), FieldOnlyOperands: 1),
            new("CountLargeDistinct", "i", Sql.CountLargeDistinct(integers[0]), FieldOnlyOperands: 1),
            new("CovarPop", "ID", Sql.CovarPop(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("CovarPop", "Id", Sql.CovarPop(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("CovarPop", "iD", Sql.CovarPop(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("CovarPop", "id", Sql.CovarPop(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("CovarSamp", "ID", Sql.CovarSamp(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("CovarSamp", "Id", Sql.CovarSamp(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("CovarSamp", "iD", Sql.CovarSamp(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("CovarSamp", "id", Sql.CovarSamp(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("Median", "I", Sql.Median(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("Median", "i", Sql.Median(integers[0]), FieldOnlyOperands: 1),
            new("Product", "I", Sql.Product(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("Product", "i", Sql.Product(integers[0]), FieldOnlyOperands: 1),
            new("ProductDistinct", "I", Sql.ProductDistinct(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("ProductDistinct", "i", Sql.ProductDistinct(integers[0]), FieldOnlyOperands: 1),
            new("RegrAvgX", "ID", Sql.RegrAvgX(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrAvgX", "Id", Sql.RegrAvgX(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrAvgX", "iD", Sql.RegrAvgX(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrAvgX", "id", Sql.RegrAvgX(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrAvgY", "ID", Sql.RegrAvgY(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrAvgY", "Id", Sql.RegrAvgY(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrAvgY", "iD", Sql.RegrAvgY(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrAvgY", "id", Sql.RegrAvgY(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrCount", "ID", Sql.RegrCount(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrCount", "Id", Sql.RegrCount(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrCount", "iD", Sql.RegrCount(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrCount", "id", Sql.RegrCount(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrIntercept", "ID", Sql.RegrIntercept(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrIntercept", "Id", Sql.RegrIntercept(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrIntercept", "iD", Sql.RegrIntercept(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrIntercept", "id", Sql.RegrIntercept(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrR2", "ID", Sql.RegrR2(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrR2", "Id", Sql.RegrR2(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrR2", "iD", Sql.RegrR2(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrR2", "id", Sql.RegrR2(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSXX", "ID", Sql.RegrSXX(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSXX", "Id", Sql.RegrSXX(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSXX", "iD", Sql.RegrSXX(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSXX", "id", Sql.RegrSXX(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSXY", "ID", Sql.RegrSXY(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSXY", "Id", Sql.RegrSXY(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSXY", "iD", Sql.RegrSXY(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSXY", "id", Sql.RegrSXY(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSYY", "ID", Sql.RegrSYY(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSYY", "Id", Sql.RegrSYY(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSYY", "iD", Sql.RegrSYY(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSYY", "id", Sql.RegrSYY(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSlope", "ID", Sql.RegrSlope(liftedIntegers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSlope", "Id", Sql.RegrSlope(liftedIntegers[0], doubles[1]), FieldOnlyOperands: 3),
            new("RegrSlope", "iD", Sql.RegrSlope(integers[0], liftedDoubles[1]), FieldOnlyOperands: 3),
            new("RegrSlope", "id", Sql.RegrSlope(integers[0], doubles[1]), FieldOnlyOperands: 3),
            new("StddevPop", "I", Sql.StddevPop(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("StddevPop", "i", Sql.StddevPop(integers[0]), FieldOnlyOperands: 1),
            new("StddevSamp", "I", Sql.StddevSamp(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("StddevSamp", "i", Sql.StddevSamp(integers[0]), FieldOnlyOperands: 1),
            new("Sum", "D", Sql.Sum(liftedDoubles[0]), FieldOnlyOperands: 1),
            new("Sum", "E", Sql.Sum(nullableDecimals[0]), FieldOnlyOperands: 1),
            new("Sum", "F", Sql.Sum(nullableSingles[0]), FieldOnlyOperands: 1),
            new("Sum", "I", Sql.Sum(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("Sum", "K", Sql.Sum(nullableShorts[0]), FieldOnlyOperands: 1),
            new("Sum", "L", Sql.Sum(nullableLongs[0]), FieldOnlyOperands: 1),
            new("Sum", "d", Sql.Sum(doubles[0]), FieldOnlyOperands: 1),
            new("Sum", "e", Sql.Sum(decimals[0]), FieldOnlyOperands: 1),
            new("Sum", "f", Sql.Sum(singles[0]), FieldOnlyOperands: 1),
            new("Sum", "i", Sql.Sum(integers[0]), FieldOnlyOperands: 1),
            new("Sum", "k", Sql.Sum(shorts[0]), FieldOnlyOperands: 1),
            new("Sum", "l", Sql.Sum(longs[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "D", Sql.SumDistinct(liftedDoubles[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "E", Sql.SumDistinct(nullableDecimals[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "F", Sql.SumDistinct(nullableSingles[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "I", Sql.SumDistinct(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "K", Sql.SumDistinct(nullableShorts[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "L", Sql.SumDistinct(nullableLongs[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "d", Sql.SumDistinct(doubles[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "e", Sql.SumDistinct(decimals[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "f", Sql.SumDistinct(singles[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "i", Sql.SumDistinct(integers[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "k", Sql.SumDistinct(shorts[0]), FieldOnlyOperands: 1),
            new("SumDistinct", "l", Sql.SumDistinct(longs[0]), FieldOnlyOperands: 1),
            new("VarPop", "I", Sql.VarPop(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("VarPop", "i", Sql.VarPop(integers[0]), FieldOnlyOperands: 1),
            new("VarSamp", "I", Sql.VarSamp(liftedIntegers[0]), FieldOnlyOperands: 1),
            new("VarSamp", "i", Sql.VarSamp(integers[0]), FieldOnlyOperands: 1),
            new("CurrentOffsetTime", "", Sql.CurrentOffsetTime()),
            new("Extract", "oh", Sql.Extract(offsets[0], SqlDatePart.Hour)),
            new("ExtractLarge", "oh", Sql.ExtractLarge(offsets[0], SqlDatePart.Hour)),
            new("ExtractLargeNullable", "Oh", Sql.ExtractLargeNullable(nullableOffsets[0], SqlDatePart.Hour)),
            new("ExtractNullable", "Oh", Sql.ExtractNullable(nullableOffsets[0], SqlDatePart.Hour)),
            new("LocalDateTimeDiff", "cc", Sql.LocalDateTimeDiff(timestamps[0], timestamps[1])),
            new("LocalDateTimeDiffNullable", "CC", Sql.LocalDateTimeDiffNullable(nullableTimestamps[0], nullableTimestamps[1])),
            new("LocalDateTimeDiffNullable", "Cc", Sql.LocalDateTimeDiffNullable(nullableTimestamps[0], timestamps[1]), FieldOnlyOperands: 2),
            new("LocalDateTimeDiffNullable", "cC", Sql.LocalDateTimeDiffNullable(timestamps[0], nullableTimestamps[1]), FieldOnlyOperands: 1),
            new("OffsetTime", "o", Sql.OffsetTime(offsets[0])),
            new("OffsetTimeNullable", "O", Sql.OffsetTimeNullable(nullableOffsets[0])),
            new("TimestampDiff", "cc", Sql.TimestampDiff(timestamps[0], timestamps[1])),
            new("TimestampDiffNullable", "CC", Sql.TimestampDiffNullable(nullableTimestamps[0], nullableTimestamps[1])),
            new("TimestampDiffNullable", "Cc", Sql.TimestampDiffNullable(nullableTimestamps[0], timestamps[1]), FieldOnlyOperands: 2),
            new("TimestampDiffNullable", "cC", Sql.TimestampDiffNullable(timestamps[0], nullableTimestamps[1]), FieldOnlyOperands: 1),
            new("Timezone", "o", Sql.Timezone(offsets[0])),
            new("TimezoneHour", "o", Sql.TimezoneHour(offsets[0])),
            new("TimezoneHourNullable", "O", Sql.TimezoneHourNullable(nullableOffsets[0])),
            new("TimezoneMinute", "o", Sql.TimezoneMinute(offsets[0])),
            new("TimezoneMinuteNullable", "O", Sql.TimezoneMinuteNullable(nullableOffsets[0])),
            new("TimezoneNullable", "O", Sql.TimezoneNullable(nullableOffsets[0])),
            new("DateAdd", "aim", Sql.DateAdd(dates[0], integers[1], SqlDatePart.Month)),
            new("DateAddNullable", "AIm", Sql.DateAddNullable(nullableDates[0], liftedIntegers[1], SqlDatePart.Month)),
            new("DateDiff", "maa", Sql.DateDiff(SqlDatePart.Month, dates[1], dates[2])),
            new("DateDiffNullable", "mAA", Sql.DateDiffNullable(SqlDatePart.Month, nullableDates[1], nullableDates[2])),
            new("DateSub", "aim", Sql.DateSub(dates[0], integers[1], SqlDatePart.Month)),
            new("DateSubNullable", "AIm", Sql.DateSubNullable(nullableDates[0], liftedIntegers[1], SqlDatePart.Month)),
            new("Extract", "am", Sql.Extract(dates[0], SqlDatePart.Month)),
            new("Extract", "cm", Sql.Extract(timestamps[0], SqlDatePart.Month)),
            new("Extract", "th", Sql.Extract(times[0], SqlDatePart.Hour)),
            new("Extract", "zm", Sql.Extract(instants[0], SqlDatePart.Month)),
            new("ExtractLarge", "am", Sql.ExtractLarge(dates[0], SqlDatePart.Month)),
            new("ExtractLarge", "cm", Sql.ExtractLarge(timestamps[0], SqlDatePart.Month)),
            new("ExtractLarge", "th", Sql.ExtractLarge(times[0], SqlDatePart.Hour)),
            new("ExtractLarge", "zm", Sql.ExtractLarge(instants[0], SqlDatePart.Month)),
            new("ExtractLargeNullable", "Am", Sql.ExtractLargeNullable(nullableDates[0], SqlDatePart.Month)),
            new("ExtractLargeNullable", "Cm", Sql.ExtractLargeNullable(nullableTimestamps[0], SqlDatePart.Month)),
            new("ExtractLargeNullable", "Th", Sql.ExtractLargeNullable(nullableTimes[0], SqlDatePart.Hour)),
            new("ExtractLargeNullable", "Zm", Sql.ExtractLargeNullable(nullableInstants[0], SqlDatePart.Month)),
            new("ExtractNullable", "Am", Sql.ExtractNullable(nullableDates[0], SqlDatePart.Month)),
            new("ExtractNullable", "Cm", Sql.ExtractNullable(nullableTimestamps[0], SqlDatePart.Month)),
            new("ExtractNullable", "Th", Sql.ExtractNullable(nullableTimes[0], SqlDatePart.Hour)),
            new("ExtractNullable", "Zm", Sql.ExtractNullable(nullableInstants[0], SqlDatePart.Month)),
            new("LocalDateAdd", "aim", Sql.LocalDateAdd(dates[0], integers[1], SqlDatePart.Month)),
            new("LocalDateAddNullable", "AIm", Sql.LocalDateAddNullable(nullableDates[0], liftedIntegers[1], SqlDatePart.Month)),
            new("LocalDateDiff", "maa", Sql.LocalDateDiff(SqlDatePart.Month, dates[1], dates[2])),
            new("LocalDateDiffNullable", "mAA", Sql.LocalDateDiffNullable(SqlDatePart.Month, nullableDates[1], nullableDates[2])),
            new("LocalDateSub", "aim", Sql.LocalDateSub(dates[0], integers[1], SqlDatePart.Month)),
            new("LocalDateSubNullable", "AIm", Sql.LocalDateSubNullable(nullableDates[0], liftedIntegers[1], SqlDatePart.Month)),
            new("LocalDateTimeAdd", "ci", Sql.LocalDateTimeAdd(timestamps[0], integers[1])),
            new("LocalDateTimeAdd", "cim", Sql.LocalDateTimeAdd(timestamps[0], integers[1], SqlDatePart.Month)),
            new("LocalDateTimeAddNullable", "CI", Sql.LocalDateTimeAddNullable(nullableTimestamps[0], liftedIntegers[1])),
            new("LocalDateTimeAddNullable", "CIm", Sql.LocalDateTimeAddNullable(nullableTimestamps[0], liftedIntegers[1], SqlDatePart.Month)),
            new("LocalDateTimeDiff", "mcc", Sql.LocalDateTimeDiff(SqlDatePart.Month, timestamps[1], timestamps[2])),
            new("LocalDateTimeDiffNullable", "mCC", Sql.LocalDateTimeDiffNullable(SqlDatePart.Month, nullableTimestamps[1], nullableTimestamps[2])),
            new("LocalDateTimeSub", "ci", Sql.LocalDateTimeSub(timestamps[0], integers[1])),
            new("LocalDateTimeSub", "cim", Sql.LocalDateTimeSub(timestamps[0], integers[1], SqlDatePart.Month)),
            new("LocalDateTimeSubNullable", "CI", Sql.LocalDateTimeSubNullable(nullableTimestamps[0], liftedIntegers[1])),
            new("LocalDateTimeSubNullable", "CIm", Sql.LocalDateTimeSubNullable(nullableTimestamps[0], liftedIntegers[1], SqlDatePart.Month)),
            new("TimestampAdd", "ci", Sql.TimestampAdd(timestamps[0], integers[1])),
            new("TimestampAdd", "cim", Sql.TimestampAdd(timestamps[0], integers[1], SqlDatePart.Month)),
            new("TimestampAddNullable", "CI", Sql.TimestampAddNullable(nullableTimestamps[0], liftedIntegers[1])),
            new("TimestampAddNullable", "CIm", Sql.TimestampAddNullable(nullableTimestamps[0], liftedIntegers[1], SqlDatePart.Month)),
            new("TimestampDiff", "mcc", Sql.TimestampDiff(SqlDatePart.Month, timestamps[1], timestamps[2])),
            new("TimestampDiffNullable", "mCC", Sql.TimestampDiffNullable(SqlDatePart.Month, nullableTimestamps[1], nullableTimestamps[2])),
            new("TimestampSub", "ci", Sql.TimestampSub(timestamps[0], integers[1])),
            new("TimestampSub", "cim", Sql.TimestampSub(timestamps[0], integers[1], SqlDatePart.Month)),
            new("TimestampSubNullable", "CI", Sql.TimestampSubNullable(nullableTimestamps[0], liftedIntegers[1])),
            new("TimestampSubNullable", "CIm", Sql.TimestampSubNullable(nullableTimestamps[0], liftedIntegers[1], SqlDatePart.Month)),
            new("Trunc", "am", Sql.Trunc(dates[0], SqlDatePart.Month)),
            new("Trunc", "cm", Sql.Trunc(timestamps[0], SqlDatePart.Month)),
            new("TruncNullable", "Am", Sql.TruncNullable(nullableDates[0], SqlDatePart.Month)),
            new("TruncNullable", "Cm", Sql.TruncNullable(nullableTimestamps[0], SqlDatePart.Month)),
            new("BinToUuid", "b", Sql.BinToUuid(binaries[0])),
            new("BinToUuidNullable", "B", Sql.BinToUuidNullable(nullableBinaries[0])),
            new("Century", "a", Sql.Century(dates[0])),
            new("CenturyNullable", "A", Sql.CenturyNullable(nullableDates[0])),
            new("CurrentCatalog", "", Sql.CurrentCatalog()),
            new("CurrentDate", "", Sql.CurrentDate()),
            new("CurrentInstant", "", Sql.CurrentInstant()),
            new("CurrentLocalDate", "", Sql.CurrentLocalDate()),
            new("CurrentLocalDateTime", "", Sql.CurrentLocalDateTime()),
            new("CurrentLocalTime", "", Sql.CurrentLocalTime()),
            new("CurrentOffsetDateTime", "", Sql.CurrentOffsetDateTime()),
            new("CurrentSchema", "", Sql.CurrentSchema()),
            new("CurrentTime", "", Sql.CurrentTime()),
            new("CurrentTimestamp", "", Sql.CurrentTimestamp()),
            new("CurrentUser", "", Sql.CurrentUser()),
            new("Date", "a", Sql.Date(dates[0])),
            new("DateAdd", "ai", Sql.DateAdd(dates[0], integers[1])),
            new("DateAddNullable", "AI", Sql.DateAddNullable(nullableDates[0], liftedIntegers[1])),
            new("DateDiff", "aa", Sql.DateDiff(dates[0], dates[1])),
            new("DateDiffNullable", "AA", Sql.DateDiffNullable(nullableDates[0], nullableDates[1])),
            new("DateNullable", "A", Sql.DateNullable(nullableDates[0])),
            new("DateSub", "ai", Sql.DateSub(dates[0], integers[1])),
            new("DateSubNullable", "AI", Sql.DateSubNullable(nullableDates[0], liftedIntegers[1])),
            new("Day", "a", Sql.Day(dates[0])),
            new("DayNullable", "A", Sql.DayNullable(nullableDates[0])),
            new("DayOfWeek", "a", Sql.DayOfWeek(dates[0])),
            new("DayOfWeekNullable", "A", Sql.DayOfWeekNullable(nullableDates[0])),
            new("DayOfYear", "a", Sql.DayOfYear(dates[0])),
            new("DayOfYearNullable", "A", Sql.DayOfYearNullable(nullableDates[0])),
            new("Decade", "a", Sql.Decade(dates[0])),
            new("DecadeNullable", "A", Sql.DecadeNullable(nullableDates[0])),
            new("Epoch", "a", Sql.Epoch(dates[0])),
            new("EpochLarge", "a", Sql.EpochLarge(dates[0])),
            new("EpochLargeNullable", "A", Sql.EpochLargeNullable(nullableDates[0])),
            new("EpochNullable", "A", Sql.EpochNullable(nullableDates[0])),
            new("Hour", "t", Sql.Hour(times[0])),
            new("HourNullable", "T", Sql.HourNullable(nullableTimes[0])),
            new("Instant", "z", Sql.Instant(instants[0])),
            new("InstantNullable", "Z", Sql.InstantNullable(nullableInstants[0])),
            new("IsoDayOfWeek", "a", Sql.IsoDayOfWeek(dates[0])),
            new("IsoDayOfWeekNullable", "A", Sql.IsoDayOfWeekNullable(nullableDates[0])),
            new("LocalDate", "a", Sql.LocalDate(dates[0])),
            new("LocalDateAdd", "ai", Sql.LocalDateAdd(dates[0], integers[1])),
            new("LocalDateAddNullable", "AI", Sql.LocalDateAddNullable(nullableDates[0], liftedIntegers[1])),
            new("LocalDateDiff", "aa", Sql.LocalDateDiff(dates[0], dates[1])),
            new("LocalDateDiffNullable", "AA", Sql.LocalDateDiffNullable(nullableDates[0], nullableDates[1])),
            new("LocalDateNullable", "A", Sql.LocalDateNullable(nullableDates[0])),
            new("LocalDateSub", "ai", Sql.LocalDateSub(dates[0], integers[1])),
            new("LocalDateSubNullable", "AI", Sql.LocalDateSubNullable(nullableDates[0], liftedIntegers[1])),
            new("LocalDateTime", "c", Sql.LocalDateTime(timestamps[0])),
            new("LocalDateTimeNullable", "C", Sql.LocalDateTimeNullable(nullableTimestamps[0])),
            new("LocalTime", "t", Sql.LocalTime(times[0])),
            new("LocalTimeNullable", "T", Sql.LocalTimeNullable(nullableTimes[0])),
            new("Microsecond", "t", Sql.Microsecond(times[0])),
            new("MicrosecondNullable", "T", Sql.MicrosecondNullable(nullableTimes[0])),
            new("Millennium", "a", Sql.Millennium(dates[0])),
            new("MillenniumNullable", "A", Sql.MillenniumNullable(nullableDates[0])),
            new("Millisecond", "t", Sql.Millisecond(times[0])),
            new("MillisecondNullable", "T", Sql.MillisecondNullable(nullableTimes[0])),
            new("Minute", "t", Sql.Minute(times[0])),
            new("MinuteNullable", "T", Sql.MinuteNullable(nullableTimes[0])),
            new("Month", "a", Sql.Month(dates[0])),
            new("MonthNullable", "A", Sql.MonthNullable(nullableDates[0])),
            new("Now", "", Sql.Now()),
            new("OffsetDateTime", "z", Sql.OffsetDateTime(instants[0])),
            new("OffsetDateTimeNullable", "Z", Sql.OffsetDateTimeNullable(nullableInstants[0])),
            new("Quarter", "a", Sql.Quarter(dates[0])),
            new("QuarterNullable", "A", Sql.QuarterNullable(nullableDates[0])),
            new("Second", "t", Sql.Second(times[0])),
            new("SecondNullable", "T", Sql.SecondNullable(nullableTimes[0])),
            new("Time", "t", Sql.Time(times[0])),
            new("TimeNullable", "T", Sql.TimeNullable(nullableTimes[0])),
            new("Timestamp", "c", Sql.Timestamp(timestamps[0])),
            new("TimestampNullable", "C", Sql.TimestampNullable(nullableTimestamps[0])),
            new("ToChar", "a", Sql.ToChar(dates[0])),
            new("ToChar", "as", Sql.ToChar(dates[0], texts[1])),
            new("ToCharNullable", "A", Sql.ToCharNullable(nullableDates[0])),
            new("ToCharNullable", "AS", Sql.ToCharNullable(nullableDates[0], nullableTexts[1])),
            new("ToDate", "ss", Sql.ToDate(texts[0], texts[1])),
            new("ToDateNullable", "SS", Sql.ToDateNullable(nullableTexts[0], nullableTexts[1])),
            new("ToLocalDate", "ss", Sql.ToLocalDate(texts[0], texts[1])),
            new("ToLocalDateNullable", "SS", Sql.ToLocalDateNullable(nullableTexts[0], nullableTexts[1])),
            new("ToLocalDateTime", "ss", Sql.ToLocalDateTime(texts[0], texts[1])),
            new("ToLocalDateTimeNullable", "SS", Sql.ToLocalDateTimeNullable(nullableTexts[0], nullableTexts[1])),
            new("ToTimestamp", "ss", Sql.ToTimestamp(texts[0], texts[1])),
            new("ToTimestampNullable", "SS", Sql.ToTimestampNullable(nullableTexts[0], nullableTexts[1])),
            new("Uuid", "", Sql.Uuid()),
            new("UuidToBin", "g", Sql.UuidToBin(uuids[0])),
            new("UuidToBinNullable", "G", Sql.UuidToBinNullable(nullableUuids[0])),
            new("Week", "a", Sql.Week(dates[0])),
            new("WeekNullable", "A", Sql.WeekNullable(nullableDates[0])),
            new("Year", "a", Sql.Year(dates[0])),
            new("YearNullable", "A", Sql.YearNullable(nullableDates[0])),
            new("BinaryBitLength", "b", Sql.BinaryBitLength(binaries[0])),
            new("BinaryBitLengthNullable", "B", Sql.BinaryBitLengthNullable(nullableBinaries[0])),
            new("BinaryConcat", "bb", Sql.BinaryConcat(binaries[0], binaries[1])),
            new("BinaryConcatNullable", "BB", Sql.BinaryConcatNullable(nullableBinaries[0], nullableBinaries[1])),
            new("BinaryLength", "b", Sql.BinaryLength(binaries[0])),
            new("BinaryLengthNullable", "B", Sql.BinaryLengthNullable(nullableBinaries[0])),
            new("BinaryLtrim", "bb", Sql.BinaryLtrim(binaries[0], binaries[1])),
            new("BinaryLtrimNullable", "BB", Sql.BinaryLtrimNullable(nullableBinaries[0], nullableBinaries[1])),
            new("BinaryMd5", "b", Sql.BinaryMd5(binaries[0])),
            new("BinaryMd5Nullable", "B", Sql.BinaryMd5Nullable(nullableBinaries[0])),
            new("BinaryOctetLength", "b", Sql.BinaryOctetLength(binaries[0])),
            new("BinaryOctetLengthNullable", "B", Sql.BinaryOctetLengthNullable(nullableBinaries[0])),
            new("BinaryOverlay", "bbi", Sql.BinaryOverlay(binaries[0], binaries[1], integers[2])),
            new("BinaryOverlay", "bbii", Sql.BinaryOverlay(binaries[0], binaries[1], integers[2], integers[3])),
            new("BinaryOverlayNullable", "BBI", Sql.BinaryOverlayNullable(nullableBinaries[0], nullableBinaries[1], liftedIntegers[2])),
            new("BinaryOverlayNullable", "BBII", Sql.BinaryOverlayNullable(nullableBinaries[0], nullableBinaries[1], liftedIntegers[2], liftedIntegers[3])),
            new("BinaryPosition", "bb", Sql.BinaryPosition(binaries[0], binaries[1])),
            new("BinaryPosition", "bbi", Sql.BinaryPosition(binaries[0], binaries[1], integers[2])),
            new("BinaryPositionNullable", "BB", Sql.BinaryPositionNullable(nullableBinaries[0], nullableBinaries[1])),
            new("BinaryPositionNullable", "BBI", Sql.BinaryPositionNullable(nullableBinaries[0], nullableBinaries[1], liftedIntegers[2])),
            new("BinaryRtrim", "bb", Sql.BinaryRtrim(binaries[0], binaries[1])),
            new("BinaryRtrimNullable", "BB", Sql.BinaryRtrimNullable(nullableBinaries[0], nullableBinaries[1])),
            new("BinarySubstring", "bi", Sql.BinarySubstring(binaries[0], integers[1])),
            new("BinarySubstring", "bii", Sql.BinarySubstring(binaries[0], integers[1], integers[2])),
            new("BinarySubstringNullable", "BI", Sql.BinarySubstringNullable(nullableBinaries[0], liftedIntegers[1])),
            new("BinarySubstringNullable", "BII", Sql.BinarySubstringNullable(nullableBinaries[0], liftedIntegers[1], liftedIntegers[2])),
            new("BinaryTrim", "bb", Sql.BinaryTrim(binaries[0], binaries[1])),
            new("BinaryTrimNullable", "BB", Sql.BinaryTrimNullable(nullableBinaries[0], nullableBinaries[1])),
            new("VendorAesDecrypt", "bb", Sql.VendorAesDecrypt(binaries[0], binaries[1])),
            new("VendorAesDecryptNullable", "BB", Sql.VendorAesDecryptNullable(nullableBinaries[0], nullableBinaries[1])),
            new("VendorAesEncrypt", "bb", Sql.VendorAesEncrypt(binaries[0], binaries[1])),
            new("VendorAesEncryptNullable", "BB", Sql.VendorAesEncryptNullable(nullableBinaries[0], nullableBinaries[1])),
            new("VendorCompress", "b", Sql.VendorCompress(binaries[0])),
            new("VendorCompressNullable", "B", Sql.VendorCompressNullable(nullableBinaries[0])),
            new("VendorDecode", "bb", Sql.VendorDecode(binaries[0], binaries[1])),
            new("VendorDecodeNullable", "BB", Sql.VendorDecodeNullable(nullableBinaries[0], nullableBinaries[1])),
            new("VendorDesDecrypt", "b", Sql.VendorDesDecrypt(binaries[0])),
            new("VendorDesDecrypt", "bb", Sql.VendorDesDecrypt(binaries[0], binaries[1])),
            new("VendorDesDecryptNullable", "B", Sql.VendorDesDecryptNullable(nullableBinaries[0])),
            new("VendorDesDecryptNullable", "BB", Sql.VendorDesDecryptNullable(nullableBinaries[0], nullableBinaries[1])),
            new("VendorDesEncrypt", "b", Sql.VendorDesEncrypt(binaries[0])),
            new("VendorDesEncrypt", "bb", Sql.VendorDesEncrypt(binaries[0], binaries[1])),
            new("VendorDesEncryptNullable", "B", Sql.VendorDesEncryptNullable(nullableBinaries[0])),
            new("VendorDesEncryptNullable", "BB", Sql.VendorDesEncryptNullable(nullableBinaries[0], nullableBinaries[1])),
            new("VendorEncode", "bb", Sql.VendorEncode(binaries[0], binaries[1])),
            new("VendorEncodeNullable", "BB", Sql.VendorEncodeNullable(nullableBinaries[0], nullableBinaries[1])),
            new("VendorPassword", "b", Sql.VendorPassword(binaries[0])),
            new("VendorPassword", "s", Sql.VendorPassword(texts[0])),
            new("VendorPasswordNullable", "B", Sql.VendorPasswordNullable(nullableBinaries[0])),
            new("VendorPasswordNullable", "S", Sql.VendorPasswordNullable(nullableTexts[0])),
            new("VendorSha1", "b", Sql.VendorSha1(binaries[0])),
            new("VendorSha1", "s", Sql.VendorSha1(texts[0])),
            new("VendorSha1Nullable", "B", Sql.VendorSha1Nullable(nullableBinaries[0])),
            new("VendorSha1Nullable", "S", Sql.VendorSha1Nullable(nullableTexts[0])),
            new("VendorSha2", "bi", Sql.VendorSha2(binaries[0], integers[1])),
            new("VendorSha2", "si", Sql.VendorSha2(texts[0], integers[1])),
            new("VendorSha2Nullable", "BI", Sql.VendorSha2Nullable(nullableBinaries[0], liftedIntegers[1])),
            new("VendorSha2Nullable", "SI", Sql.VendorSha2Nullable(nullableTexts[0], liftedIntegers[1])),
            new("VendorUncompress", "b", Sql.VendorUncompress(binaries[0])),
            new("VendorUncompressNullable", "B", Sql.VendorUncompressNullable(nullableBinaries[0])),
            new("VendorUncompressedLength", "b", Sql.VendorUncompressedLength(binaries[0])),
            new("VendorUncompressedLengthNullable", "B", Sql.VendorUncompressedLengthNullable(nullableBinaries[0])),
            new("Abs", "d", Sql.Abs(doubles[0])),
            new("Ceil", "d", Sql.Ceil(doubles[0])),
            new("Floor", "d", Sql.Floor(doubles[0])),
            new("Minus", "d", Sql.Minus(doubles[0])),
            new("Neg", "d", Sql.Neg(doubles[0])),
            new("Round", "d", Sql.Round(doubles[0])),
            new("Round", "di", Sql.Round(doubles[0], integers[1])),
            new("Trunc", "d", Sql.Trunc(doubles[0])),
            new("Trunc", "di", Sql.Trunc(doubles[0], integers[1])),
            new("Acos", "d", Sql.Acos(doubles[0])),
            new("AcosNullable", "D", Sql.AcosNullable(liftedDoubles[0])),
            new("Asin", "d", Sql.Asin(doubles[0])),
            new("AsinNullable", "D", Sql.AsinNullable(liftedDoubles[0])),
            new("Atan", "d", Sql.Atan(doubles[0])),
            new("AtanNullable", "D", Sql.AtanNullable(liftedDoubles[0])),
            new("Acosh", "d", Sql.Acosh(doubles[0])),
            new("AcoshNullable", "D", Sql.AcoshNullable(liftedDoubles[0])),
            new("Asinh", "d", Sql.Asinh(doubles[0])),
            new("AsinhNullable", "D", Sql.AsinhNullable(liftedDoubles[0])),
            new("Atanh", "d", Sql.Atanh(doubles[0])),
            new("AtanhNullable", "D", Sql.AtanhNullable(liftedDoubles[0])),
            new("Cos", "d", Sql.Cos(doubles[0])),
            new("CosNullable", "D", Sql.CosNullable(liftedDoubles[0])),
            new("Cosh", "d", Sql.Cosh(doubles[0])),
            new("CoshNullable", "D", Sql.CoshNullable(liftedDoubles[0])),
            new("Sin", "d", Sql.Sin(doubles[0])),
            new("SinNullable", "D", Sql.SinNullable(liftedDoubles[0])),
            new("Sinh", "d", Sql.Sinh(doubles[0])),
            new("SinhNullable", "D", Sql.SinhNullable(liftedDoubles[0])),
            new("Tan", "d", Sql.Tan(doubles[0])),
            new("TanNullable", "D", Sql.TanNullable(liftedDoubles[0])),
            new("Tanh", "d", Sql.Tanh(doubles[0])),
            new("TanhNullable", "D", Sql.TanhNullable(liftedDoubles[0])),
            new("Exp", "d", Sql.Exp(doubles[0])),
            new("ExpNullable", "D", Sql.ExpNullable(liftedDoubles[0])),
            new("Ln", "d", Sql.Ln(doubles[0])),
            new("LnNullable", "D", Sql.LnNullable(liftedDoubles[0])),
            new("Log10", "d", Sql.Log10(doubles[0])),
            new("Log10Nullable", "D", Sql.Log10Nullable(liftedDoubles[0])),
            new("Sqrt", "d", Sql.Sqrt(doubles[0])),
            new("SqrtNullable", "D", Sql.SqrtNullable(liftedDoubles[0])),
            new("Power", "dd", Sql.Power(doubles[0], doubles[1])),
            new("PowerNullable", "DD", Sql.PowerNullable(liftedDoubles[0], liftedDoubles[1])),
            new("Atan2", "dd", Sql.Atan2(doubles[0], doubles[1])),
            new("Atan2Nullable", "DD", Sql.Atan2Nullable(liftedDoubles[0], liftedDoubles[1])),
            new("CeilNullable", "D", Sql.CeilNullable(liftedDoubles[0])),
            new("FloorNullable", "D", Sql.FloorNullable(liftedDoubles[0])),
            new("Cbrt", "d", Sql.Cbrt(doubles[0])),
            new("CbrtNullable", "D", Sql.CbrtNullable(liftedDoubles[0])),
            new("Cot", "d", Sql.Cot(doubles[0])),
            new("CotNullable", "D", Sql.CotNullable(liftedDoubles[0])),
            new("Deg", "d", Sql.Deg(doubles[0])),
            new("DegNullable", "D", Sql.DegNullable(liftedDoubles[0])),
            new("Rad", "d", Sql.Rad(doubles[0])),
            new("RadNullable", "D", Sql.RadNullable(liftedDoubles[0])),
            new("Square", "d", Sql.Square(doubles[0])),
            new("SquareNullable", "D", Sql.SquareNullable(liftedDoubles[0])),
            new("Acot", "d", Sql.Acot(doubles[0])),
            new("AcotNullable", "D", Sql.AcotNullable(liftedDoubles[0])),
            new("Acoth", "d", Sql.Acoth(doubles[0])),
            new("AcothNullable", "D", Sql.AcothNullable(liftedDoubles[0])),
            new("Coth", "d", Sql.Coth(doubles[0])),
            new("CothNullable", "D", Sql.CothNullable(liftedDoubles[0])),
            new("Root", "dd", Sql.Root(doubles[0], doubles[1])),
            new("RootNullable", "DD", Sql.RootNullable(liftedDoubles[0], liftedDoubles[1])),
            new("Log", "di", Sql.Log(doubles[0], integers[1])),
            new("LogNullable", "DI", Sql.LogNullable(liftedDoubles[0], liftedIntegers[1])),
            new("Sign", "d", Sql.Sign(doubles[0])),
            new("SignNullable", "D", Sql.SignNullable(liftedDoubles[0])),
            new("MinusNullable", "D", Sql.MinusNullable(liftedDoubles[0])),
            new("NegNullable", "D", Sql.NegNullable(liftedDoubles[0])),
            new("AbsNullable", "D", Sql.AbsNullable(liftedDoubles[0])),
            new("RoundNullable", "D", Sql.RoundNullable(liftedDoubles[0])),
            new("RoundNullable", "DI", Sql.RoundNullable(liftedDoubles[0], liftedIntegers[1])),
            new("TruncNullable", "D", Sql.TruncNullable(liftedDoubles[0])),
            new("TruncNullable", "DI", Sql.TruncNullable(liftedDoubles[0], liftedIntegers[1])),
            new("WidthBucket", "dddi", Sql.WidthBucket(doubles[0], doubles[1], doubles[2], integers[3])),
            new("WidthBucketNullable", "DDDI", Sql.WidthBucketNullable(liftedDoubles[0], liftedDoubles[1], liftedDoubles[2], liftedIntegers[3])),
            new("BitAnd", "ii", Sql.BitAnd(integers[0], integers[1])),
            new("BitGet", "ii", Sql.BitGet(integers[0], integers[1])),
            new("BitGetNullable", "II", Sql.BitGetNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitSet", "ii", Sql.BitSet(integers[0], integers[1])),
            new("BitSetNullable", "II", Sql.BitSetNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitSet", "iii", Sql.BitSet(integers[0], integers[1], integers[2])),
            new("BitSetNullable", "III", Sql.BitSetNullable(liftedIntegers[0], liftedIntegers[1], liftedIntegers[2])),
            new("Shl", "ii", Sql.Shl(integers[0], integers[1])),
            new("ShlNullable", "II", Sql.ShlNullable(liftedIntegers[0], liftedIntegers[1])),
            new("Shr", "ii", Sql.Shr(integers[0], integers[1])),
            new("ShrNullable", "II", Sql.ShrNullable(liftedIntegers[0], liftedIntegers[1])),
            new("WithBitGetBit", "iii", Sql.BitGet(integers[0], integers[1]).WithBitGetBit(integers[2]), FieldOnlyOperands: 7, ModelFactory: "BitGet", ModelOperand: Sql.BitGet(integers[0], integers[1]).GetBitGetBit()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBitGetValue", "iii", Sql.BitGet(integers[0], integers[1]).WithBitGetValue(integers[2]), FieldOnlyOperands: 7, ModelFactory: "BitGet", ModelOperand: Sql.BitGet(integers[0], integers[1]).GetBitGetValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBitSetBit", "iiii", Sql.BitSet(integers[0], integers[1], integers[2]).WithBitSetBit(integers[3]), FieldOnlyOperands: 15, ModelFactory: "BitSet", ModelOperand: Sql.BitSet(integers[0], integers[1], integers[2]).GetBitSetBit()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBitSetNewValue", "iiii", Sql.BitSet(integers[0], integers[1], integers[2]).WithBitSetNewValue(integers[3]), FieldOnlyOperands: 15, ModelFactory: "BitSet", ModelOperand: Sql.BitSet(integers[0], integers[1], integers[2]).GetBitSetNewValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithBitSetValue", "iiii", Sql.BitSet(integers[0], integers[1], integers[2]).WithBitSetValue(integers[3]), FieldOnlyOperands: 15, ModelFactory: "BitSet", ModelOperand: Sql.BitSet(integers[0], integers[1], integers[2]).GetBitSetValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithShlCount", "iii", Sql.Shl(integers[0], integers[1]).WithShlCount(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Shl", ModelOperand: Sql.Shl(integers[0], integers[1]).GetShlCount()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithShlValue", "iii", Sql.Shl(integers[0], integers[1]).WithShlValue(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Shl", ModelOperand: Sql.Shl(integers[0], integers[1]).GetShlValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithShrCount", "iii", Sql.Shr(integers[0], integers[1]).WithShrCount(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Shr", ModelOperand: Sql.Shr(integers[0], integers[1]).GetShrCount()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("WithShrValue", "iii", Sql.Shr(integers[0], integers[1]).WithShrValue(integers[2]), FieldOnlyOperands: 7, ModelFactory: "Shr", ModelOperand: Sql.Shr(integers[0], integers[1]).GetShrValue()!.AsField(SqlTypes.Int32), OperandType: nameof(SqlTypes.Int32)),
            new("BitAndNullable", "II", Sql.BitAndNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitOr", "ii", Sql.BitOr(integers[0], integers[1])),
            new("BitOrNullable", "II", Sql.BitOrNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitXor", "ii", Sql.BitXor(integers[0], integers[1])),
            new("BitXorNullable", "II", Sql.BitXorNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitNot", "i", Sql.BitNot(integers[0])),
            new("BitNotNullable", "I", Sql.BitNotNullable(liftedIntegers[0])),
            new("BitNand", "ii", Sql.BitNand(integers[0], integers[1])),
            new("BitNandNullable", "II", Sql.BitNandNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitNor", "ii", Sql.BitNor(integers[0], integers[1])),
            new("BitNorNullable", "II", Sql.BitNorNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitXNor", "ii", Sql.BitXNor(integers[0], integers[1])),
            new("BitXNorNullable", "II", Sql.BitXNorNullable(liftedIntegers[0], liftedIntegers[1])),
            new("BitCount", "i", Sql.BitCount(integers[0])),
            new("BitCountNullable", "I", Sql.BitCountNullable(liftedIntegers[0])),
            new("Ascii", "s", Sql.Ascii(texts[0])),
            new("AsciiNullable", "S", Sql.AsciiNullable(nullableTexts[0])),
            new("BitLength", "s", Sql.BitLength(texts[0])),
            new("BitLengthNullable", "S", Sql.BitLengthNullable(nullableTexts[0])),
            new("CharLength", "s", Sql.CharLength(texts[0])),
            new("CharLengthNullable", "S", Sql.CharLengthNullable(nullableTexts[0])),
            new("Chr", "i", Sql.Chr(integers[0])),
            new("ChrNullable", "I", Sql.ChrNullable(liftedIntegers[0])),
            new("Concat", "ss", Sql.Concat(texts[0], texts[1])),
            new("ConcatNullable", "SS", Sql.ConcatNullable(nullableTexts[0], nullableTexts[1])),
            new("DigitsNullable", "I", Sql.DigitsNullable(liftedIntegers[0])),
            new("LeftNullable", "SI", Sql.LeftNullable(nullableTexts[0], liftedIntegers[1])),
            new("Length", "s", Sql.Length(texts[0])),
            new("LengthNullable", "S", Sql.LengthNullable(nullableTexts[0])),
            new("Lower", "s", Sql.Lower(texts[0])),
            new("LowerNullable", "S", Sql.LowerNullable(nullableTexts[0])),
            new("LpadNullable", "SI", Sql.LpadNullable(nullableTexts[0], liftedIntegers[1])),
            new("LpadNullable", "SIS", Sql.LpadNullable(nullableTexts[0], liftedIntegers[1], nullableTexts[2])),
            new("Ltrim", "s", Sql.Ltrim(texts[0])),
            new("Ltrim", "ss", Sql.Ltrim(texts[0], texts[1])),
            new("LtrimNullable", "S", Sql.LtrimNullable(nullableTexts[0])),
            new("LtrimNullable", "SS", Sql.LtrimNullable(nullableTexts[0], nullableTexts[1])),
            new("Md5Nullable", "S", Sql.Md5Nullable(nullableTexts[0])),
            new("MidNullable", "SI", Sql.MidNullable(nullableTexts[0], liftedIntegers[1])),
            new("MidNullable", "SII", Sql.MidNullable(nullableTexts[0], liftedIntegers[1], liftedIntegers[2])),
            new("OctetLength", "s", Sql.OctetLength(texts[0])),
            new("OctetLengthNullable", "S", Sql.OctetLengthNullable(nullableTexts[0])),
            new("OverlayNullable", "SSI", Sql.OverlayNullable(nullableTexts[0], nullableTexts[1], liftedIntegers[2])),
            new("OverlayNullable", "SSII", Sql.OverlayNullable(nullableTexts[0], nullableTexts[1], liftedIntegers[2], liftedIntegers[3])),
            new("Position", "ss", Sql.Position(texts[0], texts[1])),
            new("Position", "ssi", Sql.Position(texts[0], texts[1], integers[2])),
            new("PositionNullable", "SS", Sql.PositionNullable(nullableTexts[0], nullableTexts[1])),
            new("PositionNullable", "SSI", Sql.PositionNullable(nullableTexts[0], nullableTexts[1], liftedIntegers[2])),
            new("RegexpReplaceAllNullable", "SSS", Sql.RegexpReplaceAllNullable(nullableTexts[0], nullableTexts[1], nullableTexts[2])),
            new("RegexpReplaceFirstNullable", "SSS", Sql.RegexpReplaceFirstNullable(nullableTexts[0], nullableTexts[1], nullableTexts[2])),
            new("RepeatNullable", "SI", Sql.RepeatNullable(nullableTexts[0], liftedIntegers[1])),
            new("Replace", "ss", Sql.Replace(texts[0], texts[1])),
            new("Replace", "sss", Sql.Replace(texts[0], texts[1], texts[2])),
            new("ReplaceNullable", "SS", Sql.ReplaceNullable(nullableTexts[0], nullableTexts[1])),
            new("ReplaceNullable", "SSS", Sql.ReplaceNullable(nullableTexts[0], nullableTexts[1], nullableTexts[2])),
            new("Reverse", "s", Sql.Reverse(texts[0])),
            new("ReverseNullable", "S", Sql.ReverseNullable(nullableTexts[0])),
            new("RightNullable", "SI", Sql.RightNullable(nullableTexts[0], liftedIntegers[1])),
            new("RpadNullable", "SI", Sql.RpadNullable(nullableTexts[0], liftedIntegers[1])),
            new("RpadNullable", "SIS", Sql.RpadNullable(nullableTexts[0], liftedIntegers[1], nullableTexts[2])),
            new("Rtrim", "s", Sql.Rtrim(texts[0])),
            new("Rtrim", "ss", Sql.Rtrim(texts[0], texts[1])),
            new("RtrimNullable", "S", Sql.RtrimNullable(nullableTexts[0])),
            new("RtrimNullable", "SS", Sql.RtrimNullable(nullableTexts[0], nullableTexts[1])),
            new("Space", "i", Sql.Space(integers[0])),
            new("SpaceNullable", "I", Sql.SpaceNullable(liftedIntegers[0])),
            new("SplitPartNullable", "SSI", Sql.SplitPartNullable(nullableTexts[0], nullableTexts[1], liftedIntegers[2])),
            new("SubstringIndexNullable", "SSI", Sql.SubstringIndexNullable(nullableTexts[0], nullableTexts[1], liftedIntegers[2])),
            new("SubstringNullable", "SI", Sql.SubstringNullable(nullableTexts[0], liftedIntegers[1])),
            new("SubstringNullable", "SII", Sql.SubstringNullable(nullableTexts[0], liftedIntegers[1], liftedIntegers[2])),
            new("ToHexNullable", "I", Sql.ToHexNullable(liftedIntegers[0])),
            new("TranslateNullable", "SSS", Sql.TranslateNullable(nullableTexts[0], nullableTexts[1], nullableTexts[2])),
            new("Trim", "s", Sql.Trim(texts[0])),
            new("Trim", "ss", Sql.Trim(texts[0], texts[1])),
            new("TrimNullable", "S", Sql.TrimNullable(nullableTexts[0])),
            new("TrimNullable", "SS", Sql.TrimNullable(nullableTexts[0], nullableTexts[1])),
            new("Upper", "s", Sql.Upper(texts[0])),
            new("UpperNullable", "S", Sql.UpperNullable(nullableTexts[0])),
            new("Digits", "i", Sql.Digits(integers[0])),
            new("Left", "si", Sql.Left(texts[0], integers[1])),
            new("Lpad", "si", Sql.Lpad(texts[0], integers[1])),
            new("Lpad", "sis", Sql.Lpad(texts[0], integers[1], texts[2])),
            new("Md5", "s", Sql.Md5(texts[0])),
            new("Mid", "si", Sql.Mid(texts[0], integers[1])),
            new("Mid", "sii", Sql.Mid(texts[0], integers[1], integers[2])),
            new("Overlay", "ssi", Sql.Overlay(texts[0], texts[1], integers[2])),
            new("Overlay", "ssii", Sql.Overlay(texts[0], texts[1], integers[2], integers[3])),
            new("RegexpReplaceAll", "sss", Sql.RegexpReplaceAll(texts[0], texts[1], texts[2])),
            new("RegexpReplaceFirst", "sss", Sql.RegexpReplaceFirst(texts[0], texts[1], texts[2])),
            new("Repeat", "si", Sql.Repeat(texts[0], integers[1])),
            new("Right", "si", Sql.Right(texts[0], integers[1])),
            new("Rpad", "si", Sql.Rpad(texts[0], integers[1])),
            new("Rpad", "sis", Sql.Rpad(texts[0], integers[1], texts[2])),
            new("SplitPart", "ssi", Sql.SplitPart(texts[0], texts[1], integers[2])),
            new("Substring", "si", Sql.Substring(texts[0], integers[1])),
            new("Substring", "sii", Sql.Substring(texts[0], integers[1], integers[2])),
            new("SubstringIndex", "ssi", Sql.SubstringIndex(texts[0], texts[1], integers[2])),
            new("ToHex", "i", Sql.ToHex(integers[0])),
            new("Translate", "sss", Sql.Translate(texts[0], texts[1], texts[2])),
        ];
        var getters = shapes.Where(shape => shape.ModelOperand is not null).Select(shape => shape with
        {
            Name = "Get" + shape.Name[4..],
            Arguments = shape.Arguments[..^1],
            Field = shape.ModelOperand!,
        });
        var selected = shapes.Concat(getters);
        if (bitPositionsOnly) selected = selected.Where(s => (s.ModelFactory ?? s.Name) is "BitGet" or "BitSet" or "Shl" or "Shr" or "BitGetNullable" or "BitSetNullable" or "ShlNullable" or "ShrNullable");
        var calls = selected.SelectMany(shape => Enumerable.Range(0, 1 << shape.Arguments.Length)
            .Where(mask => (mask & shape.FieldOnlyOperands) == 0 && !shape.Arguments.Where((kind, index) => (kind is 'h' or 'm') && (mask & (1 << index)) != 0).Any())
            .Select(mask => (Shape: shape, Mask: mask)));
        foreach (var batch in calls.Chunk(80))
            CheckOverloads(basis, profiles, batch, indices);
        if (bitPositionsOnly) return;
        VerifyModelReplacement(basis, profiles);
        VerifyTemporalUnits(basis, profiles);
        VerifyTextDescriptorMismatch(basis, profiles);
    }


    internal static void VerifyInsertText(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var indices = new Dictionary<SlotId, int>();
        Field<T> Operand<T>(int index, SqlType<T> type)
        {
            var parameter = Sql.Param("p" + index, type);
            indices.Add(parameter.Id, index);
            return Sql.Value(parameter);
        }
        var text = new Shape("InsertText", "siis", Sql.InsertText(Operand(0, SqlTypes.Text),
            Operand(1, SqlTypes.Int32), Operand(2, SqlTypes.Int32), Operand(3, SqlTypes.Text)));
        var nullable = new Shape("InsertTextNullable", "SIIS", Sql.InsertTextNullable(Operand(0, SqlTypes.NullableText),
            Operand(1, SqlTypes.NullableInt32), Operand(2, SqlTypes.NullableInt32), Operand(3, SqlTypes.NullableText)));
        // The first operand is always a field. The remaining three are either all fields or all values.
        CheckOverloads(basis, profiles, [(text, 0), (text, 14), (nullable, 0), (nullable, 14)], indices);
    }

    private static void CheckOverloads(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles,
        (Shape Shape, int Mask)[] calls, Dictionary<SlotId, int> indices)
    {
        static string Keyword(char kind)
        {
            string carrier = char.ToLowerInvariant(kind) switch
            {
                'k' => "short", 'f' => "float", 'e' => "decimal", 'o' => "SqlOffsetTime", 'a' => "DateOnly", 't' => "TimeOnly", 'c' => "DateTime", 'z' => "DateTimeOffset", 'g' => "Guid",
                'b' => "byte[]", 's' => "string", 'i' => "int", 'd' => "double", 'l' => "long",
                _ => throw new InvalidOperationException("Unexpected scalar fixture type.")
            };
            return char.IsUpper(kind) ? carrier + "?" : carrier;
        }
        var methods = calls.Select((call, index) =>
        {
            var parameters = call.Shape.Arguments.Select((kind, i) => kind is 'h' or 'm' ? null : Keyword(kind) + " p" + i).OfType<string>()
                .Concat(["System.Data.Common.DbConnection db", "ProviderServices services", "int limit"]);
            var arguments = call.Shape.Arguments.Select((kind, i) => kind == 'h' ? "SqlDatePart.Hour" : kind == 'm' ? "SqlDatePart.Month" : (call.Mask & (1 << i)) != 0 ? $"p{i}" :
                call.Shape.Arguments[i] == 'B' ? $"Sql.Value<byte[]?>(p{i})" : call.Shape.Arguments[i] == 'S' ? $"Sql.Value<string?>(p{i})" : $"Sql.Value(p{i})");
            string result = call.Shape.Field switch
            {
                Field<decimal?> => "decimal?",
                Field<TimeSpan> => "TimeSpan", Field<TimeSpan?> => "TimeSpan?",
                Field<SqlOffsetTime> => "SqlOffsetTime", Field<SqlOffsetTime?> => "SqlOffsetTime?",
                Field<DateOnly> => "DateOnly", Field<DateOnly?> => "DateOnly?",
                Field<TimeOnly> => "TimeOnly", Field<TimeOnly?> => "TimeOnly?",
                Field<DateTime> => "DateTime", Field<DateTime?> => "DateTime?",
                Field<DateTimeOffset> => "DateTimeOffset", Field<DateTimeOffset?> => "DateTimeOffset?",
                Field<Guid> => "Guid", Field<Guid?> => "Guid?",
                Field<long> => "long", Field<long?> => "long?",
                Field<byte[]> => call.Shape.Field.TypeDescriptor.Nullability == SqlNullability.Nullable ? "byte[]?" : "byte[]",
                Field<int> => "int", Field<int?> => "int?", Field<double> => "double",
                Field<double?> => "double?", Field<string> => call.Shape.Field.TypeDescriptor.Nullability == SqlNullability.Nullable ? "string?" : "string", _ => throw new InvalidOperationException()
            };
            string expression = call.Shape.ModelFactory switch
            {
                null => $"Sql.{call.Shape.Name}({string.Join(", ", arguments)})",
                { } factory when call.Shape.Name.StartsWith("Get", StringComparison.Ordinal) =>
                    $"Sql.{factory}({string.Join(", ", arguments)}).{call.Shape.Name}()!.AsField(SqlTypes.{call.Shape.OperandType})",
                { } factory => $"Sql.{factory}({string.Join(", ", arguments.SkipLast(1))}).{call.Shape.Name}({arguments.Last()})"
            };
            return $"{result} Q{index}({string.Join(", ", parameters)}) => Sql.Select({expression}).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));";
        });
        var text = SourceText.From("#nullable enable\nusing System; using Korda.Orm; using Korda.Orm.Execution; class Cases {" + string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ScalarFunctions.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != calls.Length) throw new Exception("A scalar overload was not analyzed.");
        var replacements = new List<SiteReplacement>();
        foreach (var (site, call) in sites.Zip(calls))
        {
            foreach (var profile in profiles)
            {
                try
                {
                    switch (call.Shape.Field)
                    {
                        case Field<int> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<int?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<double> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<double?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<SqlOffsetTime> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<SqlOffsetTime?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<decimal?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<TimeSpan> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<TimeSpan?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<DateOnly> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<DateOnly?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<TimeOnly> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<TimeOnly?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<DateTime> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<DateTime?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<DateTimeOffset> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<DateTimeOffset?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<Guid> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<Guid?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<long> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<long?> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<byte[]> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        case Field<string> f: Compare(SqlRenderer.Render(Sql.Select(f), profile.Profile)); break;
                        default: throw new InvalidOperationException();
                    }
                }
                catch (KordaOrmException error) when (error.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal) ||
                    error is { Code: "KORM-TYPE-004", Operation: "Sqlite.Decimal" })
                {
                    if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == error.Operation))
                        throw new Exception($"Missing profile rejection for {call.Shape.Name}/{call.Mask}: {profile.Name}.", error);
                }

                void Compare<T>(RenderedTemplate<T> expected)
                {
                    var plan = site.Plan ?? throw new Exception($"{call.Shape.Name}/{call.Mask}: {site.Diagnostic?.Message}");
                    var actual = plan.Variants.Single().Templates[profile.Name];
                    var layout = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)];
                    var expectedSources = expected.Parameters.Select(p => "p" + indices[p.Slot]);
                    var actualSources = layout.OccurrenceTokenMap.Select(m => plan.Captures[m.SourceId].Expression.Syntax.ToString());
                    if (actual.Sql != expected.Sql || actual.TemplateId != expected.Id || !actual.Result!.Columns.SequenceEqual(expected.Result.Columns) ||
                        !actual.AppliedRuleIds.SequenceEqual(expected.AppliedRuleIds) || !actualSources.SequenceEqual(expectedSources))
                        throw new Exception($"Scalar SQL, output type or parameter source changed for {call.Shape.Name}/{call.Mask} on {profile.Name}.");
                    FamilyRenderParity.Check(plan, actual, expected.Id, expected.Sql, expected.Result, expected.Parameters, expected.ListParameters);
                }
            }
            if (site.Plan is { } accepted)
            {
                if (!CompiledSiteEmitter.TryEmit(compilation, accepted, out var replacement, out var reason))
                    throw new Exception($"Cannot emit {call.Shape.Name}/{call.Mask}: {reason}");
                replacements.Add(replacement);
            }
            else if (site.Diagnostic?.Code != "ORMPC009" &&
                !(site.Diagnostic?.Code == "ORMPC027" && site.RejectedProfiles.Length == profiles.Length))
                throw new Exception($"Unexpected scalar miss for {call.Shape.Name}: {site.Diagnostic?.Message}");
        }
        RewriteVerifier.Apply(compilation, replacements);
    }

    private static void VerifyModelReplacement(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = SourceText.From("""
            #nullable enable
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Cases {
                string Remove(OrmSession s) => Sql.Select(Sql.Substring(Sql.Value("abcd"), Sql.Value(2), Sql.Value(1))
                    .WithSubstringLength((Field<int>?)null)).Single(s);
                string WrongModel(OrmSession s) => Sql.Select(Sql.Upper(Sql.Value("abcd"))
                    .WithSubstringLength(Sql.Value(2))).Single(s);
                int Absent(OrmSession s) => Sql.Select(Sql.Substring(Sql.Value("abcd"), Sql.Value(2))
                    .GetSubstringLength()!.AsField(SqlTypes.Int32)).Single(s);
                int WrongDescriptor(OrmSession s) => Sql.Select(Sql.Upper(Sql.Value("abc"))
                    .GetUpperString().AsField(SqlTypes.Int32)).Single(s);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("ScalarModelReplacements.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath,
            Convert.ToHexStringLower(source.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 4 || sites[0].Plan is not { } removal ||
            sites.Skip(1).Any(site => site.Diagnostic?.Code != "ORMPC008" || site.Plan is not null))
            throw new Exception($"Optional operand removal or mismatched source model: {string.Join(", ", sites.Select(s => s.Diagnostic?.Message))}");
        if (!CompiledSiteEmitter.TryEmit(compilation, removal, out var replacement, out var reason))
            throw new Exception($"Cannot emit optional operand removal: {reason}");
        RewriteVerifier.Apply(compilation, [replacement]);
    }

    private static void VerifyTemporalUnits(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = SourceText.From("""
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Cases {
                DateOnly? Dynamic(OrmSession s, DateOnly d, SqlDatePart u) =>
                    Sql.Select(Sql.DateAdd(d, 1, u)).Single(s);
                int Impossible(OrmSession s, DateOnly d) =>
                    Sql.Select(Sql.Extract(d, SqlDatePart.Hour)).Single(s);
                int Unknown(OrmSession s, DateOnly d) =>
                    Sql.Select(Sql.Extract(d, (SqlDatePart)500)).Single(s);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "StructuralDatePart.cs");
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
            Convert.ToHexStringLower(source.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default);
        if (sites.Any(s => s.Plan is not null) ||
            !sites.Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC008"]))
            throw new Exception("A dynamic date part or invalid constant unit lost its diagnostic.");
    }

    private static void VerifyTextDescriptorMismatch(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        // A C# reference annotation permits passing a required text field to this overload.
        // The shared SQL type rule rejects its declared nullable result for that actual input.
        try
        {
            Sql.LowerNullable(Sql.Value<string?>("required", SqlTypes.Text!));
            throw new Exception("Ordinary SQL accepted the mismatched nullable text result.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-QUERY-002") { }

        var source = SourceText.From("""
            #nullable enable
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Cases {
                string? Query(OrmSession s) => Sql.Select(Sql.LowerNullable(Sql.Value("required"))).Single(s);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "NullableTextMismatch.cs");
        var catalog = MethodBindingCatalog.Core;
        var site = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
            Convert.ToHexStringLower(source.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default).Single();
        if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC008")
            throw new Exception("The invalid SQL text descriptor lost its semantic diagnostic.");
    }
}
