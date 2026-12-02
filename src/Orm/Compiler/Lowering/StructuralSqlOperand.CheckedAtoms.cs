using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadCheckedAtom(IOperation input, out object? value)
    {
        value = null;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not
            { ResultRuleId: "atom.erased-literal" or "atom.erased-value" or "atom.frozen-value" } binding) return false;
        var raw = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        var carrier = call.TargetMethod.TypeArguments[0];
        var declaration = binding.ResultRuleId == "atom.frozen-value" ? FrozenDeclaration(raw.Value, call.TargetMethod) :
            call.Arguments.Single(a => a.Parameter!.Ordinal == 1);
        if (declaration is null || Read(declaration.Value, declaration.Parameter!.Type) is not SqlTypeDescriptor type ||
            ScalarValueType.Find(carrier) is null || call.SemanticModel is not { } model ||
            ClrIdentityBuilder.FromSymbol(carrier, model.Compilation) != type.ClrIdentity)
            throw new Unproved(raw, "ORMPC004", "The scalar value requires a closed descriptor of the same CLR type.");

        if (binding.ResultRuleId == "atom.erased-literal")
        {
            var boxed = raw.Value;
            while (boxed is IConversionOperation { Type.SpecialType: SpecialType.System_Object, OperatorMethod: null } erase)
                boxed = erase.Operand;
            if (!boxed.ConstantValue.HasValue) throw new Unproved(raw, "ORMPC004", "The erased SQL literal needs a known structural value.");
            value = StructuralDocumentConstructor.WithType(type, new ErasedLiteral(boxed.ConstantValue.Value), call);
        }
        else
        {
            if (!ReferenceEquals(CapturedCall, call)) throw new Unproved(call, "ORMPC004", "The scalar capture belongs to an unproved query region.");
            CapturedSlots = [new StructuralInputSlot(0, raw, type, StructuralInputType.DeclaredType) { ConvertedCarrier = carrier }];
            value = StructuralArrayModel.RecoverField(new SqlFieldOperand(SqlSemanticBuilder.Parameter(new SlotId(1), type), ParameterValues.Empty, type), type, call);
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }

    private static IArgumentOperation? FrozenDeclaration(IOperation source, IMethodSymbol readOnlyMethod)
    {
        if (source is ILocalReferenceOperation local && NameInspectionLiteral.UnchangedLocalInitializer(local, readOnlyMethod) is { } initializer)
            return FrozenDeclaration(initializer, readOnlyMethod);
        if (source is IInvocationOperation factory && factory.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ==
            "M:Korda.Orm.ParameterCapture.Capture``1(Korda.Orm.SqlType{``0},``0)" &&
            factory.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Contracts")
            return factory.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        return null;
    }

    private sealed record ErasedLiteral(object? Value) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Sql.LiteralAs(Value, type);
    }
}
