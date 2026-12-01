using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record StaticDdl(IInvocationOperation Entry, IInvocationOperation Completion, string Name,
    ImmutableArray<string> Recipes);
