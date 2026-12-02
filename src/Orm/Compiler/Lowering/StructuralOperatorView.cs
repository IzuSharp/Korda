using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

// Keep the ordinary constructor and its original closed generic tuple. Only source-proved positions are exchanged.
internal sealed class StructuralOperatorView(ImmutableArray<object?> arguments, Func<ImmutableArray<object?>, object?> build)
{
    internal int Count => arguments.Length;
    private Func<int, object?, object?>? ReadTypeWitness { get; init; }
    internal StructuralOperatorView ReadWitnesses(Func<int, object?, object?> witness) => new(arguments, build) { ReadTypeWitness = witness };
    internal object? Get(int index) => ReadTypeWitness is null ? arguments[index] : ReadTypeWitness(index, arguments[index]);

    internal object? With(int index, object? value, IOperation at) =>
        build(arguments.SetItem(index, Restore(value, at)));

    internal object? Construct(ImmutableArray<object?> values, IOperation at)
    {
        if (values.Length != Count) throw Unproved(at);
        return build([.. values.Select(value => Restore(value, at))]);
    }

    private static object? Restore(object? value, IOperation at) => value is SqlTypeDescriptor descriptor
        ? StructuralDocumentConstructor.WithType(descriptor, new Witness(), at) : value;

    private sealed record Witness : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => type;
    }

    internal static StructuralSqlOperand.Unproved Unproved(IOperation at) =>
        new(at, "ORMPC004", "The SQL operator needs a known model, typed operands and a fixed position.");

    internal static StructuralOperatorView From<TResult>(SqlOperatorModel<ValueTuple, TResult> model, IOperation at) =>
        new(model.GetArguments(), _ => model.GetConstructor()(default));

    internal static StructuralOperatorView From<T1, TResult>(SqlOperatorModel<ValueTuple<T1>, TResult> model, IOperation at) =>
        new(model.GetArguments(), args => model.GetConstructor()(ValueTuple.Create(Operand<T1>(args[0], at))));

    internal static StructuralOperatorView From<T1, T2, TResult>(SqlOperatorModel<(T1, T2), TResult> model, IOperation at) =>
        new(model.GetArguments(), args => model.GetConstructor()((
            Operand<T1>(args[0], at), Operand<T2>(args[1], at))));

    internal static StructuralOperatorView From<T1, T2, T3, TResult>(SqlOperatorModel<(T1, T2, T3), TResult> model, IOperation at) =>
        new(model.GetArguments(), args => model.GetConstructor()((
            Operand<T1>(args[0], at), Operand<T2>(args[1], at),
            Operand<T3>(args[2], at))));

    internal static StructuralOperatorView From<T1, T2, T3, T4, TResult>(SqlOperatorModel<(T1, T2, T3, T4), TResult> model, IOperation at) =>
        new(model.GetArguments(), args => model.GetConstructor()((
            Operand<T1>(args[0], at), Operand<T2>(args[1], at),
            Operand<T3>(args[2], at), Operand<T4>(args[3], at))));

    internal static StructuralOperatorView From<T1, T2, T3, T4, T5, TResult>(SqlOperatorModel<(T1, T2, T3, T4, T5), TResult> model, IOperation at) =>
        new(model.GetArguments(), args => model.GetConstructor()((
            Operand<T1>(args[0], at), Operand<T2>(args[1], at),
            Operand<T3>(args[2], at), Operand<T4>(args[3], at),
            Operand<T5>(args[4], at))));

    internal static StructuralOperatorView From<T1, T2, T3, T4, T5, T6, TResult>(SqlOperatorModel<(T1, T2, T3, T4, T5, T6), TResult> model, IOperation at) =>
        new(model.GetArguments(), args => model.GetConstructor()((
            Operand<T1>(args[0], at), Operand<T2>(args[1], at),
            Operand<T3>(args[2], at), Operand<T4>(args[3], at),
            Operand<T5>(args[4], at), Operand<T6>(args[5], at))));

    internal static StructuralOperatorView From<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(SqlOperatorModel<(T1, T2, T3, T4, T5, T6, T7, T8), TResult> model, IOperation at) =>
        new(model.GetArguments(), args => model.GetConstructor()((
            Operand<T1>(args[0], at), Operand<T2>(args[1], at),
            Operand<T3>(args[2], at), Operand<T4>(args[3], at),
            Operand<T5>(args[4], at), Operand<T6>(args[5], at),
            Operand<T7>(args[6], at), Operand<T8>(args[7], at))));

    private static T Operand<T>(object? value, IOperation at)
    {
        if (value is T typed) return typed;
        if (value is null && default(T) is null) return default!;
        throw Unproved(at);
    }
}
