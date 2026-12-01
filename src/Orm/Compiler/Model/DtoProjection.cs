using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record DtoField(IInvocationOperation Field, string Alias, ScalarValueType? Scalar,
    MemberPlan Member, MethodBinding AliasBinding);

internal sealed record DtoProjection(IInvocationOperation Select, IInvocationOperation Field, string Alias,
    ScalarValueType? ColumnType, string ResultTypeName, bool ReferenceResult, MethodBinding AliasBinding, MethodBinding ProjectBinding)
{
    internal IInvocationOperation? WholeProject { get; init; }
    internal ImmutableArray<DtoField> OutputFields { get; init; } = [];
    internal ImmutableArray<IInvocationOperation> NestedProjects { get; init; } = [];
    internal IInvocationOperation ExpressionRoot => WholeProject is null ? Field : Select;
}
