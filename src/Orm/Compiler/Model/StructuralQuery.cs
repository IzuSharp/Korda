using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal sealed record StructuralQuery(IOperation Source, IStatementPart Statement, ImmutableArray<string> Recipes,
    int RelationCount, ImmutableArray<ILocalReferenceOperation> TableReads)
{
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
}
