using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static Query<DynamicRecord> ClosedProjection(IOperation input, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings,
        bool allowSourceAlias = false, bool allowScalarFields = false)
    {
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } method)
            throw new UnprovenOperand();
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (method.OperationId == "select.where" && args is [var filtered, var filter])
        {
            var original = ClosedProjection(filtered.Value, matcher, bindings, allowSourceAlias, allowScalarFields);
            var condition = ClosedCondition(filter.Value, matcher, bindings);
            bindings.Add(method);
            return original.Where(condition);
        }
        if (method.ResultRuleId == "metadata.embeddable" && call.TargetMethod.Name == nameof(SqlEmbeddableType<DynamicRecord>.Select))
            return EmbeddableMember(call, method, matcher, bindings) as Query<DynamicRecord> ?? throw new UnprovenOperand();
        if (method.OperationId == "query.asterisk" && args is [var starOperand] && Declaration(starOperand.Value, matcher, bindings) is Asterisk star)
        {
            bindings.Add(method);
            return Sql.Select(star);
        }
        if (method.OperationId == "select.projection" && call.TargetMethod.Name == nameof(Sql.SelectDynamic) && args is [var sequence])
        {
            var fields = Elements(sequence.Value, "Korda.Orm.IField").Select(f => ClosedField(f, matcher, bindings)).ToArray();
            bindings.Add(method);
            return Sql.SelectDynamic(fields);
        }
        if (method.ResultRuleId == "projection.closed-coercion")
        {
            var original = ClosedProjection(args[0].Value, matcher, bindings);
            Projection<DynamicRecord> target;
            if (method.ParameterRoles[1].Role == ArgumentRole.ResultShapeReference)
                target = FromProperty(args[1].Value, matcher, bindings);
            else
            {
                bool list = args[1].Parameter!.Type is IArrayTypeSymbol or INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T };
                var fields = list ? Elements(args[1].Value, "Korda.Orm.IField") : [.. args.Skip(1).Select(a => a.Value)];
                var declarations = fields.Select(a => TargetField(a, matcher, bindings)).ToArray();
                target = list ? Sql.SelectDynamic(declarations).Projection : QueryProjection.Create<DynamicRecord>(declarations, ordinalAliases: false);
            }
            bindings.Add(method);
            return original.Coerce(target);
        }

        WithClause? prefix = null;
        if (method.ResultRuleId == "metadata.cte-select" && call.Instance is { } receiver)
            prefix = Declaration(receiver, matcher, bindings) as WithClause ?? throw new UnprovenOperand();
        else if (call.TargetMethod.Name != nameof(Sql.Select) || call.TargetMethod.ContainingType.Name != nameof(Sql))
            throw new UnprovenOperand();
        IField[] values = method.OperationId switch
        {
            "cte.select-one" => [Sql.Literal(1)],
            "cte.select-zero" => [Sql.Literal(0)],
            "select.projection" when allowScalarFields && args.Length is >= 1 and <= 22 &&
                args.All(a => a.Parameter!.Type is INamedTypeSymbol { Name: "Field", Arity: 1 }) =>
                [.. args.Select(a => ClosedField(a.Value, matcher, bindings))],
            _ when args.Length is >= 1 and <= 22 => [.. args.Select(a => ClosedIntegerField(a.Value, matcher, bindings, allowAlias: allowSourceAlias))],
            _ => throw new UnprovenOperand()
        };
        bindings.Add(method);
        var projection = QueryProjection.Create<DynamicRecord>(values, ordinalAliases: values.Length > 1);
        var query = prefix is null ? Sql.Select(projection) : prefix.Select(projection);
        return method.OperationId == "cte.select-distinct" ? query.Distinct() : query;
    }

    private static Projection<DynamicRecord> FromProperty(IOperation input, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (input is IPropertyReferenceOperation { Property.GetMethod: { } getter } embedded &&
            matcher.Match(getter).Binding is { ResultRuleId: "metadata.embeddable" } member)
            return EmbeddableMember(embedded, member, matcher, bindings) as Projection<DynamicRecord> ?? throw new UnprovenOperand();
        if (input is not IPropertyReferenceOperation { Instance: { } receiver, SemanticModel: { } model } property ||
            property.Property.Name != nameof(Query<int>.Projection) ||
            !SymbolEqualityComparer.Default.Equals(property.Property.ContainingType.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.Query`1")))
            throw new UnprovenOperand();
        return ClosedProjection(receiver, matcher, bindings, allowSourceAlias: true, allowScalarFields: true).Projection;
    }

    private static IField TargetField(IOperation input, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (input is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } reference) input = reference.Operand;
        if (input is IInvocationOperation call && matcher.Match(call.TargetMethod).Binding is { OperationId: "atom.a02.literal" } literal &&
            call.Arguments is [{ Parameter.Type.SpecialType: SpecialType.System_Int64, Value.ConstantValue: { HasValue: true, Value: long number } }])
        {
            bindings.Add(literal);
            return Sql.Literal(number);
        }
        return ClosedIntegerField(input, matcher, bindings, allowAlias: true);
    }

    private static Field<int> ClosedIntegerField(IOperation input, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, bool allowAlias)
    {
        if (input is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } reference)
            input = reference.Operand;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } method)
            throw new UnprovenOperand();
        if (method.OperationId is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two")
            return ClosedField(call, matcher, bindings) as Field<int> ?? throw new UnprovenOperand();
        if (method.OperationId == "atom.a02.literal" && call.Arguments is
            [{ Parameter.Type.SpecialType: SpecialType.System_Int32, Value.ConstantValue: { HasValue: true, Value: int number } }])
        {
            bindings.Add(method);
            return Sql.Literal(number);
        }
        if (method.ResultRuleId == "literal.descriptor" && call.TargetMethod.TypeArguments is [{ SpecialType: SpecialType.System_Int32 }] &&
            call.SemanticModel is { } model)
        {
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            if (args is [var value, var type] && value.Value.ConstantValue is { HasValue: true, Value: int i } &&
                ScalarExpressionPlanner.KnownDescriptor(model, type.Value, nameof(SqlTypes.Int32)))
            {
                bindings.Add(method);
                return Sql.Literal(i, SqlTypes.Int32);
            }
        }
        if (allowAlias && method.ResultRuleId == "field.alias")
        {
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            var inner = ClosedIntegerField(args[0].Value, matcher, bindings, allowAlias: true);
            if (args[1].Value.ConstantValue is not { HasValue: true, Value: string alias }) throw new UnprovenOperand();
            bindings.Add(method);
            return inner.As(alias);
        }
        throw new UnprovenOperand();
    }
}
