using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record ExplicitScalarBinding(IInvocationOperation Render, IInvocationOperation Bind, IInvocationOperation Query,
    ImmutableArray<ILocalReferenceOperation> Handles, IOperation Profile, IOperation Values,
    MethodBinding BindMethod, ScalarValueType ValueType, ImmutableArray<string> Recipes)
{
    internal MethodBinding? Page { get; init; }
    internal int ProjectionReads => Handles.Length - (Page is null ? 0 : 1);
    internal PostgresDeclarationRecipe? Declaration { get; init; }
    internal IOperation? Receiver { get; init; }
}
