using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal sealed record StructuralQuery(IInvocationOperation Call, Query<object> Query, ImmutableArray<string> Recipes,
    int RelationCount, ImmutableArray<ILocalReferenceOperation> TableReads)
{
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
}
