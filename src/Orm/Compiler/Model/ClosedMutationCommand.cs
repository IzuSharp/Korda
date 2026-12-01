using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record ClosedMutationCommand(IInvocationOperation Call, Mutation Mutation,
    ImmutableArray<ILocalReferenceOperation> Reads, ImmutableArray<string> Recipes)
{
    internal FrozenMutationValues? Values { get; init; }
}

internal sealed record FrozenMutationValues(MethodBinding Binding, ImmutableArray<SqlTypeDescriptor> Types,
    ImmutableArray<IArgumentOperation> Arguments, INamedTypeSymbol? Record, int RowCount, bool Sequence)
{
    internal int SlotCount => RowCount * Types.Length;
}
