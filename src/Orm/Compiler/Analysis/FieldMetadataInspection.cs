using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static IField MutationOperandField(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        IField result;
        if (call.Instance is { } receiver && Declaration(receiver, matcher, bindings) is MutationField model)
        {
            var descriptor = ClosedDescriptor(args[0], matcher, bindings);
            result = descriptor.ClrType == typeof(int) ? model.AsField(SqlTypes.Define(descriptor, SqlTypes.Int32)) :
                descriptor.ClrType == typeof(int?) ? model.AsField(SqlTypes.Define(descriptor, SqlTypes.NullableInt32)) :
                descriptor.ClrType == typeof(long) ? model.AsField(SqlTypes.Define(descriptor, SqlTypes.Int64)) :
                descriptor.ClrType == typeof(string) ? model.AsField(SqlTypes.Define(descriptor, SqlTypes.Text)) :
                descriptor.ClrType == typeof(bool) ? model.AsField(SqlTypes.Define(descriptor, SqlTypes.Boolean)) : throw new UnprovenOperand();
        }
        else
        {
            var field = ClosedField(args[0], matcher, bindings);
            result = field switch
            {
                Field<int> f => Excluded(f), Field<int?> f => Excluded(f), Field<long> f => Excluded(f),
                Field<bool> f => Excluded(f), Field<string> f => Excluded(f), _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result;

        Field<T> Excluded<T>(Field<T> field) => call.TargetMethod.Name switch
        {
            nameof(Sql.Excluded) => Sql.Excluded(field),
            nameof(MutationModel.GetExcludedField) => field.GetExcludedField(),
            nameof(MutationModel.WithExcludedField) when ClosedField(args[1], matcher, bindings) is Field<T> replacement => field.WithExcludedField(replacement),
            _ => throw new UnprovenOperand()
        };
    }

    private static IField ClosedField(IOperation source, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (source is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true,
                Operand.Type: { } operandType, Type: { } targetType } reference &&
            (reference.IsImplicit || reference.SemanticModel?.Compilation.ClassifyCommonConversion(operandType, targetType)
                is { IsReference: true, IsImplicit: true }))
            source = reference.Operand;
        if (source is IInvocationOperation { Arguments: [var list] } aggregate &&
            aggregate.TargetMethod.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.Sql.MultisetAgg(Korda.Orm.IField[])" &&
            matcher.Match(aggregate.TargetMethod).Binding is { OperationId: "nested.multiset-agg" } multiset)
        {
            var fields = Elements(list.Value, "Korda.Orm.IField").Select(field => ClosedField(field, matcher, bindings)).ToArray();
            var collection = Sql.MultisetAgg(fields);
            bindings.Add(multiset);
            return collection;
        }
        if (source is ILocalReferenceOperation local)
            return RetainedLocal(local, matcher, bindings) as IField ?? throw new UnprovenOperand();
        if (source is IInvocationOperation { TargetMethod.ContainingType.Name: nameof(Table), TargetMethod.Name: nameof(Table.Column) } column)
            return PhysicalColumn(column, matcher, bindings);
        if (source is IPropertyReferenceOperation { Property.GetMethod: { } getter } && matcher.Match(getter).Binding is { OperationId: "order.directed.field" } read)
            return (IField)OrderMetadata(source, read, matcher, bindings);
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding)
            throw new UnprovenOperand();
        if (call.Arguments.IsEmpty && binding.OperationId is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two")
        {
            bindings.Add(binding);
            return binding.OperationId switch
            {
                "atom.a02.zero" => Sql.Zero(),
                "atom.a02.one" => Sql.One(),
                _ => Sql.Two()
            };
        }
        if (binding.ResultRuleId == "atom.typed-field")
        {
            try
            {
                var atom = StructuralSqlOperand.TypedAtomField(call, binding, arg =>
                    arg.Parameter!.Type.Name == "Field" ? ClosedField(arg.Value, matcher, bindings) : ClosedDescriptor(arg.Value, matcher, bindings));
                bindings.Add(binding);
                return atom;
            }
            catch (StructuralSqlOperand.Unproved) { throw new UnprovenOperand(); }
        }
        if (binding.OperationId == "order.key.get-field") return (IField)OrderMetadata(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "mutation.field-operand") return MutationOperandField(call, binding, matcher, bindings);
        if (binding.ResultRuleId is "field.alias" or "metadata.closed-field")
            return InspectField(call, binding, matcher, bindings) as IField ?? throw new UnprovenOperand();
        if (binding.OperationId != "atom.a02.literal") throw new UnprovenOperand();
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var literal = args[0];
        if (literal is IConversionOperation { OperatorMethod: null, Type: INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
                TypeArguments: [var underlyingType] }, Operand: var value } && SymbolEqualityComparer.Default.Equals(value.Type, underlyingType))
            literal = value;
        if (literal.ConstantValue is not { HasValue: true } constant) throw new UnprovenOperand();
        if (binding.DocumentationId == "M:Korda.Orm.Sql.Literal``1(``0,Korda.Orm.SqlType{``0})" && args.Length == 2)
        {
            var descriptor = ClosedDescriptor(args[1], matcher, bindings);
            try
            {
                var typed = StructuralSqlOperand.ClosedTypedLiteral(descriptor, constant.Value, call);
                bindings.Add(binding);
                return typed;
            }
            catch (StructuralSqlOperand.Unproved) { throw new UnprovenOperand(); }
        }
        var carrier = call.TargetMethod.ReturnType is INamedTypeSymbol { TypeArguments: [var fieldType] } ? fieldType : null;
        var nullable = carrier is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var underlying] }
            ? underlying.SpecialType : SpecialType.None;
        IField field = (constant.Value, args.Length) switch
        {
            (int i, 1) when nullable == SpecialType.System_Int32 => Sql.Literal((int?)i),
            (long n, 1) when nullable == SpecialType.System_Int64 => Sql.Literal((long?)n),
            (bool b, 1) when nullable == SpecialType.System_Boolean => Sql.Literal((bool?)b),
            (null, 1) when nullable == SpecialType.System_Int32 => Sql.Literal((int?)null),
            (null, 1) when nullable == SpecialType.System_Int64 => Sql.Literal((long?)null),
            (null, 1) when nullable == SpecialType.System_Boolean => Sql.Literal((bool?)null),
            (int i, 1) => Sql.Literal(i),
            (long n, 1) => Sql.Literal(n),
            (bool b, 1) => Sql.Literal(b),
            (string s, 1) => ScalarValueType.UsesInferredText(binding, call.TargetMethod) ? Sql.Literal<string>(s) : Sql.Literal(s),
            (string s, 2) => Sql.Literal(s, SqlTypes.Define(ClosedDescriptor(args[1], matcher, bindings), SqlTypes.Text)),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return field;
    }

    private static object InspectField(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var method = call.TargetMethod;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        object result;
        if (binding.OperationId == "identifier.no-field")
        {
            bool reference = method.Name == nameof(Sql.NoFieldReference);
            if (method.Arity == 0) result = Sql.NoField();
            else if (args.Length == 0) result = (reference, method.TypeArguments[0].SpecialType) switch
            {
                (false, SpecialType.System_Int32) => Sql.NoField<int>(),
                (true, SpecialType.System_String) => Sql.NoFieldReference<string>(),
                _ => throw new UnprovenOperand()
            };
            else if (method.Parameters[0].Type.Name == "Field")
                result = ClosedField(args[0], matcher, bindings) switch
                {
                    Field<int> value => Sql.NoField(value),
                    Field<int?> value => Sql.NoField(value),
                    Field<string> value => Sql.NoFieldReference(value),
                    _ => throw new UnprovenOperand()
                };
            else
            {
                var declared = ClosedDescriptor(args[0], matcher, bindings);
                result = declared.ClrType == typeof(int) ? Sql.NoField(SqlTypes.Define(declared, SqlTypes.Int32)) :
                    declared.ClrType == typeof(int?) ? Sql.NoField(SqlTypes.Define(declared, SqlTypes.NullableInt32)) :
                    declared.ClrType == typeof(string) ? Sql.NoFieldReference(SqlTypes.Define(declared, SqlTypes.Text)) : throw new UnprovenOperand();
            }
        }
        else
        {
            var field = ClosedField(args[0], matcher, bindings);
            result = field switch
            {
                Field<int> value => Inspect(value),
                Field<int?> value => Inspect(value),
                Field<long> value => Inspect(value),
                Field<bool> value => Inspect(value),
                Field<string> value => Inspect(value),
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result;

        object Inspect<T>(Field<T> field)
        {
            SqlName Identifier(IOperation input) => Name(input, matcher, bindings) ?? throw new UnprovenOperand();
            switch (method.Name)
            {
                case nameof(FieldOperations.As) when method.Parameters[1].Type.Name == nameof(SqlName): return field.As(Identifier(args[1]));
                case nameof(FieldOperations.As) when method.Parameters[1].Type.SpecialType == SpecialType.System_String: return field.As(Text(args[1]));
                case nameof(FieldOperations.As) when method.Parameters[1].Type.Name == "Func":
                    string aliasText = ConstantSelector(args[1]);
                    return field.As(_ => aliasText);
                case nameof(FieldOperations.As) when ClosedField(args[1], matcher, bindings) is Field<int> alias: return field.As(alias);
                case nameof(NamedFieldOperations.GetName): return field.GetName();
                case nameof(NamedFieldOperations.GetAlias): return field.GetAlias();
                case nameof(NamedFieldOperations.GetAliased): return field.GetAliased();
                case nameof(NamedFieldOperations.GetComment): return field.GetComment();
                case nameof(NamedFieldOperations.Comment) when method.Parameters[1].Type.SpecialType == SpecialType.System_String: return field.Comment(Text(args[1]));
                case nameof(NamedFieldOperations.Comment) when Declaration(args[1], matcher, bindings) is SqlComment comment: return field.Comment(comment);
                case nameof(NamedFieldOperations.Field): return field.Field(FromProperty(args[1], matcher, bindings));
                case nameof(FieldOperations.Collate) when field is Field<string> text:
                    if (method.Parameters[1].Type.SpecialType == SpecialType.System_String) return text.Collate(Text(args[1]));
                    if (method.Parameters[1].Type.Name == nameof(SqlName)) return text.Collate(Identifier(args[1]));
                    return Declaration(args[1], matcher, bindings) is Collation coll ? text.Collate(coll) : throw new UnprovenOperand();
                case nameof(NamedFieldOperations.GetCollation) when field is Field<string> text: return text.GetCollation();
                case nameof(NamedFieldOperations.GetCollatedField) when field is Field<string> text: return text.GetCollatedField();
                default: throw new UnprovenOperand();
            }
        }
    }
}
