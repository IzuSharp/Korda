using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadText(IOperation input, out object? result)
    {
        result = null;
        if (input is IPropertyReferenceOperation { Instance: IInvocationOperation getter } property &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            property.Property.ContainingAssembly.Name == "System.Collections.Immutable" &&
            matcher.Match(getter.TargetMethod).Binding?.ReplayRecipeId is
                "Korda.Orm.ScalarModelOperations.GetConcatWsValues" or "Korda.Orm.AggregateModel.GetAggregateFields" &&
            Read(getter, getter.Type!) is ImmutableArray<SqlFieldOperand> members)
        {
            result = (property.Property.Name, property.Arguments) switch
            {
                ("Length", []) => members.Length,
                (_, [{ Value.ConstantValue.Value: int i }]) when property.Property.IsIndexer =>
                    (uint)i < (uint)members.Length ? members[i] : throw new Unproved(property, "ORMPC008", new IndexOutOfRangeException().Message),
                _ => throw UnknownText(input)
            };
            return true;
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding) return false;
        var method = call.TargetMethod;
        var owner = method.ContainingType.Name;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{owner}.{method.Name}") return false;
        if (call.Arguments is [var inputText] && binding.DocumentationId is
            "M:Korda.Orm.Sql.CharLength(Korda.Orm.Field{System.String})" or
            "M:Korda.Orm.Sql.UpperNullable(Korda.Orm.Field{System.String})" or
            "M:Korda.Orm.Sql.LowerNullable(Korda.Orm.Field{System.String})")
        {
            var text = Read(inputText.Value, inputText.Parameter!.Type) as Field<string?> ?? throw UnknownText(inputText.Value);
            result = method.Name switch
            {
                nameof(Sql.UpperNullable) => Sql.UpperNullable(text),
                nameof(Sql.LowerNullable) => Sql.LowerNullable(text),
                _ => Sql.CharLength(text!)
            };
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (binding.OperationId == "atom.a07.coalesce" && binding.ResultRuleId == "scalar.field-list" &&
            method.TypeArguments is [{ SpecialType: SpecialType.System_String }])
        {
            var argsByPosition = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
            {
                var parameter = argument.Parameter!;
                argsByPosition[parameter.Ordinal] = parameter.Type is IArrayTypeSymbol
                    ? ReadTextFields(argument.Value) : Read(argument.Value, parameter.Type);
            }
            result = (owner, argsByPosition) switch
            {
                (nameof(Sql), [Field<string?>[] fields]) => Sql.Coalesce(fields),
                (nameof(Sql), [Field<string?> first, Field<string?> second, Field<string?>[] rest]) => Sql.Coalesce(first, second, rest),
                (nameof(FieldOperations), [Field<string?> first, Field<string?> second, Field<string?>[] rest]) => first.Coalesce(second, rest),
                _ => throw UnknownText(input)
            };
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (TryCaptureText(call, binding, out result)) return true;
        bool patternProducer = owner == nameof(PatternPredicates) && method.Parameters.Length == 2 &&
            method.Name is nameof(PatternPredicates.Like) or nameof(PatternPredicates.NotLike) or
                nameof(PatternPredicates.LikeIgnoreCase) or nameof(PatternPredicates.NotLikeIgnoreCase) or
                nameof(PatternPredicates.SimilarTo) or nameof(PatternPredicates.NotSimilarTo) &&
            method.Parameters[1].Type is INamedTypeSymbol { Name: nameof(Field<int>) or "QuantifiedQuery" };
        bool patternOperand = owner == nameof(PatternModel) && method.Name is
            nameof(PatternModel.GetPattern) or nameof(PatternModel.GetPatternValue) or
            nameof(PatternModel.WithPattern) or nameof(PatternModel.WithPatternValue) or nameof(PatternModel.WithPatternEscape);
        bool escaped = owner == nameof(PatternPredicates) && binding.OperationId == "atom.a06.escape";
        bool textCast = binding.DocumentationId == "M:Korda.Orm.FieldOperations.Cast``2(Korda.Orm.Field{``0},Korda.Orm.SqlType{``1})" &&
            method.TypeArguments is [_, { SpecialType: SpecialType.System_String }] && call.SemanticModel is { } model &&
            call.Arguments.Any(a => a.Parameter!.Ordinal == 1 &&
                (ScalarExpressionPlanner.KnownDescriptor(model, a.Value, nameof(SqlTypes.Text)) ||
                 ScalarExpressionPlanner.KnownDescriptor(model, a.Value, nameof(SqlTypes.NullableText))));
        if (!textCast && !escaped && !patternProducer && !patternOperand && binding.ResultRuleId != "text.closed-model" &&
            !(binding.ResultRuleId == "text.parameter" && windowHandles is not null)) return false;
        var args = new object?[method.Parameters.Length];
        foreach (var arg in call.Arguments)
        {
            var formal = arg.Parameter!;
            args[formal.Ordinal] = formal.Type switch
            {
                INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IReadOnlyCollection_T } or IArrayTypeSymbol
                    when formal.Type is not IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Byte } =>
                        ReadTextFields(arg.Value),
                { SpecialType: SpecialType.System_Char } when arg.Value.ConstantValue.Value is char c => c,
                INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
                    TypeArguments: [{ SpecialType: SpecialType.System_Char }] } when arg.Value is
                    IConversionOperation { OperatorMethod: null, Operand.ConstantValue.Value: char c } => c,
                _ => ReadOperatorOperand(arg.Value, formal.Type)
            };
        }
        result = (owner, method.Name, args) switch
        {
            (nameof(FieldOperations), nameof(FieldOperations.Cast), [IField field, SqlTypeDescriptor target])
                when textCast && (target == SqlTypes.Text.Descriptor || target == SqlTypes.NullableText.Descriptor) =>
                    StructuralFieldDispatch.Visit(field, new CastText(target == SqlTypes.NullableText.Descriptor), call),
            (nameof(Sql), nameof(Sql.Concat), []) => Sql.Concat(),
            (nameof(Sql), nameof(Sql.Concat), [Field<string?>[] fields]) => Sql.Concat(fields),
            (nameof(Sql), nameof(Sql.Concat), [Field<string?> first, Field<string?>[] rest]) => Sql.Concat(first, rest),
            (nameof(Sql), nameof(Sql.ConcatWs), [Field<string?> separator, Field<string?>[] fields]) =>
                method.Parameters[1].Type is IArrayTypeSymbol ? Sql.ConcatWs(separator, fields) : Sql.ConcatWs(separator, (IReadOnlyCollection<Field<string?>>)fields),
            (nameof(ScalarModelOperations), nameof(ScalarModelOperations.GetConcatWsValues), [Field<string?> field]) => field.GetConcatWsValues(),
            (nameof(ScalarModelOperations), nameof(ScalarModelOperations.GetConcatWsSeparator), [Field<string?> field]) => field.GetConcatWsSeparator(),
            (nameof(ScalarModelOperations), nameof(ScalarModelOperations.WithConcatWsValues), [Field<string?> field, Field<string?>[] values]) => field.WithConcatWsValues(values),
            (nameof(ScalarModelOperations), nameof(ScalarModelOperations.WithConcatWsSeparator), [Field<string?> field, IField separator]) =>
                StructuralFieldDispatch.Visit(separator, new ReplaceSeparator(field), call),
            (nameof(TextFields), nameof(TextFields.Lower), [Field<string> field]) => field!.Lower(),
            (nameof(TextFields), nameof(TextFields.Upper), [Field<string> field]) => field!.Upper(),
            (nameof(TextFields), nameof(TextFields.Length), [Field<string> field]) => field!.Length(),
            (nameof(TextFields), nameof(TextFields.LowerNullable), [Field<string?> field]) => field.LowerNullable(),
            (nameof(TextFields), nameof(TextFields.UpperNullable), [Field<string?> field]) => field.UpperNullable(),
            (nameof(TextFields), nameof(TextFields.LengthNullable), [Field<string?> field]) => field.LengthNullable(),
            (nameof(TextFields), nameof(TextFields.Concat), [Field<string> field, Field<string> arg]) => field!.Concat(arg!),
            (nameof(TextFields), nameof(TextFields.ConcatNullable), [Field<string?> field, Field<string?> arg]) => field.ConcatNullable(arg!),
            (nameof(TextFields), nameof(TextFields.Like), [Field<string> field, Field<string> pattern, char escape]) => field!.Like(pattern!, escape),
            (nameof(TextFields), nameof(TextFields.NotLike), [Field<string> field, Field<string> pattern, char escape]) => field!.NotLike(pattern!, escape),
            (nameof(TextFields), nameof(TextFields.LikeNullable), [Field<string?> field, Field<string?> pattern, char escape]) => field.LikeNullable(pattern!, escape),
            (nameof(TextFields), nameof(TextFields.NotLikeNullable), [Field<string?> field, Field<string?> pattern, char escape]) => field.NotLikeNullable(pattern!, escape),
            (nameof(PatternPredicates), nameof(PatternPredicates.BinaryLike), [Field<byte[]> field, Field<byte[]> pattern]) => field.BinaryLike(pattern),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotBinaryLike), [Field<byte[]> field, Field<byte[]> pattern]) => field.NotBinaryLike(pattern),
            (nameof(PatternPredicates), nameof(PatternPredicates.BinaryLike), [Field<byte[]> field, QuantifiedQuery<object> pattern]) => field.BinaryLike(QuantifiedAs<byte[]>(pattern)),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotBinaryLike), [Field<byte[]> field, QuantifiedQuery<object> pattern]) => field.NotBinaryLike(QuantifiedAs<byte[]>(pattern)),
            (nameof(PatternPredicates), nameof(PatternPredicates.Like), [Field<string> field, Field<string> pattern]) => field!.Like(pattern!),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotLike), [Field<string> field, Field<string> pattern]) => field!.NotLike(pattern!),
            (nameof(PatternPredicates), nameof(PatternPredicates.Like), [Field<string> field, QuantifiedQuery<object> pattern]) => field!.Like(QuantifiedAs<string>(pattern)),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotLike), [Field<string> field, QuantifiedQuery<object> pattern]) => field!.NotLike(QuantifiedAs<string>(pattern)),
            (nameof(PatternPredicates), nameof(PatternPredicates.LikeIgnoreCase), [Field<string> left, Field<string> right]) => left!.LikeIgnoreCase(right!),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotLikeIgnoreCase), [Field<string> left, Field<string> right]) => left!.NotLikeIgnoreCase(right!),
            (nameof(PatternPredicates), nameof(PatternPredicates.SimilarTo), [Field<string> left, Field<string> right]) => left!.SimilarTo(right!),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotSimilarTo), [Field<string> left, Field<string> right]) => left!.NotSimilarTo(right!),
            (nameof(PatternPredicates), nameof(PatternPredicates.SimilarTo), [Field<string> left, QuantifiedQuery<object> right]) => left!.SimilarTo(QuantifiedAs<string>(right)),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotSimilarTo), [Field<string> left, QuantifiedQuery<object> right]) => left!.NotSimilarTo(QuantifiedAs<string>(right)),
            (nameof(PatternModel), nameof(PatternModel.GetPattern), [Condition condition]) => condition.GetPattern(),
            (nameof(PatternModel), nameof(PatternModel.GetPatternValue), [Condition condition]) => condition.GetPatternValue(),
            (nameof(PatternModel), nameof(PatternModel.WithPattern), [Condition condition, IField field]) => condition.WithPattern(field),
            (nameof(PatternModel), nameof(PatternModel.WithPatternValue), [Condition condition, IField field]) => condition.WithPatternValue(field),
            (nameof(PatternModel), nameof(PatternModel.WithPatternEscape), [Condition condition, char escape]) => condition.WithPatternEscape(escape),
            (nameof(PatternModel), nameof(PatternModel.WithPatternEscape), [Condition condition, null]) => condition.WithPatternEscape(null),
            (nameof(PatternPredicates), nameof(PatternPredicates.Escape), [Condition condition, char escape]) => condition.Escape(escape),
            (nameof(PatternModel), nameof(PatternModel.GetPatternEscape), [Condition condition]) => condition.GetPatternEscape(),
            (nameof(PatternModel), nameof(PatternModel.WithQuantifiedPattern), [Condition condition, QuantifiedQuery<object> pattern]) => condition.WithQuantifiedPattern(pattern),
            (nameof(PatternModel), nameof(PatternModel.GetQuantifiedPattern), [Condition condition, SqlTypeDescriptor type]) =>
                StructuralDocumentConstructor.WithType(type, new PatternQuery(condition), call),
            _ => throw UnknownText(input)
        };
        recipes.Add(binding.ReplayRecipeId);
        IncludesStructuralQuery = true;
        return true;
    }

    private Field<string?>[] ReadTextFields(IOperation source) =>
        Parts<Field<string?>>(CollectionElements(source), source)?.ToArray()!;

    private sealed record CastText(bool Nullable) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Nullable ? field.Cast(SqlTypes.NullableText) : (object)field.Cast(SqlTypes.Text);
    }

    private sealed record ReplaceSeparator(Field<string?> Original) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Original.WithConcatWsSeparator(field);
    }

    private sealed record PatternQuery(Condition Condition) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type)
        {
            var q = Condition.GetQuantifiedPattern(type);
            var query = PreserveShape(q.GetQuery());
            return q.GetQuantifier() == Quantifier.Any ? Sql.Any(query) : Sql.All(query);
        }
    }

    private static QuantifiedQuery<T> QuantifiedAs<T>(QuantifiedQuery<object> pattern)
    {
        var source = pattern.GetQuery();
        var typed = new Query<T>(source.Projection.WithCarrier<T>(), source.Node, source.Captured);
        return pattern.GetQuantifier() == Quantifier.Any ? Sql.Any(typed) : Sql.All(typed);
    }

    private static Unproved UnknownText(IOperation at) =>
        new(at, "ORMPC004", "The text operation requires its declared fields, query or fixed ordered operands.");
}
