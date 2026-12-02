using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Lowering;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private interface IDeclaredConverter
    {
        string Id { get; }
        NullConversionPolicy NullPolicy { get; }
        Type From { get; }
        Type To { get; }
        IDeclaredConverter Check(IField field);
        IDeclaredBinding Binding(IField field);
    }

    private interface IDeclaredBinding
    {
        IDeclaredConverter Converter { get; }
        object? Read(object? value);
        IField Bind(object? value);
    }

    private sealed record DeclaredConverter<TStore,T>(StaticConversion<TStore,T> Value) : IDeclaredConverter
    {
        public string Id => Value.Id;
        public NullConversionPolicy NullPolicy => Value.NullPolicy;
        public Type From => Value.GetFromType();
        public Type To => Value.GetToType();
        private static Field<T> Field(IField field) => field as Field<T> ?? throw new UnprovenOperand();
        public IDeclaredConverter Check(IField field) => new DeclaredConverter<TStore,T>(Field(field).GetConverter(Value));
        public IDeclaredBinding Binding(IField field) => new DeclaredBinding<TStore,T>(Field(field).GetBinding(Value));
    }

    private sealed record DeclaredBinding<TStore,T>(SqlFieldBinding<TStore,T> Value) : IDeclaredBinding
    {
        public IDeclaredConverter Converter => new DeclaredConverter<TStore,T>(Value.Conversion);
        public object? Read(object? value) => Value.Read(Input<TStore>(value));
        public IField Bind(object? value) => Value.Bind(Input<T>(value));
        private static TValue Input<TValue>(object? value) => value is TValue exact ? exact :
            value is null && default(TValue) is null ? default! : throw new UnprovenOperand();
    }

    private static object RegisteredBindingMember(IOperation input, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, bool retained = false)
    {
        var call = input as IInvocationOperation;
        var args = call?.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray() ?? [];
        var receiver = call?.Instance ?? (input as IPropertyReferenceOperation)?.Instance;
        string name = call?.TargetMethod.Name ?? ((IPropertyReferenceOperation)input).Property.GetMethod!.Name;
        object? result;
        if (receiver is not null && Declaration(receiver, matcher, bindings) is IDeclaredBinding registered)
            result = name switch
            {
                "get_Conversion" => registered.Converter,
                nameof(SqlFieldBinding<int,int>.Read) when args[0].ConstantValue.HasValue => registered.Read(args[0].ConstantValue.Value),
                nameof(SqlFieldBinding<int,int>.Bind) when retained && args[0].ConstantValue.HasValue => registered.Bind(args[0].ConstantValue.Value),
                _ => throw new UnprovenOperand()
            };
        else if (name is nameof(DataTypeOperations.GetFromType) or nameof(DataTypeOperations.GetToType) &&
            Declaration(args[0], matcher, bindings) is IDeclaredConverter conversion)
            result = name == nameof(DataTypeOperations.GetFromType) ? conversion.From : conversion.To;
        else if (name is nameof(TypedBindings.GetBinding) or nameof(TypedBindings.GetConverter))
        {
            var field = ClosedField(args[0], matcher, bindings);
            bool bind = name == nameof(TypedBindings.GetBinding);
            if (args.Length == 2 && Declaration(args[1], matcher, bindings) is IDeclaredConverter declared)
                result = bind ? declared.Binding(field) : declared.Check(field);
            else if (args.Length == 1) result = field switch
            {
                Field<int> scalar => Identity(scalar), Field<int?> nullable => Identity(nullable),
                Field<string> text => Identity(text), Field<bool> flag => Identity(flag), _ => throw new UnprovenOperand()
            };
            else throw new UnprovenOperand();
            object Identity<T>(Field<T> value) => bind ? new DeclaredBinding<T,T>(value.GetBinding()) : new DeclaredConverter<T,T>(value.GetConverter());
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;
    }

    private static object? ConversionDeclaration(IInvocationOperation source, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (source.TargetMethod is not { Name: nameof(StaticConversion<int,int>.Create), IsStatic: true, ContainingType: { TypeArguments: [var store, var user] } owner } ||
            source.SemanticModel is not { } model || owner.ContainingAssembly.Name != "Korda.Orm.Types" ||
            !SymbolEqualityComparer.Default.Equals(owner.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.StaticConversion`2"))) return null;
        var args = source.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        string id = Text(args[0]);
        var sqlStore = ClosedDescriptor(args[1], matcher, bindings);
        var sqlUser = ClosedDescriptor(args[2], matcher, bindings);
        if (args[5].ConstantValue is not { HasValue: true, Value: int nullPolicy }) throw new UnprovenOperand();
        if (store.SpecialType != SpecialType.System_Int32 || sqlStore != SqlTypes.Int32.Descriptor) throw new UnprovenOperand();
        if (user.SpecialType == SpecialType.System_Int32 && sqlUser == SqlTypes.Int32.Descriptor &&
            StructuralSqlOperand.IsIdentitySnapshot(args[3]) && StructuralSqlOperand.IsIdentitySnapshot(args[4]))
            return new DeclaredConverter<int,int>(StaticConversion<int,int>.Create(id, SqlTypes.Int32, SqlTypes.Int32, n => n, n => n, (NullConversionPolicy)nullPolicy));
        if (user.SpecialType != SpecialType.System_String || sqlUser != SqlTypes.Text.Descriptor) throw new UnprovenOperand();
        var toStore = ConditionalMap<string,int>(args[3]);
        var fromStore = ConditionalMap<int,string>(args[4]);
        return new DeclaredConverter<int,string>(StaticConversion<int,string>.Create(id, SqlTypes.Int32, SqlTypes.Text,
            value => value == toStore.Input ? toStore.Yes : toStore.No,
            value => value == fromStore.Input ? fromStore.Yes : fromStore.No, (NullConversionPolicy)nullPolicy));
    }

    private static (TIn Input, TOut Yes, TOut No) ConditionalMap<TIn,TOut>(IOperation source)
    {
        if (source is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation { Body.Operations:
            [IReturnOperation { ReturnedValue: IConditionalOperation { Condition: IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals,
                LeftOperand: IParameterReferenceOperation parameter, RightOperand: { } comparison } equality,
                WhenTrue: { } yes, WhenFalse: { } no } }] } lambda } ||
            !SymbolEqualityComparer.Default.Equals(parameter.Parameter, lambda.Symbol.Parameters.Single()) ||
            equality.OperatorMethod is { } op && !(op.Name == "op_Equality" && op.ContainingType.SpecialType == SpecialType.System_String) ||
            comparison.ConstantValue is not { HasValue: true, Value: TIn key } || yes.ConstantValue is not { HasValue: true, Value: TOut match } ||
            no.ConstantValue is not { HasValue: true, Value: TOut other }) throw new UnprovenOperand();
        return (key, match, other);
    }
}
