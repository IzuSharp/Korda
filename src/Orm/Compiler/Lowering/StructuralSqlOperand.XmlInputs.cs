using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadXmlInput(IInvocationOperation call, MethodBinding binding, out object? value)
    {
        value = null;
        if (binding.ResultRuleId is not ("xml.captured-text" or "xml.captured-value") || !ReferenceEquals(call, CapturedCall)) return false;
        var method = call.TargetMethod;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != method.ContainingType.ToDisplayString() + "." + method.Name ||
            binding.ParameterRoles[0].Role != ArgumentRole.RuntimeValue)
            throw StructuralXml.Unknown(call);
        object? receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
        var arguments = new object?[method.Parameters.Length];
        var raw = call.Arguments.Single(arg => arg.Parameter!.Ordinal == 0);
        bool lexical = binding.ResultRuleId == "xml.captured-value";
        if (lexical ? !IsXmlType(raw.Parameter!.Type, typeof(SqlXml)) : raw.Parameter!.Type.SpecialType != SpecialType.System_String)
            throw StructuralXml.Unknown(call);
        IField field = lexical ? ParameterField(SqlXml.Type, 0) : ParameterField(SqlTypes.Text, 0);
        arguments[0] = field;
        foreach (var argument in call.Arguments.Where(a => a.Parameter!.Ordinal != 0))
            arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        if (receiver is XmlQueryPassingStep query && field is Field<SqlXml> document)
        {
            var result = SqlTypes.NullableReference(SqlXml.Type);
            value = method.Name == nameof(query.PassingByRef) ? query.PassingByRef(document, result) : query.Passing(document, result);
        }
        else
        {
            string replay = receiver is XmlExistsPassingStep && lexical && method.Name == nameof(XmlExistsPassingStep.PassingByValue)
                ? nameof(XmlExistsPassingStep.PassingByRef) : method.Name;
            value = StructuralXml.Apply(replay, receiver, arguments, call);
        }
        CapturedSlots = [new(0, raw, field.TypeDescriptor, lexical ? StructuralInputType.Xml : StructuralInputType.Text)];
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
