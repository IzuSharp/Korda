using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadCase(IOperation input, out object? value)
    {
        value = null;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding) return false;
        var method = call.TargetMethod;
        string name = method.Name;
        var rule = binding.ResultRuleId;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != "Korda.Orm." + method.ContainingType.MetadataName + "." + name) return false;
        if (binding.OperationId == "atom.a07.coalesce" && rule == "scalar.field-list" &&
            StructuralCase.ConditionalCarrier(call.Type) is { } carrier)
        {
            var fields = new List<IField>();
            foreach (var argument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
            {
                var parameter = argument.Parameter!;
                if (parameter.Type is IArrayTypeSymbol array)
                {
                    var rest = Elements(argument.Value) ?? throw StructuralCase.Unknown(argument.Value);
                    foreach (var element in rest)
                        fields.Add(Read(element, array.ElementType) as IField ?? throw StructuralCase.Unknown(element));
                }
                else fields.Add(Read(argument.Value, parameter.Type) as IField ?? throw StructuralCase.Unknown(argument.Value));
            }
            value = StructuralDocumentConstructor.WithType(carrier.Descriptor, new CoalescedFields(fields, call), call);
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (binding.OperationId == "atom.a07.iif" && call.Arguments.Length == 3 &&
            method.Parameters[1].Type.Name == nameof(Field<int>) && method.Parameters[2].Type.Name == nameof(Field<int>))
        {
            var ordered = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            if (Read(ordered[0].Value, ordered[0].Parameter!.Type) is not Condition predicate ||
                Read(ordered[1].Value, ordered[1].Parameter!.Type) is not IField yes ||
                Read(ordered[2].Value, ordered[2].Parameter!.Type) is not IField no)
                throw StructuralCase.Unknown(call);
            value = StructuralFieldDispatch.Visit(yes, new ConditionalFields(predicate, no, call), call);
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (rule == "conditional.captured" && ReferenceEquals(call, CapturedCall))
        {
            value = CaptureCase(call, binding);
            return true;
        }
        bool documentFallback = binding.OperationId == "atom.a07.coalesce" && rule == "scalar.required-fallback" &&
            DocumentScalar.Field(call.Type) is not null;
        if (!documentFallback && rule is not ("case.staged" or "conditional.closed-model" or "conditional.parameter" or "conditional.mixed")) return false;
        if (rule is "conditional.parameter" or "conditional.mixed" && windowHandles is null) return false;
        var args = new object?[method.Parameters.Length];
        var receiver = call.Instance is { } original ? Read(original, original.Type!) : null;
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T } collection)
                args[parameter.Ordinal] = collection.TypeArguments[0] is INamedTypeSymbol { Name: "KeyValuePair" }
                    ? ReadCasePairs(argument.Value) : CollectionElements(argument.Value);
            else if (parameter.Type is IArrayTypeSymbol { ElementType: INamedTypeSymbol { IsTupleType: true } })
                args[parameter.Ordinal] = ReadCasePairs(argument.Value);
            else args[parameter.Ordinal] = ReadOperatorOperand(argument.Value, parameter.Type);
        }
        if (method.ContainingType.Name == nameof(CaseModel) && args[0] is IField body)
            value = StructuralFieldDispatch.Visit(body, new StructuralCase.BranchModel(name, args.ElementAtOrDefault(1), input), input);
        else if (method.ContainingType.Name == nameof(FieldOperations) && args is [IField first, IField second])
            value = StructuralCase.NullFunction(name, first, second, input);
        else if (method.ContainingType.Name == nameof(CaseOperations) && args[0] is StructuralCase.IStage stage)
            value = stage.Advance(name, args[1..], input);
        else if (method.ContainingType.Name == "CaseValueStep" && receiver is IField operand && args is [StructuralCase.Pairs fields] &&
            name == nameof(CaseValueStep<int>.MapFields) && fields.Items.FirstOrDefault().Second is IField result)
            value = StructuralCase.FirstMap(operand, fields, result.TypeDescriptor, input);
        else if (name == nameof(Case.When) && args is [var test, IField firstResult] &&
            (method.ContainingType.Name == nameof(Case) && receiver is Case && test is Condition ||
             method.ContainingType.Name == "CaseValueStep" && receiver is IField && test is IField))
            value = ((StructuralCase.IStage)StructuralCase.Start(firstResult.TypeDescriptor, receiver as IField, input))
                .Advance(name, [test, firstResult], input);
        else value = (method.ContainingType.Name, name, args) switch
        {
            (nameof(Sql), nameof(Sql.Case), []) => Sql.Case(),
            (nameof(Sql), nameof(Sql.Case), [SqlTypeDescriptor type]) => StructuralCase.Start(type, null, input),
            (nameof(Sql), nameof(Sql.Case), [IField field, SqlTypeDescriptor type]) => StructuralCase.Start(type, field, input),
            (nameof(Sql), nameof(Sql.Case) or nameof(Sql.Choose), [IField field]) => field,
            (nameof(Sql), nameof(Sql.When), [Condition predicate, IField field]) =>
                ((StructuralCase.IStage)StructuralCase.Start(field.TypeDescriptor, null, input)).Advance(name, [predicate, field], input),
            (nameof(Sql), nameof(Sql.Decode), [IField field, IField alternative, StructuralCase.Pairs branches]) =>
                StructuralFieldDispatch.Visit(alternative, new StructuralCase.DecodeResult(field, branches, input), input),
            _ => throw StructuralCase.Unknown(input)
        };
        IncludesStructuralQuery |= rule != "case.staged";
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private sealed record CoalescedFields(List<IField> Fields, IOperation At) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Sql.Coalesce(Fields.Select(field => field as Field<T> ?? throw StructuralCase.Unknown(At)).ToArray());
    }

    private sealed record ConditionalFields(Condition Predicate, IField Alternative, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Alternative is Field<T> alternative
            ? Sql.Iif(Predicate, field, alternative) : throw StructuralCase.Unknown(At);
    }

    private StructuralCase.Pairs ReadCasePairs(IOperation value)
    {
        while (value is IConversionOperation { OperatorMethod: null } conversion) value = conversion.Operand;
        var pairs = value switch
        {
            IArrayCreationOperation { Initializer: { } array } => array.ElementValues,
            ICollectionExpressionOperation { ConstructMethod: null } list when list.Elements.All(e => e is not ISpreadOperation) => list.Elements,
            _ => throw StructuralCase.Unknown(value)
        };
        return new([.. pairs.Select(ReadPair)]);
        (object?,object?) ReadPair(IOperation pair)
        {
            if (pair is IConversionOperation { OperatorMethod: null } conversion) pair = conversion.Operand;
            if (pair is ITupleOperation { Elements: [var key, var result] })
                return (ReadOperatorOperand(key, key.Type!), ReadOperatorOperand(result, result.Type!));
            if (pair is IObjectCreationOperation { Type: INamedTypeSymbol type, Arguments.Length: 2, Initializer: null } creation &&
                type.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.KeyValuePair<TKey, TValue>" &&
                type.ContainingAssembly.Identity.IsStrongName && type.ContainingAssembly.Name is "System.Runtime" or "System.Private.CoreLib" or "mscorlib")
            {
                var fields = new object?[2];
                foreach (var arg in creation.Arguments) fields[arg.Parameter!.Ordinal] = ReadOperatorOperand(arg.Value, arg.Parameter.Type);
                return (fields[0], fields[1]);
            }
            throw StructuralCase.Unknown(pair);
        }
    }
}
