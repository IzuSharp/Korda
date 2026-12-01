using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record DtoColumn(IInvocationOperation Field, string Alias, ScalarValueType Type, MethodBinding AliasBinding);

internal sealed record DtoField(IInvocationOperation Field, string Alias, ScalarValueType? Scalar,
    MemberPlan Member, MethodBinding AliasBinding);

internal sealed record DtoProjection(IInvocationOperation Select, IInvocationOperation Field, string Alias,
    ScalarValueType? ColumnType, string ResultTypeName, bool ReferenceResult, MethodBinding AliasBinding, MethodBinding ProjectBinding)
{
    internal DtoProjection(IInvocationOperation select, IInvocationOperation project, ImmutableArray<DtoColumn> columns,
        string resultTypeName, bool referenceResult, MethodBinding projectBinding)
        : this(select, columns[0].Field, columns[0].Alias, columns[0].Type, resultTypeName, referenceResult,
            columns[0].AliasBinding, projectBinding) => Columns = columns;

    internal ImmutableArray<DtoColumn> Columns { get; init; } = [];
    internal bool IsFlat => !Columns.IsEmpty;
    internal IInvocationOperation Project => (IInvocationOperation)Select.Arguments[0].Value;
    internal IInvocationOperation? WholeProject { get; init; }
    internal ImmutableArray<DtoField> OutputFields { get; init; } = [];
    internal ImmutableArray<IInvocationOperation> NestedProjects { get; init; } = [];
    internal IInvocationOperation ExpressionRoot => IsFlat ? Project : WholeProject is null ? Field : Select;
}
