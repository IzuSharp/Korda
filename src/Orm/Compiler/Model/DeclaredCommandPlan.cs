using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record DeclaredCommandPlan(IInvocationOperation Constructor, MethodBinding Binding, string Text,
    ImmutableArray<ScalarExpressionPlan> Fields);
