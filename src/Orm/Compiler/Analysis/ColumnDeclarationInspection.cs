using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object ColumnDeclaration(IInvocationOperation call, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        object? result;
        if (call.TargetMethod.ContainingType.Name == nameof(Sql))
        {
            var name = Name(args[0], matcher, bindings) ?? throw new UnprovenOperand();
            if (args[1].SemanticModel is not { } model) throw new UnprovenOperand();
            if (ScalarExpressionPlanner.KnownDescriptor(model, args[1], nameof(SqlTypes.Int32)))
                result = args.Length == 2 ? Sql.Column(name, SqlTypes.Int32) : Sql.Column(name, SqlTypes.Int32, IntField(args[2]) ?? throw new UnprovenOperand());
            else if (args.Length == 2 && ScalarExpressionPlanner.KnownDescriptor(model, args[1], nameof(SqlTypes.Text)))
                result = Sql.Column(name, SqlTypes.Text);
            else if (args.Length == 2 && ScalarExpressionPlanner.KnownDescriptor(model, args[1], nameof(SqlTypes.NullableInt32)))
                result = Sql.Column(name, SqlTypes.NullableInt32);
            else throw new UnprovenOperand();
        }
        else
        {
            var column = Declaration(args[0], matcher, bindings) as SqlColumnDefinition ?? throw new UnprovenOperand();
            bool Option() => args[1].ConstantValue is { HasValue: true, Value: bool flag } ? flag : throw new UnprovenOperand();
            T? EnumOption<T>() where T : struct, Enum
            {
                var operand = args[1];
                if (operand is IConversionOperation { OperatorMethod: null } conversion) operand = conversion.Operand;
                return operand.ConstantValue switch
                {
                    { HasValue: true, Value: null } => null,
                    { HasValue: true, Value: int value } => (T)Enum.ToObject(typeof(T), value),
                    _ => throw new UnprovenOperand()
                };
            }
            SqlProfile Profile(int index) => args[index] is IInvocationOperation { SemanticModel: { } model } factory &&
                SessionProfileFacts.ExactFactoryProfile(factory, model, default) is { } profile ? profile : throw new UnprovenOperand();
            T? Named<T>() where T : class => args[1].ConstantValue is { HasValue: true, Value: null } ? null :
                Declaration(args[1], matcher, bindings) as T ?? throw new UnprovenOperand();
            result = call.TargetMethod.Name switch
            {
                nameof(ColumnDataTypeModel.GetDefaultValue) => column.GetDefaultValue(),
                nameof(ColumnDataTypeModel.Defaulted) => column.Defaulted(),
                nameof(ColumnDataTypeModel.WithDefaultValue) => column.WithDefaultValue(IntField(args[1])),
                nameof(ColumnDataTypeModel.GetGeneratedAlwaysAs) => column.GetGeneratedAlwaysAs(),
                nameof(ColumnDataTypeModel.Computed) => column.Computed(),
                nameof(ColumnDataTypeModel.ComputedOnServer) => args.Length == 1 ? column.ComputedOnServer() : column.ComputedOnServer(Profile(1)),
                nameof(ColumnDataTypeModel.WithGeneratedAlwaysAs) => column.WithGeneratedAlwaysAs(IntField(args[1])),
                nameof(ColumnDataTypeModel.GetGenerationOption) => column.GetGenerationOption(),
                nameof(ColumnDataTypeModel.WithGenerationOption) => column.WithGenerationOption(EnumOption<SqlGenerationOption>()),
                nameof(ColumnDataTypeModel.Stored) => column.Stored(),
                nameof(ColumnDataTypeModel.Virtual) => column.Virtual(),
                nameof(ColumnDataTypeModel.GetIdentityMode) => column.GetIdentityMode(),
                nameof(ColumnDataTypeModel.Identity) => args.Length == 1 ? column.Identity() : column.Identity(Option()),
                nameof(ColumnDataTypeModel.WithIdentityMode) => column.WithIdentityMode(EnumOption<SqlIdentityMode>()),
                nameof(ColumnDataTypeModel.AutoIncrement) => column.AutoIncrement(),
                nameof(DdlOperations.GeneratedAlwaysAsIdentity) => column.GeneratedAlwaysAsIdentity(),
                nameof(DdlOperations.GeneratedByDefaultAsIdentity) => column.GeneratedByDefaultAsIdentity(),
                nameof(ColumnDataTypeModel.GetCharacterSet) => column.GetCharacterSet(),
                nameof(ColumnDataTypeModel.WithCharacterSet) => column.WithCharacterSet(Named<SqlCharacterSet>()),
                nameof(ColumnDataTypeModel.GetCollation) => column.GetCollation(),
                nameof(ColumnDataTypeModel.WithCollation) => column.WithCollation(Named<Collation>()),
                nameof(ColumnGeneration.WithGenerationLocation) => column.WithGenerationLocation(EnumOption<SqlGenerationLocation>()),
                nameof(ColumnGeneration.GetGenerationLocation) => column.GetGenerationLocation(),
                nameof(ColumnGeneration.ComputedOnClient) => args.Length == 1 ? column.ComputedOnClient() : column.ComputedOnClient(Profile(1)),
                nameof(ColumnGeneration.ComputedOnClientStored) => args.Length == 1 ? column.ComputedOnClientStored() : column.ComputedOnClientStored(Profile(1)),
                nameof(ColumnGeneration.ComputedOnClientStoredOn) when EnumOption<SqlGeneratorStatement>() is { } statement => args.Length == 2
                    ? column.ComputedOnClientStoredOn(statement) : column.ComputedOnClientStoredOn(statement, Profile(2)),
                nameof(ColumnGeneration.ComputedOnClientVirtual) => args.Length == 1 ? column.ComputedOnClientVirtual() : column.ComputedOnClientVirtual(Profile(1)),
                nameof(ColumnGeneration.Hidden) => args.Length == 1 ? column.Hidden() : column.Hidden(Option()),
                nameof(ColumnGeneration.Redacted) => args.Length == 1 ? column.Redacted() : column.Redacted(Option()),
                nameof(ColumnGeneration.ReadOnly) => args.Length == 1 ? column.ReadOnly() : column.ReadOnly(Option()),
                nameof(ColumnGeneration.ReadOnlyInternal) => args.Length == 1 ? column.ReadOnlyInternal() : column.ReadOnlyInternal(Profile(1)),
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;

        Field<int>? IntField(IOperation field)
        {
            if (field.ConstantValue is { HasValue: true, Value: null }) return null;
            if (field is not IInvocationOperation atom || matcher.Match(atom.TargetMethod).Binding is not { OperationId: "atom.a02.literal" } literal ||
                atom.Arguments is not [{ Parameter.Type.SpecialType: SpecialType.System_Int32, Value.ConstantValue: { HasValue: true, Value: int value } }])
                throw new UnprovenOperand();
            bindings.Add(literal);
            return Sql.Literal(value);
        }
    }
}
