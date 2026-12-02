using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadIndexInspection(IOperation input, out object? result)
    {
        if (input is IInvocationOperation { Arguments: [var receiver] } inspection &&
            matcher.Match(inspection.TargetMethod).Binding is { ResultRuleId: "ddl.index-inspection" } indexBinding)
        {
            string use;
            DdlBuilder<Ddl.Create, Ddl.Index>? index;
            if (receiver.Value is IInvocationOperation builder)
            {
                var source = StaticDdlCompiler.Builder(builder, matcher, recipes, this, out var failure);
                index = source?.Receiver as DdlBuilder<Ddl.Create, Ddl.Index>;
                if (index is null) throw new Unproved(builder, failure?.Code ?? "ORMPC004", "A create-index inspection needs a declared index.");
                use = "ddl";
            }
            else if (receiver.Value is IPropertyReferenceOperation { Property.GetMethod: { } getIndex } field &&
                matcher.Match(getIndex).Binding?.ReplayRecipeId == "Korda.Orm.SqlInlineIndex.get_Index" &&
                Read(field, field.Type!) is DdlBuilder<Ddl.Create, Ddl.Index> declared)
            {
                index = declared;
                // An inline index exposes index metadata. WithTable consumes its model table
                // as the replacement owner, the jOOQ Index.$table use of the same CLR getter.
                use = inspection.TargetMethod.Name == nameof(DdlModel.GetTable) &&
                    inspection.Parent is IArgumentOperation { Parameter.Ordinal: 1, Parent: IInvocationOperation replacement } &&
                    matcher.Match(replacement.TargetMethod).Binding?.OperationId == "model.d04.createindex.WithTable" ? "model" : "metadata";
            }
            else throw new Unproved(receiver.Value, "ORMPC004", "The inline index declaration must be known.");
            RecordReceiverOperation(indexBinding, inspection, use);
            result = inspection.TargetMethod.Name switch
            {
                nameof(DdlModel.GetOn) => index.GetOn(), nameof(DdlModel.GetTable) => index.GetTable(),
                nameof(DdlModel.GetUnique) => index.GetUnique(), nameof(DdlModel.GetWhere) => index.GetWhere(),
                _ => throw new Unproved(inspection, "ORMPC004", "Unknown index inspection.")
            };
            recipes.Add(indexBinding.ReplayRecipeId!);
            return true;
        }
        result = null;
        return false;
    }
}
