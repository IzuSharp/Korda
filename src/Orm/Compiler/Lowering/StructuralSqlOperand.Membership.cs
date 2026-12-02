using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal (ILocalSymbol Handle, SqlTypeDescriptor Element)? DeclaredList { get; init; }
    internal ListParameterShape? MembershipList { get; private set; }

    private bool TryReadMembership(IOperation source, out object? result)
    {
        if (TryReadRecordMembership(source, out result)) return true;
        if (source is IInvocationOperation retained && DeclaredList is { } declaration &&
            matcher.Match(retained.TargetMethod).Binding is { ResultRuleId: "comparison.declared-list" } use &&
            retained.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray() is [var value, { Value: ILocalReferenceOperation handle }] &&
            SymbolEqualityComparer.Default.Equals(handle.Local, declaration.Handle) && Read(value.Value, value.Parameter!.Type) is IField receiver)
        {
            SqlSemanticBuilder.RequireMatch(receiver.TypeDescriptor, declaration.Element, "In.Element");
            var retainedField = SqlFieldOperand.From(receiver);
            result = new Condition(SqlSemanticBuilder.In(retainedField.Node, new SlotId(1), declaration.Element,
                retained.TargetMethod.Name == nameof(FieldOperations.NotIn)), retainedField.Captured);
            recipes.Add(use.ReplayRecipeId!);
            IncludesStructuralQuery = true;
            return true;
        }
        if (source is not IInvocationOperation call || !ReferenceEquals(call, CapturedCall) ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "comparison.fixed-values" or "comparison.fixed-tokens" } binding) return false;
        var inputs = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        var method = call.TargetMethod;
        if (method.TypeArguments is not [var carrier] || inputs is not [var subject, var sequence] ||
            binding.ReplayRecipeId != $"Korda.Orm.Compilation.CompiledSqlValues.{method.Name}" ||
            binding.SemanticRecipeId != $"{method.ContainingType.ToDisplayString()}.{method.Name}" ||
            Read(subject.Value, subject.Parameter!.Type) is not IField field)
            throw ComparisonFailure(call);
        bool frozen = binding.ResultRuleId == "comparison.fixed-tokens";
        var count = frozen ? FrozenArity(sequence.Value) : TryFixedArrayLength(sequence);
        if (!frozen && count is null)
        {
            var input = Unwrap(sequence.Value);
            var spread = (input as ICollectionExpressionOperation)?.Elements.OfType<ISpreadOperation>().FirstOrDefault();
            throw new Unproved(spread?.Operand ?? input, "ORMPC011",
                "Textual membership requires a finite list arity. This source can produce a variable number of SQL placeholders.");
        }
        if (count is null) throw new Unproved(sequence.Value, "ORMPC004", "The SQL membership list needs an initialized sequence of fixed arity.");
        var list = new ListParameterShape(new SlotId(1), field.TypeDescriptor, count.Value);
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        for (int i = 0; i < count; i++) slots.Add(new(i, sequence, field.TypeDescriptor, StructuralInputType.ListElement, i) { ConvertedCarrier = carrier });
        var subjectField = SqlFieldOperand.From(field);
        var condition = SqlSemanticBuilder.In(subjectField.Node, list.Slot, list.ElementType, method.Name == nameof(FieldOperations.NotIn));
        result = new Condition(condition, subjectField.Captured);
        MembershipList = list;
        CapturedSlots = slots.ToImmutable();
        recipes.Add(binding.ReplayRecipeId);
        IncludesStructuralQuery = true;
        return true;
    }

    private static int? FrozenArity(IOperation input)
    {
        static IOperation Operand(IOperation value)
        {
            while (value is IConversionOperation { OperatorMethod: null } conversion) value = conversion.Operand;
            return value;
        }
        input = Operand(input);
        if (input.Type is not INamedTypeSymbol type || type.ContainingAssembly.Name != "System.Collections.Immutable" ||
            type.OriginalDefinition.ToDisplayString() != "System.Collections.Immutable.ImmutableArray<T>") return null;
        // FreezeList rejects a default ImmutableArray before the query can proceed. Only the
        // initialized arm can reach dispatch. The emitted call still evaluates the whole choice.
        if (input is IConditionalOperation { WhenFalse: { } otherwise } choice)
        {
            var yes = Operand(choice.WhenTrue);
            var no = Operand(otherwise);
            if (yes is IDefaultValueOperation) input = no;
            else if (no is IDefaultValueOperation) input = yes;
        }
        return input switch
        {
            ICollectionExpressionOperation list when list.Elements.All(e => e is not ISpreadOperation) => list.Elements.Length,
            IFieldReferenceOperation { Field: { IsStatic: true, Name: "Empty", ContainingType: var owner } } when SymbolEqualityComparer.Default.Equals(type, owner) => 0,
            _ => null
        };
    }
}
