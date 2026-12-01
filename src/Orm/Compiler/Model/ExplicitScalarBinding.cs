using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record ExplicitScalarBinding(IInvocationOperation Render, IInvocationOperation Bind, IInvocationOperation Query,
    IInvocationOperation Factory, ImmutableArray<ILocalReferenceOperation> Handles, IOperation Profile, IOperation Values,
    MethodBinding BindMethod, ImmutableArray<string> Recipes);
