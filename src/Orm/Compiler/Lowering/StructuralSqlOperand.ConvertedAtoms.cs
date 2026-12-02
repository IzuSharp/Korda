using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal static bool IsLiteralReplacement(IInvocationOperation call, MethodBinding? binding, KnownMethodMatcher matcher) =>
        binding?.ResultRuleId is "atom.replaced-value" or "atom.replaced-converted" &&
        call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is IInvocationOperation original &&
        matcher.Match(original.TargetMethod).Binding?.OperationId == "atom.a02.literal";

    private bool TryReadConvertedAtom(IOperation source, out object? value)
    {
        value = null;
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not
            { ResultRuleId: "atom.converted-literal" or "atom.converted-value" or "atom.replaced-value" or "atom.replaced-converted" } binding) return false;
        bool replacement = binding.ResultRuleId is "atom.replaced-value" or "atom.replaced-converted";
        var original = replacement ? call.Arguments.Single(a => a.Parameter!.Ordinal == 0) : null;
        var raw = call.Arguments.Single(a => a.Parameter!.Ordinal == (replacement ? 1 : 0));
        bool literal = binding.ResultRuleId == "atom.converted-literal" || IsLiteralReplacement(call, binding, matcher);
        SqlTypeDescriptor? type = null;
        if (original is not null)
        {
            if (literal)
            {
                if (Read(original.Value, original.Parameter!.Type) is not IField field) throw Invalid(original);
                type = field.TypeDescriptor;
            }
            else
            {
                var origin = original.Value is ILocalReferenceOperation local ? NameInspectionLiteral.UnchangedLocalInitializer(local) : original.Value;
                if (origin is not IInvocationOperation factory || matcher.Match(factory.TargetMethod).Binding is not { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs" } first ||
                    factory.Type is not INamedTypeSymbol { TypeArguments: [var element] } || ScalarValueType.Find(element) is not { } scalar)
                    throw Invalid(original);
                if (factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "type") is { } declared)
                    type = Read(declared.Value, declared.Parameter!.Type) as SqlTypeDescriptor;
                else type = ScalarValueType.UsesInferredReference(first, factory.TargetMethod) ? scalar.InferredDescriptor : scalar.Descriptor;
                // The inline source is replaced with its original scalar snapshot. A custom
                // witness can carry C# effects and needs a separate evaluation recipe.
                if (original.Value is IInvocationOperation && (factory.Arguments.Length != 1 || type != scalar.Descriptor && type != scalar.InferredDescriptor))
                    throw Invalid(original);
            }
        }
        var argument = call.Arguments.FirstOrDefault(a => a.Parameter?.Name == "conversion");
        if (argument is not null)
        {
            var converter = argument.Value is ILocalReferenceOperation local ? NameInspectionLiteral.UnchangedLocalInitializer(local) : argument.Value;
            if (converter is not IInvocationOperation creation || creation.TargetMethod.Name != nameof(StaticConversion<int,int>.Create) ||
                creation.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Types" ||
                creation.TargetMethod.ContainingType.OriginalDefinition.ToDisplayString() != "Korda.Orm.StaticConversion<TStore, TUser>")
                throw Invalid(argument);
            var declared = creation.Arguments.Single(a => a.Parameter?.Name == "userType");
            if (Read(declared.Value, declared.Parameter!.Type) is not SqlTypeDescriptor user || type is not null && type != user)
                throw Invalid(argument);
            type = user;
            if (literal && (!IdentityConversion(creation, user) || argument.Value is ILocalReferenceOperation))
                throw Invalid(argument);
        }
        if (type is null || call.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } || ScalarValueType.Find(carrier) is null ||
            call.SemanticModel is not { } model || ClrIdentityBuilder.FromSymbol(carrier, model.Compilation) != type.ClrIdentity) throw Invalid(call);
        if (literal)
        {
            if (!raw.Value.ConstantValue.HasValue || argument is not null && raw.Value.ConstantValue.Value is null) throw Invalid(raw);
            value = StructuralDocumentConstructor.WithType(type, new ErasedLiteral(raw.Value.ConstantValue.Value), call);
        }
        else
        {
            if (!ReferenceEquals(CapturedCall, call)) throw Invalid(call);
            CapturedSlots = [new StructuralInputSlot(0, raw, type, StructuralInputType.DeclaredType) { ConvertedCarrier = carrier }];
            value = StructuralArrayModel.RecoverField(new SqlFieldOperand(SqlSemanticBuilder.Parameter(new SlotId(1), type), ParameterValues.Empty, type), type, call);
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }

    private bool IdentityConversion(IInvocationOperation conversion, SqlTypeDescriptor user)
    {
        var store = conversion.Arguments.Single(a => a.Parameter?.Name == "storeType");
        var id = conversion.Arguments.Single(a => a.Parameter?.Name == "id");
        var nulls = conversion.Arguments.Single(a => a.Parameter?.Name == "nullPolicy");
        if (Read(store.Value, store.Parameter!.Type) is not SqlTypeDescriptor storage || storage != user ||
            id.Value.ConstantValue.Value is not string name || string.IsNullOrWhiteSpace(name) ||
            nulls.Value.ConstantValue.Value is not int policy || policy != (int)NullConversionPolicy.Reject) return false;
        foreach (var arg in conversion.Arguments.Where(a => a.Parameter?.Name is "toStore" or "fromStore"))
        {
            if (arg.Value is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } ||
                lambda.Body.Operations is not [IReturnOperation { ReturnedValue: IParameterReferenceOperation read }] ||
                !SymbolEqualityComparer.Default.Equals(lambda.Symbol.Parameters.Single(), read.Parameter)) return false;
        }
        return true;
    }

    private static Unproved Invalid(IOperation operation) =>
        new(operation, "ORMPC004", "The parameter replacement requires its original declared shape and a proved conversion endpoint.");
}
