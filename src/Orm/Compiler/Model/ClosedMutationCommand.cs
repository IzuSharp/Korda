using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record ClosedMutationCommand(IInvocationOperation Call, Mutation Mutation,
    ImmutableArray<ILocalReferenceOperation> Reads, ImmutableArray<string> Recipes);
