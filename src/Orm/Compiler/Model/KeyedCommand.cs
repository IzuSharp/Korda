using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record KeyedCommand(IInvocationOperation Call, KeyedMerge Mutation,
    ImmutableArray<ILocalReferenceOperation> Reads, ImmutableArray<string> Recipes);
