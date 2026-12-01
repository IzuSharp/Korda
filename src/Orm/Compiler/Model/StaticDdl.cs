using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal sealed record StaticDdl(IInvocationOperation Completion, IStatementPart Command,
    ImmutableArray<string> Recipes, int RelationCount, ImmutableArray<ILocalReferenceOperation> TableReads)
{
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
}
