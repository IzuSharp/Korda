// Typed positions inherited by public jOOQ 3.21.10 QOM operators.
namespace Korda.Orm;

/// <summary>Reads or replaces one argument of a typed SQL operator without changing its other arguments.</summary>
public static class SqlOperatorPositions
{
    /// <summary>Reads argument 1 of a 1-operand SQL operator.</summary>
    public static T1 GetArg1<T1, TResult>(this SqlOperatorModel<ValueTuple<T1>, TResult> model) =>
        model.Operands.Item1;

    /// <summary>Reconstructs the 1-operand SQL operator with a replacement at position 1.</summary>
    public static TResult WithArg1<T1, TResult>(this SqlOperatorModel<ValueTuple<T1>, TResult> model, T1 value)
    {
        var args = model.Operands;
        args.Item1 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 1 of a 2-operand SQL operator.</summary>
    public static T1 GetArg1<T1, T2, TResult>(this SqlOperatorModel<(T1, T2), TResult> model) =>
        model.Operands.Item1;

    /// <summary>Reconstructs the 2-operand SQL operator with a replacement at position 1.</summary>
    public static TResult WithArg1<T1, T2, TResult>(this SqlOperatorModel<(T1, T2), TResult> model, T1 value)
    {
        var args = model.Operands;
        args.Item1 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 2 of a 2-operand SQL operator.</summary>
    public static T2 GetArg2<T1, T2, TResult>(this SqlOperatorModel<(T1, T2), TResult> model) =>
        model.Operands.Item2;

    /// <summary>Reconstructs the 2-operand SQL operator with a replacement at position 2.</summary>
    public static TResult WithArg2<T1, T2, TResult>(this SqlOperatorModel<(T1, T2), TResult> model, T2 value)
    {
        var args = model.Operands;
        args.Item2 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 1 of a 3-operand SQL operator.</summary>
    public static T1 GetArg1<T1, T2, T3, TResult>(this SqlOperatorModel<(T1, T2, T3), TResult> model) =>
        model.Operands.Item1;

    /// <summary>Reconstructs the 3-operand SQL operator with a replacement at position 1.</summary>
    public static TResult WithArg1<T1, T2, T3, TResult>(this SqlOperatorModel<(T1, T2, T3), TResult> model, T1 value)
    {
        var args = model.Operands;
        args.Item1 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 2 of a 3-operand SQL operator.</summary>
    public static T2 GetArg2<T1, T2, T3, TResult>(this SqlOperatorModel<(T1, T2, T3), TResult> model) =>
        model.Operands.Item2;

    /// <summary>Reconstructs the 3-operand SQL operator with a replacement at position 2.</summary>
    public static TResult WithArg2<T1, T2, T3, TResult>(this SqlOperatorModel<(T1, T2, T3), TResult> model, T2 value)
    {
        var args = model.Operands;
        args.Item2 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 3 of a 3-operand SQL operator.</summary>
    public static T3 GetArg3<T1, T2, T3, TResult>(this SqlOperatorModel<(T1, T2, T3), TResult> model) =>
        model.Operands.Item3;

    /// <summary>Reconstructs the 3-operand SQL operator with a replacement at position 3.</summary>
    public static TResult WithArg3<T1, T2, T3, TResult>(this SqlOperatorModel<(T1, T2, T3), TResult> model, T3 value)
    {
        var args = model.Operands;
        args.Item3 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 1 of a 4-operand SQL operator.</summary>
    public static T1 GetArg1<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model) =>
        model.Operands.Item1;

    /// <summary>Reconstructs the 4-operand SQL operator with a replacement at position 1.</summary>
    public static TResult WithArg1<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model, T1 value)
    {
        var args = model.Operands;
        args.Item1 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 2 of a 4-operand SQL operator.</summary>
    public static T2 GetArg2<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model) =>
        model.Operands.Item2;

    /// <summary>Reconstructs the 4-operand SQL operator with a replacement at position 2.</summary>
    public static TResult WithArg2<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model, T2 value)
    {
        var args = model.Operands;
        args.Item2 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 3 of a 4-operand SQL operator.</summary>
    public static T3 GetArg3<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model) =>
        model.Operands.Item3;

    /// <summary>Reconstructs the 4-operand SQL operator with a replacement at position 3.</summary>
    public static TResult WithArg3<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model, T3 value)
    {
        var args = model.Operands;
        args.Item3 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 4 of a 4-operand SQL operator.</summary>
    public static T4 GetArg4<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model) =>
        model.Operands.Item4;

    /// <summary>Reconstructs the 4-operand SQL operator with a replacement at position 4.</summary>
    public static TResult WithArg4<T1, T2, T3, T4, TResult>(this SqlOperatorModel<(T1, T2, T3, T4), TResult> model, T4 value)
    {
        var args = model.Operands;
        args.Item4 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 1 of a 5-operand SQL operator.</summary>
    public static T1 GetArg1<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model) =>
        model.Operands.Item1;

    /// <summary>Reconstructs the 5-operand SQL operator with a replacement at position 1.</summary>
    public static TResult WithArg1<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model, T1 value)
    {
        var args = model.Operands;
        args.Item1 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 2 of a 5-operand SQL operator.</summary>
    public static T2 GetArg2<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model) =>
        model.Operands.Item2;

    /// <summary>Reconstructs the 5-operand SQL operator with a replacement at position 2.</summary>
    public static TResult WithArg2<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model, T2 value)
    {
        var args = model.Operands;
        args.Item2 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 3 of a 5-operand SQL operator.</summary>
    public static T3 GetArg3<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model) =>
        model.Operands.Item3;

