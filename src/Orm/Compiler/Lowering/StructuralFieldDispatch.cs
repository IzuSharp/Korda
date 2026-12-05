using System.Numerics;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal interface IStructuralFieldOperation
{
    object? Run<T>(Field<T> field);
}

internal static class StructuralFieldDispatch
{
    internal static object? Visit(object? input, IStructuralFieldOperation operation, IOperation at) =>
        input switch
        {
            Field<sbyte> field => operation.Run(field),
            Field<sbyte?> field => operation.Run(field),
            Field<byte> field => operation.Run(field),
            Field<byte?> field => operation.Run(field),
            Field<ushort> field => operation.Run(field),
            Field<ushort?> field => operation.Run(field),
            Field<uint> field => operation.Run(field),
            Field<uint?> field => operation.Run(field),
            Field<ulong> field => operation.Run(field),
            Field<ulong?> field => operation.Run(field),
            Field<short> field => operation.Run(field),
            Field<short?> field => operation.Run(field),
            Field<int> field => operation.Run(field),
            Field<int?> field => operation.Run(field),
            Field<long> field => operation.Run(field),
            Field<long?> field => operation.Run(field),
            Field<BigInteger> field => operation.Run(field),
            Field<BigInteger?> field => operation.Run(field),
            Field<float> field => operation.Run(field),
            Field<float?> field => operation.Run(field),
            Field<double> field => operation.Run(field),
            Field<double?> field => operation.Run(field),
            Field<decimal> field => operation.Run(field),
            Field<decimal?> field => operation.Run(field),
            Field<bool> field => operation.Run(field),
            Field<bool?> field => operation.Run(field),
            Field<DateOnly> field => operation.Run(field),
            Field<DateOnly?> field => operation.Run(field),
            Field<TimeOnly> field => operation.Run(field),
            Field<TimeOnly?> field => operation.Run(field),
            Field<SqlOffsetTime> field => operation.Run(field),
            Field<SqlOffsetTime?> field => operation.Run(field),
            Field<DateTime> field => operation.Run(field),
            Field<DateTime?> field => operation.Run(field),
            Field<DateTimeOffset> field => operation.Run(field),
            Field<DateTimeOffset?> field => operation.Run(field),
            Field<Guid> field => operation.Run(field),
            Field<Guid?> field => operation.Run(field),
            Field<byte[]> field => operation.Run(field),
            Field<string> field => operation.Run(field),
            Field<SqlArray<short>?> field => operation.Run(field),
            Field<SqlArray<short?>?> field => operation.Run(field),
            Field<SqlArray<int>?> field => operation.Run(field),
            Field<SqlArray<int?>?> field => operation.Run(field),
            Field<SqlArray<long>?> field => operation.Run(field),
            Field<SqlArray<long?>?> field => operation.Run(field),
            Field<SqlArray<float>?> field => operation.Run(field),
            Field<SqlArray<float?>?> field => operation.Run(field),
            Field<SqlArray<double>?> field => operation.Run(field),
            Field<SqlArray<double?>?> field => operation.Run(field),
            Field<SqlArray<decimal>?> field => operation.Run(field),
            Field<SqlArray<decimal?>?> field => operation.Run(field),
            Field<SqlArray<bool>?> field => operation.Run(field),
            Field<SqlArray<bool?>?> field => operation.Run(field),
            Field<SqlArray<string>?> field => operation.Run(field),
            Field<SqlArray<byte[]>?> field => operation.Run(field),
            Field<SqlArray<short>> field => operation.Run(field),
            Field<SqlArray<short?>> field => operation.Run(field),
            Field<SqlArray<int>> field => operation.Run(field),
            Field<SqlArray<int?>> field => operation.Run(field),
            Field<SqlArray<long>> field => operation.Run(field),
            Field<SqlArray<long?>> field => operation.Run(field),
            Field<SqlArray<float>> field => operation.Run(field),
            Field<SqlArray<float?>> field => operation.Run(field),
            Field<SqlArray<double>> field => operation.Run(field),
            Field<SqlArray<double?>> field => operation.Run(field),
            Field<SqlArray<decimal>> field => operation.Run(field),
            Field<SqlArray<decimal?>> field => operation.Run(field),
            Field<SqlArray<bool>> field => operation.Run(field),
            Field<SqlArray<bool?>> field => operation.Run(field),
            Field<SqlArray<string?>> field => operation.Run(field),
            Field<SqlXml> field => operation.Run(field),
            Field<JsonText> field => operation.Run(field),
            Field<JsonText?> field => operation.Run(field),
            Field<JsonbText> field => operation.Run(field),
            Field<JsonbText?> field => operation.Run(field),
            _ => throw new StructuralSqlOperand.Unproved(at, "ORMPC004", "The operand requires a field with a known CLR carrier.")
        };
}
