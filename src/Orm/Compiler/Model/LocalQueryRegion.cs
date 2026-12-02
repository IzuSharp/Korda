using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal sealed record LocalQueryRegion(ILocalSymbol Local, TypeSyntax DeclaredType, IInvocationOperation Initializer,
    IdentifierNameSyntax Use, TextSpan Span)
{
    internal ImmutableArray<IInvocationOperation> DiscardedDefinitions { get; init; } = [];
}
