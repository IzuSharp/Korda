using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record StructuralQuery(IInvocationOperation Call, Query<object> Query, ImmutableArray<string> Recipes,
    int RelationCount, ImmutableArray<ILocalReferenceOperation> TableReads);
