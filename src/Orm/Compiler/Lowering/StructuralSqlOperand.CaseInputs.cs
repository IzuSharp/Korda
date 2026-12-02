using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private object CaptureCase(IInvocationOperation call, MethodBinding binding)
    {
        var ordered = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        var method = call.TargetMethod;
        bool deferredMap = method.ContainingType.Name == "CaseValueStep";
        var stage = deferredMap ? null : method.Name == "MapValues" ? Read(ordered[0].Value, ordered[0].Parameter!.Type) as StructuralCase.IStage : null;
        object result = method.Name switch
        {
            nameof(Sql.Decode) or nameof(Sql.DecodeReference) => Decode(),
            nameof(Sql.Choose) => Choose(),
            nameof(Sql.Field) => Position(),
            "MapValues" => MapValues(),
            _ => throw StructuralCase.Unknown(call)
        };
        CapturedSlots = slots.ToImmutable();
        recipes.Add(binding.ReplayRecipeId!);
        IncludesStructuralQuery = true;
        return result;

        IField Freeze(IArgumentOperation arg, SqlTypeDescriptor type, ITypeSymbol carrier,
            int? at = null, string? member = null)
        {
            if (ScalarValueType.Find(carrier) is not { } scalar || type != scalar.Descriptor && type != scalar.InferredDescriptor)
                throw StructuralCase.Unknown(arg);
            int ordinal = slots.Count;
            var node = SqlSemanticBuilder.Parameter(new SlotId(ordinal + 1), type);
            slots.Add(new(ordinal, arg, type, StructuralInputType.Conditional, at) { ConvertedCarrier = carrier, PairMember = member });
            return StructuralArrayModel.RecoverField(new SqlFieldOperand(node, ParameterValues.Empty, type), type, arg);
        }

        SqlTypeDescriptor Default(ITypeSymbol type) => ScalarValueType.Find(type)?.InferredDescriptor ?? throw StructuralCase.Unknown(call);
        SqlTypeDescriptor Declaration(IArgumentOperation arg) => Read(arg.Value, arg.Parameter!.Type) as SqlTypeDescriptor ?? throw StructuralCase.Unknown(arg);

        object Decode()
        {
            var valueType = method.TypeArguments[0];
            var resultType = method.TypeArguments[1];
            bool typed = ordered.Length == 5;
            bool receiver = method.ContainingType.Name == nameof(FieldOperations);
            var value = receiver ? ReadOperatorOperand(ordered[0].Value, ordered[0].Parameter!.Type) as IField ?? throw StructuralCase.Unknown(call) :
                Freeze(ordered[0], typed ? Declaration(ordered[1]) : Default(valueType), valueType);
            if (typed)
            {
                var fallback = Freeze(ordered[2], Declaration(ordered[3]), resultType);
                var parts = Elements(ordered[4]);
                var branches = new StructuralCase.Pairs([.. parts.Select((_, i) => ((object?)Freeze(ordered[4], value.TypeDescriptor, valueType, i, "Item1"),
                    (object?)Freeze(ordered[4], fallback.TypeDescriptor, resultType, i, "Item2")))]);
                return StructuralFieldDispatch.Visit(fallback, new StructuralCase.DecodeResult(value, branches, call), call)!;
            }
            var search = Freeze(ordered[1], value.TypeDescriptor, valueType);
            var field = Freeze(ordered[2], Default(resultType), resultType);
            IField[]? more = null;
            if (ordered.Length == 4)
            {
                var elements = Elements(ordered[3]);
                more = new IField[elements.Length];
                for (int i = 0; i < elements.Length; i++)
                {
                    bool key = i % 2 == 0 && i + 1 < elements.Length;
                    var carrier = key ? valueType : resultType;
                    var element = elements[i];
                    if (element is IConversionOperation { OperatorMethod: null } cast) element = cast.Operand;
                    if (!SymbolEqualityComparer.Default.Equals(element.Type, carrier) &&
                        !(element.ConstantValue is { HasValue: true, Value: null } && (carrier.IsReferenceType ||
                            carrier.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T))) throw StructuralCase.Unknown(element);
                    more[i] = Freeze(ordered[3], key ? value.TypeDescriptor : field.TypeDescriptor, carrier, i);
                }
            }
            return StructuralFieldDispatch.Visit(value, new StructuralCase.RawDecode(search, field, more, call), call)!;
        }

        object Position()
        {
            var needle = ReadOperatorOperand(ordered[0].Value, ordered[0].Parameter!.Type) as IField ?? throw StructuralCase.Unknown(call);
            var values = Elements(ordered[1]).Select((_, i) => Freeze(ordered[1], needle.TypeDescriptor, method.TypeArguments[0], i)).ToArray();
            return StructuralFieldDispatch.Visit(needle, new FindFieldPosition(values, call), call)!;
        }

        object Choose()
        {
            var carrier = method.TypeArguments[0];
            var descriptor = Declaration(ordered[1]);
            var resultType = Declaration(ordered[2]);
            var index = ordered[0].Parameter!.Type.SpecialType == SpecialType.System_Int32
                ? (Field<int>)Freeze(ordered[0], SqlTypes.Int32.Descriptor, ordered[0].Parameter!.Type)
                : Read(ordered[0].Value, ordered[0].Parameter!.Type) as Field<int> ?? throw StructuralCase.Unknown(ordered[0]);
            var elements = Elements(ordered[3]);
            // With no choices the ordinary query discards the captured index entirely.
            // An index capture without any SQL occurrence needs a separate layout.
            if (elements.IsEmpty && slots.Count != 0) throw StructuralCase.Unknown(ordered[3]);
            var choices = elements.Select((_, i) => Freeze(ordered[3], descriptor, carrier, i)).ToArray();
            return StructuralDocumentConstructor.WithType(descriptor, new StructuralCase.Choices(index, choices, resultType, call), call);
        }

        object MapValues()
        {
            var array = ordered[deferredMap ? 0 : 1];
            var pairs = Elements(array);
            var keyType = deferredMap ? method.ContainingType.TypeArguments[0] : method.TypeArguments[0];
            var resultType = method.TypeArguments[^1];
            var operand = deferredMap && call.Instance is { } original ? Read(original, original.Type!) as IField : null;
            var key = stage?.OperandType ?? operand?.TypeDescriptor ?? throw StructuralCase.Unknown(call);
            var field = stage?.ResultType ?? Declaration(ordered[1]);
            if (pairs.IsEmpty && deferredMap) throw StructuralCase.Unknown(array);
            var fields = new StructuralCase.Pairs([.. pairs.Select((_, i) => ((object?)Freeze(array, key, keyType, i, "Key"),
                (object?)Freeze(array, field, resultType, i, "Value")))]);
            return stage?.Advance("MapFields", [fields], call) ?? StructuralCase.FirstMap(operand!, fields, field, call);
        }

        static ImmutableArray<IOperation> Elements(IArgumentOperation argument)
        {
            var source = argument.Value;
            while (source is IConversionOperation { OperatorMethod: null } conversion) source = conversion.Operand;
            return source switch
            {
                IArrayCreationOperation { Type: IArrayTypeSymbol { Rank: 1 }, Initializer: { } list } => list.ElementValues,
                ICollectionExpressionOperation { ConstructMethod: null } collection when collection.Elements.All(e => e is not ISpreadOperation) => collection.Elements,
                _ => throw StructuralCase.Unknown(argument.Value)
            };
        }
    }
}
