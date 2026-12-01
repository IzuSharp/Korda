using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadXml(IOperation input, out object? value)
    {
        if (TryReadSerialized(input, out value)) return true;
        if (input is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32,
                Operand.Type: { } enumType, Operand: var ordinal } && IsXmlType(enumType, typeof(XmlPassingMode)))
        {
            value = (int)(XmlPassingMode)Read(ordinal, enumType)!;
            return true;
        }
        if (input is not IInvocationOperation call) return false;
        var method = call.TargetMethod;
        if (method.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.SqlTypes.NullableReference``1(Korda.Orm.SqlType{``0})" &&
            method.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlTypes).Assembly.FullName &&
            call.Arguments is [var declaration] && Read(declaration.Value, declaration.Parameter!.Type) is SqlTypeDescriptor sql &&
            sql == SqlXml.Type.Descriptor)
        {
            value = SqlTypes.NullableReference(SqlXml.Type).Descriptor;
            return true;
        }
        var row = matcher.Match(method).Binding;
        if (row is null) return false;
        if (TryReadXmlInput(call, row, out value)) return true;
        if (row.ResultRuleId is not ("xml.closed" or "aggregate.closed-order") ||
            row.SemanticRecipeId != row.ReplayRecipeId || row.ReplayRecipeId != method.ContainingType.ToDisplayString() + "." + method.Name)
            return false;
        object? receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
        var arguments = new object?[method.Parameters.Length];
        foreach (var argument in call.Arguments)
            arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        value = method.ContainingType.Name switch
        {
            _ when row.ResultRuleId == "aggregate.closed-order" => StructuralAggregateOrder.Apply(method.Name, arguments, call),
            nameof(XmlModelOperations) => StructuralXmlModel.Apply(method.Name, arguments, call),
            _ => StructuralXml.Apply(method.Name, receiver, arguments, call)
        };
        if (!row.ReceiverOperations.IsEmpty && row.ResultRuleId == "aggregate.closed-order")
            RecordReceiverOperation(row, input, StructuralAggregateOrder.Receiver(value, input));
        else if (!row.ReceiverOperations.IsEmpty && arguments[0] is Condition condition)
            RecordReceiverOperation(row, input, condition.Node is NotNode ? "isnotdocument" : "isdocument");
        IncludesStructuralQuery = true;
        recipes.Add(row.ReplayRecipeId);
        return true;
    }

    private static bool IsXmlType(ITypeSymbol symbol, Type type) =>
        symbol.ToDisplayString() == type.FullName && symbol.ContainingAssembly.Identity.GetDisplayName() == type.Assembly.FullName;
}
