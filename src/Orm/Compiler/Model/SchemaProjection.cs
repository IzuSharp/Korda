using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record SchemaProjection(IInvocationOperation From, MethodBinding FromBinding, IInvocationOperation Select,
    MethodBinding SelectBinding, ImmutableArray<SchemaProjectionField> Fields, IPropertyReferenceOperation Table,
    SchemaTablePlan Relation)
{
    internal bool Distinct => SelectBinding.OperationId == "select.distinct-projection";

    internal static bool KnownSelect(MethodBinding binding) => (binding.OperationId, binding.ReplayRecipeId) is
        ("select.projection", "Korda.Orm.Sql.Select") or ("select.distinct-projection", "Korda.Orm.Sql.SelectDistinct");
}

internal sealed record SchemaProjectionField(IPropertyReferenceOperation Getter, SchemaColumnPlan Column);
