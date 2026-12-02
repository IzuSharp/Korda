using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal sealed record StaticDdl(IInvocationOperation Completion, IStatementPart Command,
    ImmutableArray<string> Recipes, int RelationCount, ImmutableArray<ILocalReferenceOperation> TableReads)
{
    internal ImmutableArray<IInvocationOperation> InlineParameters { get; init; } = [];
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
}
