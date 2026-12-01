using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record StaticDdl(IInvocationOperation Completion, IStatementPart Command,
    ImmutableArray<string> Recipes, int RelationCount, ImmutableArray<ILocalReferenceOperation> TableReads);