    /// <summary>Reconstructs the 5-operand SQL operator with a replacement at position 3.</summary>
    public static TResult WithArg3<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model, T3 value)
    {
        var args = model.Operands;
        args.Item3 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 4 of a 5-operand SQL operator.</summary>
    public static T4 GetArg4<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model) =>
        model.Operands.Item4;

    /// <summary>Reconstructs the 5-operand SQL operator with a replacement at position 4.</summary>
    public static TResult WithArg4<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model, T4 value)
    {
        var args = model.Operands;
        args.Item4 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 5 of a 5-operand SQL operator.</summary>
    public static T5 GetArg5<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model) =>
        model.Operands.Item5;

    /// <summary>Reconstructs the 5-operand SQL operator with a replacement at position 5.</summary>
    public static TResult WithArg5<T1, T2, T3, T4, T5, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model, T5 value)
    {
        var args = model.Operands;
        args.Item5 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 1 of a 6-operand SQL operator.</summary>
    public static T1 GetArg1<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model) =>
        model.Operands.Item1;

    /// <summary>Reconstructs the 6-operand SQL operator with a replacement at position 1.</summary>
    public static TResult WithArg1<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model, T1 value)
    {
        var args = model.Operands;
        args.Item1 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 2 of a 6-operand SQL operator.</summary>
    public static T2 GetArg2<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model) =>
        model.Operands.Item2;

    /// <summary>Reconstructs the 6-operand SQL operator with a replacement at position 2.</summary>
    public static TResult WithArg2<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model, T2 value)
    {
        var args = model.Operands;
        args.Item2 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 3 of a 6-operand SQL operator.</summary>
    public static T3 GetArg3<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model) =>
        model.Operands.Item3;

    /// <summary>Reconstructs the 6-operand SQL operator with a replacement at position 3.</summary>
    public static TResult WithArg3<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model, T3 value)
    {
        var args = model.Operands;
        args.Item3 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 4 of a 6-operand SQL operator.</summary>
    public static T4 GetArg4<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model) =>
        model.Operands.Item4;

    /// <summary>Reconstructs the 6-operand SQL operator with a replacement at position 4.</summary>
    public static TResult WithArg4<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model, T4 value)
    {
        var args = model.Operands;
        args.Item4 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 5 of a 6-operand SQL operator.</summary>
    public static T5 GetArg5<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model) =>
        model.Operands.Item5;

    /// <summary>Reconstructs the 6-operand SQL operator with a replacement at position 5.</summary>
    public static TResult WithArg5<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model, T5 value)
    {
        var args = model.Operands;
        args.Item5 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 6 of a 6-operand SQL operator.</summary>
    public static T6 GetArg6<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model) =>
        model.Operands.Item6;

    /// <summary>Reconstructs the 6-operand SQL operator with a replacement at position 6.</summary>
    public static TResult WithArg6<T1, T2, T3, T4, T5, T6, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model, T6 value)
    {
        var args = model.Operands;
        args.Item6 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 1 of a 8-operand SQL operator.</summary>
    public static T1 GetArg1<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item1;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 1.</summary>
    public static TResult WithArg1<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T1 value)
    {
        var args = model.Operands;
        args.Item1 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 2 of a 8-operand SQL operator.</summary>
    public static T2 GetArg2<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item2;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 2.</summary>
    public static TResult WithArg2<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T2 value)
    {
        var args = model.Operands;
        args.Item2 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 3 of a 8-operand SQL operator.</summary>
    public static T3 GetArg3<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item3;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 3.</summary>
    public static TResult WithArg3<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T3 value)
    {
        var args = model.Operands;
        args.Item3 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 4 of a 8-operand SQL operator.</summary>
    public static T4 GetArg4<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item4;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 4.</summary>
    public static TResult WithArg4<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T4 value)
    {
        var args = model.Operands;
        args.Item4 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 5 of a 8-operand SQL operator.</summary>
    public static T5 GetArg5<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item5;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 5.</summary>
    public static TResult WithArg5<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T5 value)
    {
        var args = model.Operands;
        args.Item5 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 6 of a 8-operand SQL operator.</summary>
    public static T6 GetArg6<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item6;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 6.</summary>
    public static TResult WithArg6<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T6 value)
    {
        var args = model.Operands;
        args.Item6 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 7 of a 8-operand SQL operator.</summary>
    public static T7 GetArg7<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item7;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 7.</summary>
    public static TResult WithArg7<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T7 value)
    {
        var args = model.Operands;
        args.Item7 = value;
        return model.GetConstructor()(args);
    }

    /// <summary>Reads argument 8 of a 8-operand SQL operator.</summary>
    public static T8 GetArg8<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model) =>
        model.Operands.Item8;

    /// <summary>Reconstructs the 8-operand SQL operator with a replacement at position 8.</summary>
    public static TResult WithArg8<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(this SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, T8 value)
    {
        var args = model.Operands;
        args.Item8 = value;
        return model.GetConstructor()(args);
    }

}
