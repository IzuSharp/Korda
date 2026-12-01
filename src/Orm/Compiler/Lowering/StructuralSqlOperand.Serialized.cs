using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadSerialized(IOperation input, out object? value)
    {
        value = null;
        if (input is IPropertyReferenceOperation { Instance: { } source, Property.GetMethod: { } getter } &&
            matcher.Match(getter).Binding is { ResultRuleId: "document.serialized-data" } read)
        {
            if (Read(source, source.Type!) is not SqlData data) throw StructuralXml.Unknown(input);
            value = data.Data;
            RecordReceiverOperation(read, input, data switch
            {
                SqlXml => "xml",
                SqlDecfloat or SqlGeometry or SqlGeography => "serialized",
                _ => throw StructuralXml.Unknown(input)
            });
            IncludesStructuralQuery = true;
            recipes.Add(read.ReplayRecipeId!);
            return true;
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding) return false;
        if (binding.ResultRuleId == "document.runtime-value")
            throw new Unproved(call, "ORMPC004", "The ordinal string hash must run in the consumer process at a runtime capture.");
        if (binding.ResultRuleId != "document.lexical") return false;
        object? instance = call.Instance is { } receiver ? Read(receiver, receiver.Type!) : null;
        object? argument = call.Arguments is [var arg] ? Read(arg.Value, arg.Parameter!.Type) : null;
        value = (binding.ReplayRecipeId, instance, argument) switch
        {
            ("Korda.Orm.SqlXml.ValueOf", null, null or string) => SqlXml.ValueOf((string?)argument),
            ("Korda.Orm.SqlXml.OrNull", null, null or string) => SqlXml.OrNull((string?)argument),
            ("Korda.Orm.SqlXml.ToString", SqlXml xml, null) => xml.ToString(),
            ("Korda.Orm.SqlXml.Equals", SqlXml xml, _) => xml.Equals(argument),
            ("Korda.Orm.SqlGeometry.ValueOf", null, null or string) => SqlGeometry.ValueOf((string?)argument),
            ("Korda.Orm.SqlGeometry.OrNull", null, null or string) => SqlGeometry.OrNull((string?)argument),
            ("Korda.Orm.SqlGeography.ValueOf", null, null or string) => SqlGeography.ValueOf((string?)argument),
            ("Korda.Orm.SqlGeography.OrNull", null, null or string) => SqlGeography.OrNull((string?)argument),
            ("Korda.Orm.SqlDecfloat.ValueOf", null, null or string) => SqlDecfloat.ValueOf((string?)argument),
            ("Korda.Orm.SqlDecfloat.OrNull", null, null or string) => SqlDecfloat.OrNull((string?)argument),
            _ => throw StructuralXml.Unknown(input)
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }
}
