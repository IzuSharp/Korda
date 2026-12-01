using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Model;

internal sealed record SchemaCommand(IInvocationOperation Clause, IInvocationOperation Target,
    IPropertyReferenceOperation Table, SchemaTablePlan Relation, IInvocationOperation? Predicate,
    string? PredicateRecipe, ImmutableArray<string> Recipes)
{
    internal SchemaAssignment? Assignment { get; init; }
    internal SchemaComparison? Comparison { get; init; }
}

internal sealed record SchemaComparison(IInvocationOperation Call, MethodBinding Binding, IPropertyReferenceOperation Field,
    SchemaColumnPlan Column);

internal sealed record SchemaAssignment(IInvocationOperation Call, MethodBinding Binding, IPropertyReferenceOperation Field, SchemaColumnPlan Column);

internal sealed record SchemaReturning(IInvocationOperation Call, MethodBinding Binding, SchemaCommand Command,
    ImmutableArray<ReturningField> Fields, CastExpressionSyntax? Upcast)
{
    internal ReceiverOperation? Selected { get; init; }
}

internal sealed record ReturningField(IPropertyReferenceOperation Getter, SchemaColumnPlan Column);
