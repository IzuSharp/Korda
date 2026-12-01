using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record SchemaCommand(IInvocationOperation Clause, IInvocationOperation Target,
    IPropertyReferenceOperation Table, SchemaTablePlan Relation, IInvocationOperation? Predicate,
    string? PredicateRecipe, ImmutableArray<string> Recipes);
