using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record SchemaCommand(IInvocationOperation Clause, IInvocationOperation Target,
    IPropertyReferenceOperation Table, SchemaTablePlan Relation, IInvocationOperation? Predicate,
    string? PredicateRecipe, ImmutableArray<string> Recipes)
{
    internal SchemaComparison? Comparison { get; init; }
}

internal sealed record SchemaComparison(IInvocationOperation Call, MethodBinding Binding, IPropertyReferenceOperation Field,
    SchemaColumnPlan Column);
