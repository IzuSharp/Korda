using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static SqlTypeDescriptor? RoutineDescriptor(IPropertyReferenceOperation member, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings, out string? diagnostic)
    {
        diagnostic = null;
        try { return RoutineMember(member, binding, matcher, bindings) as SqlTypeDescriptor; }
        catch (UnprovenOperand) { diagnostic = "ORMPC004"; return null; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { diagnostic = "ORMPC008"; return null; }
    }

    private static object? RoutineMember(IOperation source, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        object? result;
        if (source is IInvocationOperation call && call.TargetMethod.ContainingType.Name == nameof(Sql))
        {
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            var name = args[0].Value.Type?.SpecialType == SpecialType.System_String
                ? Sql.Name(Text(args[0].Value)) : Name(args[0].Value, matcher, bindings) ?? throw new UnprovenOperand();
            var type = TypeInspectionLiteral.Descriptor(args[1].Value, matcher, bindings, out _) ?? throw new UnprovenOperand();
            var mode = call.TargetMethod.Name switch
            {
                nameof(Sql.In) => RoutineParameterMode.Input,
                nameof(Sql.InOut) => RoutineParameterMode.InputOutput,
                nameof(Sql.Out) => RoutineParameterMode.Output,
                _ => throw new UnprovenOperand()
            };
            result = new RoutineParameterMetadata(name, type, mode, false, false);
        }
        else if (source is IPropertyReferenceOperation { Instance: { } target } property)
        {
            var owner = Declaration(target, matcher, bindings);
            result = (owner, property.Property.Name) switch
            {
                (RoutineParameterMetadata p, nameof(RoutineParameter<int>.Metadata)) => p,
                (RoutineParameterMetadata p, nameof(p.Name)) => p.Name,
                (RoutineParameterMetadata p, nameof(p.Type)) => p.Type,
                (RoutineParameterMetadata p, nameof(p.Mode)) => p.Mode,
                (RoutineParameterMetadata p, nameof(p.IsDefaulted)) => p.IsDefaulted,
                (RoutineParameterMetadata p, nameof(p.IsUnnamed)) => p.IsUnnamed,
                (RoutineMetadata r, nameof(r.Parameters)) => r.Parameters,
                (RoutineMetadata r, nameof(r.InParameters)) => r.InParameters,
                (RoutineMetadata r, nameof(r.OutParameters)) => r.OutParameters,
                (RoutineMetadata r, nameof(r.ReturnParameter)) => r.ReturnParameter,
                _ => throw new UnprovenOperand()
            };
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result;
    }

    private static string? RoutineTypeId(IOperation source, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (source is not IPropertyReferenceOperation { Property.Name: nameof(SqlTypeId.Value), Instance:
            IPropertyReferenceOperation { Property.Name: nameof(SqlTypeDescriptor.Id), Instance:
                IPropertyReferenceOperation { Property.GetMethod: { } getter, Property.Name: nameof(RoutineParameterMetadata.Type) } operand } identifier,
            SemanticModel: { } model } property || property.Property.ContainingAssembly.Name != "Korda.Orm.Contracts" ||
            !SymbolEqualityComparer.Default.Equals(property.Property.ContainingType, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlTypeId")) ||
            !SymbolEqualityComparer.Default.Equals(identifier.Property.ContainingType, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlTypeDescriptor")) ||
            matcher.Match(getter).Binding is not { ResultRuleId: "metadata.routine" } binding) return null;
        return (RoutineMember(operand, binding, matcher, bindings) as SqlTypeDescriptor)?.Id.Value;
    }

    private static object? RoutineConstruction(IObjectCreationOperation source, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var symbol = source.Constructor?.ContainingType;
        if (source.Initializer is not null || symbol?.ContainingAssembly.Name != "Korda.Orm.Language" || source.SemanticModel is not { } model) return null;
        var args = source.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        if (SymbolEqualityComparer.Default.Equals(symbol, model.Compilation.GetTypeByMetadataName("Korda.Orm.RoutineMetadata")) && args.Length == 4)
        {
            var parameters = ClosedArray(args[0]).Select(item => Declaration(item, matcher, bindings) as RoutineParameterMetadata ??
                throw new UnprovenOperand()).ToImmutableArray();
            var inputs = ClosedArray(args[1]).Select(Integer).ToImmutableArray();
            var outputs = ClosedArray(args[2]).Select(Integer).ToImmutableArray();
            int? returns = args[3].ConstantValue is { HasValue: true, Value: null } ? null : Integer(args[3]);
            return new RoutineMetadata(parameters, inputs, outputs, returns);
        }
        if (SymbolEqualityComparer.Default.Equals(symbol, model.Compilation.GetTypeByMetadataName("Korda.Orm.RoutineParameterMetadata")) && args.Length == 5)
        {
            SqlName? name = args[0].ConstantValue is { HasValue: true, Value: null } ? null : Name(args[0], matcher, bindings) ?? throw new UnprovenOperand();
            if (args[1] is not IPropertyReferenceOperation { Property.Name: nameof(SqlType<int>.Descriptor), Instance: { } typed } property ||
                property.Property.ContainingAssembly.Name != "Korda.Orm.Contracts" ||
                !SymbolEqualityComparer.Default.Equals(property.Property.ContainingType.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlType`1")) ||
                TypeInspectionLiteral.Descriptor(typed, matcher, bindings, out _) is not { } descriptor ||
                args[3].ConstantValue is not { HasValue: true, Value: bool defaulted } || args[4].ConstantValue is not { HasValue: true, Value: bool unnamed })
                throw new UnprovenOperand();
            return new RoutineParameterMetadata(name, descriptor, (RoutineParameterMode)Integer(args[2]), defaulted, unnamed);
        }
        return null;

        static int Integer(IOperation input)
        {
            if (input is IConversionOperation { OperatorMethod: null, Conversion.IsNullable: true } conversion) input = conversion.Operand;
            return input.ConstantValue is { HasValue: true, Value: int value } ? value : throw new UnprovenOperand();
        }

        static ImmutableArray<IOperation> ClosedArray(IOperation input)
        {
            if (input is IConversionOperation { OperatorMethod: null } conversion) input = conversion.Operand;
            if (input is not ICollectionExpressionOperation collection || collection.Elements.Any(element => element is ISpreadOperation))
                throw new UnprovenOperand();
            return collection.Elements;
        }
    }
}
