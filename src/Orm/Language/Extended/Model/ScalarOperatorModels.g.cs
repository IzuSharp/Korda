// Source arities of the registered scalar functions with only required, typed field operands.
namespace Korda.Orm;

/// <summary>Inspects an existing scalar function using the exact SQL types of its ordered operands.</summary>
public static class ScalarOperatorModels
{
    /// <summary>Inspects the 0-operand scalar model and retains its registered construction rules.</summary>
    public static SqlOperatorModel<ValueTuple, Field<TResult>> GetScalarOperator<TResult>(this Field<TResult> model)
    {
        var function = Require(model.Node, 0);
        var result = model.Type;
        var operation = function.Function;
        return new(default, args => ScalarFunctions.Create(operation, result));
    }

    /// <summary>Inspects the 1-operand scalar model and retains its registered construction rules.</summary>
    public static SqlOperatorModel<ValueTuple<Field<T1>>, Field<TResult>> GetScalarOperator<TResult, T1>(this Field<TResult> model, SqlType<T1> type1)
    {
        var function = Require(model.Node, 1);
        var result = model.Type;
        var operation = function.Function;
        return new(ValueTuple.Create(Arg(0, type1)), args => ScalarFunctions.Create(operation, result, args.Item1));

        Field<T> Arg<T>(int index, SqlType<T> type) =>
            new SqlFieldOperand(function.Arguments[index], model.Captured).AsField(type);
    }

    /// <summary>Inspects the 2-operand scalar model and retains its registered construction rules.</summary>
    public static SqlOperatorModel<(Field<T1>, Field<T2>), Field<TResult>> GetScalarOperator<TResult, T1, T2>(this Field<TResult> model, SqlType<T1> type1, SqlType<T2> type2)
    {
        var function = Require(model.Node, 2);
        var result = model.Type;
        var operation = function.Function;
        return new((Arg(0, type1), Arg(1, type2)), args => ScalarFunctions.Create(operation, result, args.Item1, args.Item2));

        Field<T> Arg<T>(int index, SqlType<T> type) =>
            new SqlFieldOperand(function.Arguments[index], model.Captured).AsField(type);
    }

    /// <summary>Inspects the 3-operand scalar model and retains its registered construction rules.</summary>
    public static SqlOperatorModel<(Field<T1>, Field<T2>, Field<T3>), Field<TResult>> GetScalarOperator<TResult, T1, T2, T3>(this Field<TResult> model, SqlType<T1> type1, SqlType<T2> type2, SqlType<T3> type3)
    {
        var function = Require(model.Node, 3);
        var result = model.Type;
        var operation = function.Function;
        return new((Arg(0, type1), Arg(1, type2), Arg(2, type3)), args => ScalarFunctions.Create(operation, result, args.Item1, args.Item2, args.Item3));

        Field<T> Arg<T>(int index, SqlType<T> type) =>
            new SqlFieldOperand(function.Arguments[index], model.Captured).AsField(type);
    }

    /// <summary>Inspects the 4-operand scalar model and retains its registered construction rules.</summary>
    public static SqlOperatorModel<(Field<T1>, Field<T2>, Field<T3>, Field<T4>), Field<TResult>> GetScalarOperator<TResult, T1, T2, T3, T4>(this Field<TResult> model, SqlType<T1> type1, SqlType<T2> type2, SqlType<T3> type3, SqlType<T4> type4)
    {
        var function = Require(model.Node, 4);
        var result = model.Type;
        var operation = function.Function;
        return new((Arg(0, type1), Arg(1, type2), Arg(2, type3), Arg(3, type4)), args => ScalarFunctions.Create(operation, result, args.Item1, args.Item2, args.Item3, args.Item4));

        Field<T> Arg<T>(int index, SqlType<T> type) =>
            new SqlFieldOperand(function.Arguments[index], model.Captured).AsField(type);
    }

    private static FunctionNode Require(SqlNode node, int arity)
    {
        if (node is FunctionNode { Distinct: false } function && function.Arguments.Length == arity &&
            Degree(function.Function) == arity) return function;
        throw new KordaOrmException("KORM-QUERY-002", "Scalar.Operator", "The SQL expression does not have this required field-operand model.");
    }

    private static int Degree(FunctionId operation) => operation switch
    {
        FunctionId.CurrentCatalog or FunctionId.CurrentSchema or FunctionId.CurrentUser or FunctionId.Pi or
        FunctionId.Rand or FunctionId.Tau or FunctionId.Uuid => 0,
        FunctionId.Abs or FunctionId.Acos or FunctionId.Acosh or FunctionId.Acot or
        FunctionId.Acoth or FunctionId.Ascii or FunctionId.Asin or FunctionId.Asinh or
        FunctionId.Atan or FunctionId.Atanh or FunctionId.BinToUuid or FunctionId.BinaryBitLength or
        FunctionId.BinaryLength or FunctionId.BinaryMd5 or FunctionId.BinaryOctetLength or FunctionId.BitCount or
        FunctionId.BitLength or FunctionId.BitNot or FunctionId.Cbrt or FunctionId.Ceil or
        FunctionId.CharLength or FunctionId.Chr or FunctionId.Cos or FunctionId.Cosh or
        FunctionId.Cot or FunctionId.Coth or FunctionId.Digits or FunctionId.Exp or
        FunctionId.Floor or FunctionId.Ln or FunctionId.Log10 or FunctionId.Lower or
        FunctionId.Md5 or FunctionId.Neg or FunctionId.OctetLength or FunctionId.Reverse or
        FunctionId.Sign or FunctionId.Sin or FunctionId.Sinh or FunctionId.Space or
        FunctionId.Sqrt or FunctionId.Square or FunctionId.Tan or FunctionId.Tanh or
        FunctionId.ToHex or FunctionId.Upper or FunctionId.UuidToBin => 1,
        FunctionId.Atan2 or FunctionId.BinaryConcat or FunctionId.BinaryLtrim or FunctionId.BinaryRtrim or
        FunctionId.BinaryTrim or FunctionId.BitGet or FunctionId.Left or FunctionId.Log or
        FunctionId.Power or FunctionId.Repeat or FunctionId.Right or FunctionId.Root or
        FunctionId.Shl or FunctionId.Shr or FunctionId.ToDate or FunctionId.ToTimestamp => 2,
        FunctionId.SplitPart or FunctionId.SubstringIndex or FunctionId.Translate => 3,
        FunctionId.WidthBucket => 4,
        _ => -1
    };
}
