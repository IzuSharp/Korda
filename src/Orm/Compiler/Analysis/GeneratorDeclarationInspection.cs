using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object? GeneratorConstruction(IObjectCreationOperation source, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (source.Initializer is not null || source.Constructor?.ContainingType is not
            { ContainingAssembly.Name: "Korda.Orm.Language", TypeArguments: [{ SpecialType: SpecialType.System_Int32 }] } owner ||
            source.SemanticModel is not { } model) return null;
        var args = source.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        if (SymbolEqualityComparer.Default.Equals(owner.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlGeneratorContext`1")))
        {
            var instant = args[0] switch
            {
                IDefaultValueOperation => default(DateTimeOffset),
                IFieldReferenceOperation { Field: { Name: nameof(DateTimeOffset.UnixEpoch), IsStatic: true } epoch }
                    when SymbolEqualityComparer.Default.Equals(epoch.ContainingType, model.Compilation.GetTypeByMetadataName("System.DateTimeOffset")) => DateTimeOffset.UnixEpoch,
                _ => throw new UnprovenOperand()
            };
            TableLike? table = Null(args[2]) ? null : Declaration(args[2], matcher, bindings) as TableLike ?? throw new UnprovenOperand();
            Field<int>? field = Null(args[3]) ? null : ClosedField(args[3], matcher, bindings) as Field<int> ?? throw new UnprovenOperand();
            SqlProfile? profile = Null(args[4]) ? null : args[4] is IInvocationOperation factory ?
                SessionProfileFacts.ExactFactoryProfile(factory, model, default) ?? throw new UnprovenOperand() : throw new UnprovenOperand();
            return new SqlGeneratorContext<int>(instant, Statement(args[1]), table, field, profile);
        }
        if (!SymbolEqualityComparer.Default.Equals(owner.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlColumnGenerator`1"))) return null;
        if (args[0] is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation { Body.Operations: [IReturnOperation { ReturnedValue: { } body }] } lambda })
            throw new UnprovenOperand();
        if (body is IPropertyReferenceOperation { Instance: IParameterReferenceOperation parameter, Property.GetMethod: { } getter } &&
            SymbolEqualityComparer.Default.Equals(lambda.Symbol.Parameters.Single(), parameter.Parameter) &&
            getter.Name == "get_Field" && matcher.Match(getter).Binding is { ResultRuleId: "metadata.generator" } member)
        {
            bindings.Add(member);
            return new SqlColumnGenerator<int>(context => context.Field!, Statement(args[1]));
        }
        if (body is not IInvocationOperation { Arguments: [{ Parameter.Type.SpecialType: SpecialType.System_Int32, Value.ConstantValue.Value: int }] } constant ||
            matcher.Match(constant.TargetMethod).Binding?.OperationId != "atom.a02.literal" ||
            ClosedField(constant, matcher, bindings) is not Field<int> literal) throw new UnprovenOperand();
        return new SqlColumnGenerator<int>(_ => literal, Statement(args[1]));
    }

    private static object GeneratorMember(IOperation input, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var invocation = input as IInvocationOperation;
        var args = invocation?.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray() ?? [];
        var instance = invocation?.Instance ?? (input as IPropertyReferenceOperation)?.Instance;
        var target = instance is null ? null : Declaration(instance, matcher, bindings);
        string name = invocation?.TargetMethod.Name ?? ((IPropertyReferenceOperation)input).Property.GetMethod!.Name;
        object? result = (name, target) switch
        {
            ("get_Field", SqlGeneratorContext<int> context) => context.Field,
            ("get_Table", SqlGeneratorContext<int> context) => context.Table,
            ("get_Profile", SqlGeneratorContext<int> context) => context.Profile,
            ("get_Statement", SqlGeneratorContext<int> context) => context.Statement,
            ("get_RenderTime", SqlGeneratorContext<int> context) => context.RenderTime,
            (nameof(SqlColumnGenerator<int>.Supports), SqlColumnGenerator<int> generator) => generator.Supports(Statement(args[0])),
            (nameof(SqlColumnGenerator<int>.Generate), SqlColumnGenerator<int> generator) => generator.Generate(Context(args[0])),
            (nameof(ColumnGeneration.GetGeneratedAlwaysAsGenerator), null) when Column(args[0]) is { } column &&
                ClosedDescriptor(args[1], matcher, bindings) == SqlTypes.Int32.Descriptor => column.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32),
            (nameof(ColumnGeneration.WithGeneratedAlwaysAs), null) when Column(args[0]) is { } column &&
                Declaration(args[1], matcher, bindings) is SqlColumnGenerator<int> generator => column.WithGeneratedAlwaysAs(generator, Context(args[2])),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;

        SqlGeneratorContext<int> Context(IOperation source) => Declaration(source, matcher, bindings) as SqlGeneratorContext<int> ?? throw new UnprovenOperand();
        SqlColumnDefinition Column(IOperation source) => Declaration(source, matcher, bindings) as SqlColumnDefinition ?? throw new UnprovenOperand();
    }

    private static bool Null(IOperation input) => input.ConstantValue is { HasValue: true, Value: null };
    private static SqlGeneratorStatement Statement(IOperation input) => input.ConstantValue is { HasValue: true, Value: int value }
        ? (SqlGeneratorStatement)value : throw new UnprovenOperand();

    private static SqlColumnDefinition RetainedRawColumn(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        // Only the read of a separate local is folded. Its original initializer runs and allocates its scalar slot in the caller.
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        if (Declaration(args[0], matcher, bindings) is not SqlColumnDefinition column ||
            args[1].ConstantValue is not { HasValue: true, Value: int value } ||
            ClosedDescriptor(args[2], matcher, bindings) != SqlTypes.Int32.Descriptor) throw new UnprovenOperand();
        var result = call.TargetMethod.Name switch
        {
            nameof(ColumnDataTypeModel.WithDefaultValue) => column.WithDefaultValue(value, SqlTypes.Int32),
            nameof(ColumnDataTypeModel.WithGeneratedAlwaysAs) => column.WithGeneratedAlwaysAs(value, SqlTypes.Int32),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return result;
    }
}
