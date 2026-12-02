using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadQueryWitness(IOperation source, out object? result)
    {
        result = null;
        if (source is not IInvocationOperation { Instance: { } receiver, Arguments: [var arg] } call ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "query.operand-witness", ReplayRecipeId: { } recipe } binding ||
            recipe != binding.SemanticRecipeId || recipe != $"Korda.Orm.SqlQueryOperand.{call.TargetMethod.Name}") return false;
        if (Read(receiver, receiver.Type!) is not SqlQueryOperand operand) throw ComparisonFailure(receiver);
        var witness = Read(arg.Value, arg.Parameter!.Type);
        if (call.TargetMethod.Name == nameof(SqlQueryOperand.AsQuery) && witness is Projection<object> projection)
            result = operand.AsQuery(projection);
        else if (call.TargetMethod.Name == nameof(SqlQueryOperand.AsScalarQuery) && witness is SqlTypeDescriptor type)
        {
            var item = OperandQueries.ScalarItem(operand.Node, type);
            var field = StructuralArrayModel.RecoverField(new SqlFieldOperand(item.Expression, operand.Captured, type), type, call);
            result = StructuralFieldDispatch.Visit(field, new ScalarWitness(operand), call);
        }
        else throw ComparisonFailure(arg);
        recipes.Add(recipe);
        IncludesStructuralQuery = true;
        return true;
    }

    private sealed class ScalarWitness(SqlQueryOperand operand) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => PreserveShape(operand.AsScalarQuery(field.Type));
    }

    private bool TryReadPredicateProperty(IOperation source, out object? result)
    {
        result = null;
        if (source is not IPropertyReferenceOperation { Instance: { } receiver, Property.GetMethod: { } getter } property ||
            matcher.Match(getter).Binding is not { ResultRuleId: "comparison.closed", ReplayRecipeId: { } recipe } binding ||
            recipe != binding.SemanticRecipeId || recipe != $"Korda.Orm.{getter.ContainingType.Name}.{getter.Name}")
            return false;

        var instance = Read(receiver, receiver.Type!);
        result = (instance, getter.ContainingType.Name, getter.Name) switch
        {
            (SqlQueryOperand query, nameof(SqlQueryOperand), "get_Columns") => query.Columns,
            (SqlModelList<SqlFieldOperand> list, "SqlModelList", "get_Count") => list.Count,
            (SqlModelList<SqlFieldOperand> list, "SqlModelList", "get_First") => list.First,
            (SqlModelList<SqlFieldOperand> list, "SqlModelList", "get_Last") => list.Last,
            (SqlModelList<SqlFieldOperand> list, "SqlModelList", "get_Item") when
                property.Arguments is [var argument] && Read(argument.Value, argument.Parameter!.Type) is int index => Element(list, index, source),
            _ => throw ComparisonFailure(source)
        };
        recipes.Add(recipe);
        IncludesStructuralQuery = true;
        return true;
    }

    private static SqlFieldOperand Element(SqlModelList<SqlFieldOperand> list, int index, IOperation source)
    {
        try { return list[index]; }
        catch (IndexOutOfRangeException error) { throw new Unproved(source, "ORMPC008", error.Message); }
    }
}
