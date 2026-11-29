using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace Korda.Orm;

/// <summary>The fixed, ordered operands and typed reconstruction function of an existing SQL operator.</summary>
public sealed class SqlOperatorModel<TArguments, TResult> where TArguments : struct, ITuple
{
    internal TArguments Operands { get; }
    private readonly Func<TArguments, TResult> constructor;

    internal SqlOperatorModel(TArguments operands, Func<TArguments, TResult> constructor) =>
        (Operands, this.constructor) = (operands, constructor);

    /// <summary>Reads every structural operand in order, preserving duplicates and absent optional arguments.</summary>
    public ImmutableArray<object?> GetArguments()
    {
        var result = ImmutableArray.CreateBuilder<object?>(Operands.Length);
        for (int i = 0; i < Operands.Length; i++) result.Add(Operands[i]);
        return result.MoveToImmutable();
    }

    /// <summary>Returns the constructor of this operator, including its original result and SQL type rules.</summary>
    public Func<TArguments, TResult> GetConstructor() => constructor;
}
