using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class ScalarFunctionRecipes
{
    private static readonly Dictionary<string, FunctionId> Functions = new(StringComparer.Ordinal)
    {
        ["insert.text-overlay"] = FunctionId.Overlay,
        ["scalar.abs"] = FunctionId.Abs,
        ["scalar.acos"] = FunctionId.Acos,
        ["scalar.acosh"] = FunctionId.Acosh,
        ["scalar.acot"] = FunctionId.Acot,
        ["scalar.acoth"] = FunctionId.Acoth,
        ["scalar.ascii"] = FunctionId.Ascii,
        ["scalar.asin"] = FunctionId.Asin,
        ["scalar.asinh"] = FunctionId.Asinh,
        ["scalar.atan"] = FunctionId.Atan,
        ["scalar.atan2"] = FunctionId.Atan2,
        ["scalar.atanh"] = FunctionId.Atanh,
        ["scalar.binToUuid"] = FunctionId.BinToUuid,
        ["scalar.binaryBitLength"] = FunctionId.BinaryBitLength,
        ["scalar.binaryConcat"] = FunctionId.BinaryConcat,
        ["scalar.binaryLength"] = FunctionId.BinaryLength,
        ["scalar.binaryLtrim"] = FunctionId.BinaryLtrim,
        ["scalar.binaryMd5"] = FunctionId.BinaryMd5,
        ["scalar.binaryOctetLength"] = FunctionId.BinaryOctetLength,
        ["scalar.binaryOverlay"] = FunctionId.BinaryOverlay,
        ["scalar.binaryPosition"] = FunctionId.BinaryPosition,
        ["scalar.binaryRtrim"] = FunctionId.BinaryRtrim,
        ["scalar.binarySubstring"] = FunctionId.BinarySubstring,
        ["scalar.binaryTrim"] = FunctionId.BinaryTrim,
        ["scalar.bitAnd"] = FunctionId.BitAnd,
        ["scalar.bitCount"] = FunctionId.BitCount,
        ["scalar.bitGet"] = FunctionId.BitGet,
        ["scalar.bitSet"] = FunctionId.BitSet,
        ["scalar.bitLength"] = FunctionId.BitLength,
        ["scalar.bitNand"] = FunctionId.BitNand,
        ["scalar.bitNor"] = FunctionId.BitNor,
        ["scalar.bitNot"] = FunctionId.BitNot,
        ["scalar.bitOr"] = FunctionId.BitOr,
        ["scalar.bitXNor"] = FunctionId.BitXNor,
        ["scalar.bitXor"] = FunctionId.BitXor,
        ["scalar.cbrt"] = FunctionId.Cbrt,
        ["scalar.ceil"] = FunctionId.Ceil,
        ["scalar.century"] = FunctionId.Century,
        ["scalar.charLength"] = FunctionId.CharLength,
        ["scalar.chr"] = FunctionId.Chr,
        ["scalar.concat"] = FunctionId.Concat,
        ["scalar.cos"] = FunctionId.Cos,
        ["scalar.cosh"] = FunctionId.Cosh,
        ["scalar.cot"] = FunctionId.Cot,
        ["scalar.coth"] = FunctionId.Coth,
        ["scalar.currentCatalog"] = FunctionId.CurrentCatalog,
        ["scalar.currentDate"] = FunctionId.CurrentDate,
        ["scalar.currentInstant"] = FunctionId.CurrentInstant,
        ["scalar.currentLocalDate"] = FunctionId.CurrentLocalDate,
        ["scalar.currentLocalDateTime"] = FunctionId.CurrentLocalDateTime,
        ["scalar.currentLocalTime"] = FunctionId.CurrentLocalTime,
        ["scalar.currentOffsetDateTime"] = FunctionId.CurrentOffsetDateTime,
        ["scalar.currentOffsetTime"] = FunctionId.CurrentOffsetTime,
        ["scalar.offsetTime"] = FunctionId.OffsetTime,
        ["scalar.timezone"] = FunctionId.Timezone,
        ["scalar.timezoneHour"] = FunctionId.TimezoneHour,
        ["scalar.timezoneMinute"] = FunctionId.TimezoneMinute,
        ["scalar.currentSchema"] = FunctionId.CurrentSchema,
        ["scalar.currentTime"] = FunctionId.CurrentTime,
        ["scalar.currentTimestamp"] = FunctionId.CurrentTimestamp,
        ["scalar.currentUser"] = FunctionId.CurrentUser,
        ["scalar.date"] = FunctionId.Date,
        ["scalar.dateAdd"] = FunctionId.DateAdd,
        ["scalar.dateDiff"] = FunctionId.DateDiff,
        ["scalar.dateSub"] = FunctionId.DateSub,
        ["scalar.day"] = FunctionId.Day,
        ["scalar.dayOfWeek"] = FunctionId.DayOfWeek,
        ["scalar.dayOfYear"] = FunctionId.DayOfYear,
        ["scalar.decade"] = FunctionId.Decade,
        ["scalar.deg"] = FunctionId.Deg,
        ["scalar.digits"] = FunctionId.Digits,
        ["scalar.epoch"] = FunctionId.Epoch,
        ["scalar.epochLarge"] = FunctionId.EpochLarge,
        ["scalar.exp"] = FunctionId.Exp,
        ["scalar.floor"] = FunctionId.Floor,
        ["scalar.hour"] = FunctionId.Hour,
        ["scalar.instant"] = FunctionId.Instant,
        ["scalar.isoDayOfWeek"] = FunctionId.IsoDayOfWeek,
        ["scalar.left"] = FunctionId.Left,
        ["scalar.ln"] = FunctionId.Ln,
        ["scalar.localDate"] = FunctionId.LocalDate,
        ["scalar.localDateAdd"] = FunctionId.LocalDateAdd,
        ["scalar.localDateDiff"] = FunctionId.LocalDateDiff,
        ["scalar.localDateSub"] = FunctionId.LocalDateSub,
        ["scalar.localDateTime"] = FunctionId.LocalDateTime,
        ["scalar.localTime"] = FunctionId.LocalTime,
        ["scalar.log"] = FunctionId.Log,
        ["scalar.log10"] = FunctionId.Log10,
        ["scalar.lower"] = FunctionId.Lower,
        ["scalar.lpad"] = FunctionId.Lpad,
        ["scalar.ltrim"] = FunctionId.Ltrim,
        ["scalar.md5"] = FunctionId.Md5,
        ["scalar.microsecond"] = FunctionId.Microsecond,
        ["scalar.mid"] = FunctionId.Mid,
        ["scalar.millennium"] = FunctionId.Millennium,
        ["scalar.millisecond"] = FunctionId.Millisecond,
        ["scalar.minus"] = FunctionId.Minus,
        ["scalar.minute"] = FunctionId.Minute,
        ["scalar.month"] = FunctionId.Month,
        ["scalar.neg"] = FunctionId.Neg,
        ["scalar.now"] = FunctionId.Now,
        ["scalar.octetLength"] = FunctionId.OctetLength,
        ["scalar.offsetDateTime"] = FunctionId.OffsetDateTime,
        ["scalar.overlay"] = FunctionId.Overlay,
        ["scalar.position"] = FunctionId.Position,
        ["scalar.e"] = FunctionId.E,
        ["scalar.pi"] = FunctionId.Pi,
        ["scalar.rand"] = FunctionId.Rand,
        ["scalar.tau"] = FunctionId.Tau,
        ["scalar.power"] = FunctionId.Power,
        ["scalar.quarter"] = FunctionId.Quarter,
        ["scalar.rad"] = FunctionId.Rad,
        ["scalar.regexpReplaceAll"] = FunctionId.RegexpReplaceAll,
        ["scalar.regexpReplaceFirst"] = FunctionId.RegexpReplaceFirst,
        ["scalar.repeat"] = FunctionId.Repeat,
        ["scalar.replace"] = FunctionId.Replace,
        ["scalar.reverse"] = FunctionId.Reverse,
        ["scalar.right"] = FunctionId.Right,
        ["scalar.root"] = FunctionId.Root,
        ["scalar.round"] = FunctionId.Round,
        ["scalar.rpad"] = FunctionId.Rpad,
        ["scalar.rtrim"] = FunctionId.Rtrim,
        ["scalar.second"] = FunctionId.Second,
        ["scalar.shl"] = FunctionId.Shl,
        ["scalar.shr"] = FunctionId.Shr,
        ["scalar.sign"] = FunctionId.Sign,
        ["scalar.sin"] = FunctionId.Sin,
        ["scalar.sinh"] = FunctionId.Sinh,
        ["scalar.space"] = FunctionId.Space,
        ["scalar.splitPart"] = FunctionId.SplitPart,
        ["scalar.sqrt"] = FunctionId.Sqrt,
        ["scalar.square"] = FunctionId.Square,
        ["scalar.substring"] = FunctionId.Substring,
        ["scalar.substringIndex"] = FunctionId.SubstringIndex,
        ["scalar.tan"] = FunctionId.Tan,
        ["scalar.tanh"] = FunctionId.Tanh,
        ["scalar.time"] = FunctionId.Time,
        ["scalar.timestamp"] = FunctionId.Timestamp,
        ["scalar.toChar"] = FunctionId.ToChar,
        ["scalar.toDate"] = FunctionId.ToDate,
        ["scalar.toHex"] = FunctionId.ToHex,
        ["scalar.toLocalDate"] = FunctionId.ToLocalDate,
        ["scalar.toLocalDateTime"] = FunctionId.ToLocalDateTime,
        ["scalar.toTimestamp"] = FunctionId.ToTimestamp,
        ["scalar.translate"] = FunctionId.Translate,
        ["scalar.trim"] = FunctionId.Trim,
        ["scalar.trunc"] = FunctionId.Trunc,
        ["scalar.upper"] = FunctionId.Upper,
        ["scalar.uuid"] = FunctionId.Uuid,
        ["scalar.uuidToBin"] = FunctionId.UuidToBin,
        ["scalar.vendorAesDecrypt"] = FunctionId.VendorAesDecrypt,
        ["scalar.vendorAesEncrypt"] = FunctionId.VendorAesEncrypt,
        ["scalar.vendorCompress"] = FunctionId.VendorCompress,
        ["scalar.vendorDecode"] = FunctionId.VendorDecode,
        ["scalar.vendorDesDecrypt"] = FunctionId.VendorDesDecrypt,
        ["scalar.vendorDesEncrypt"] = FunctionId.VendorDesEncrypt,
        ["scalar.vendorEncode"] = FunctionId.VendorEncode,
        ["scalar.vendorPassword"] = FunctionId.VendorPassword,
        ["scalar.vendorSha1"] = FunctionId.VendorSha1,
        ["scalar.vendorSha2"] = FunctionId.VendorSha2,
        ["scalar.vendorUncompress"] = FunctionId.VendorUncompress,
        ["scalar.vendorUncompressedLength"] = FunctionId.VendorUncompressedLength,
        ["scalar.week"] = FunctionId.Week,
        ["scalar.widthBucket"] = FunctionId.WidthBucket,
        ["scalar.year"] = FunctionId.Year,
    };

    internal static SqlTypeDescriptor? ReferenceCapture(MethodBinding binding, IMethodSymbol method, IParameterSymbol parameter)
    {
        if (!ScalarValueType.UsesInferredReference(binding, method) &&
            !(parameter.NullableAnnotation == NullableAnnotation.Annotated && TryGet(binding, out _))) return null;
        if (parameter.Type.SpecialType == SpecialType.System_String) return SqlTypes.NullableText.Descriptor;
        return ScalarValueType.IsBinary(parameter.Type) ? SqlTypes.NullableBinary.Descriptor : null;
    }

    // INSERT accepts (source, start, length, replacement). The shared OVERLAY node
    // accepts (source, replacement, start, length) after C# has evaluated all inputs.
    internal static ImmutableArray<T> SqlOperandOrder<T>(IMethodSymbol method, ImmutableArray<T> inputs) =>
        method.Name is nameof(Sql.InsertText) or nameof(Sql.InsertTextNullable)
            ? [inputs[0], inputs[3], inputs[1], inputs[2]] : inputs;

    internal static ScalarFunctionSignature? Signature(FunctionId function, IMethodSymbol method)
    {
        var ordinary = ScalarFunctions.Signature(function);
        if (ordinary is not null && function == FunctionId.Overlay && method.Name is nameof(Sql.InsertText) or nameof(Sql.InsertTextNullable))
            return ordinary with { Inputs = [ScalarType.Text, ScalarType.Int32, ScalarType.Int32, ScalarType.Text] };
        if (ordinary is not null && function is (FunctionId.VendorPassword or FunctionId.VendorSha1 or FunctionId.VendorSha2) &&
            method.ReturnType is INamedTypeSymbol { TypeArguments: [{ SpecialType: SpecialType.System_String }] })
            return ordinary with { Inputs = ordinary.Inputs.SetItem(0, ScalarType.Text), Result = ScalarType.Text };
        return ordinary;
    }

    internal static ScalarType Input(ScalarFunctionSignature signature, int ordinal) =>
        signature.Inputs[signature.Variadic ? 0 : ordinal];

    internal static bool TryGet(MethodBinding binding, out FunctionId function)
    {
        if (!Functions.TryGetValue(binding.OperationId ?? "", out function)) return false;
        if (binding.OperationId == "insert.text-overlay")
            return binding.SemanticRecipeId is "Korda.Orm.Sql.InsertText" or "Korda.Orm.Sql.InsertTextNullable" && binding.ReplayRecipeId == binding.SemanticRecipeId;
        var recipe = function == FunctionId.CharLength && binding.SemanticRecipeId is
            "Korda.Orm.Sql.Length" or "Korda.Orm.Sql.LengthNullable" ? "Korda.Orm.Sql.Length" : "Korda.Orm.Sql." + function;
        return (binding.SemanticRecipeId == recipe || binding.SemanticRecipeId == recipe + "Nullable") &&
            binding.ReplayRecipeId == binding.SemanticRecipeId;
    }
}
