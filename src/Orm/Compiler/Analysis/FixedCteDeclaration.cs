using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static Cte<DynamicRecord>? FreezeCte(IOperation input, KnownMethodMatcher matcher,
        out ImmutableArray<MethodBinding> recipes, out string? diagnostic)
    {
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        recipes = []; diagnostic = null;
        try
        {
            var cte = Declaration(input, matcher, bindings) as Cte<DynamicRecord>;
            recipes = bindings.ToImmutable();
            return cte;
        }
        catch (UnprovenOperand) { diagnostic = "ORMPC004"; return null; }
        catch (Exception e) when (e is KordaOrmException or ArgumentException) { diagnostic = "ORMPC008"; return null; }
    }

    private static object CteDeclaration(IInvocationOperation call, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        object result;
        if (binding.ResultRuleId == "metadata.cte-prefix")
        {
            if (call.TargetMethod.Name is nameof(Sql.With) or nameof(Sql.WithRecursive))
            {
                bool recursive = call.TargetMethod.Name == nameof(Sql.WithRecursive);
                var relation = args[0].Value.Type?.SpecialType == SpecialType.System_String
                    ? Sql.Name(Text(args[0].Value)) : Name(args[0].Value, matcher, bindings) ?? throw new UnprovenOperand();
                var aliases = args.Skip(1).SelectMany(a => a.Parameter!.Type is IArrayTypeSymbol array
                    ? Elements(a.Value, array.ElementType.ToDisplayString())
                    : a.Parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T } sequence
                        ? Elements(a.Value, sequence.TypeArguments[0].ToDisplayString()) : [a.Value]);
                SqlName[] names = [.. aliases.Select(x => x.Type?.SpecialType == SpecialType.System_String
                    ? Sql.Name(Text(x)) : Name(x, matcher, bindings) ?? throw new UnprovenOperand())];
                result = call.Instance is { } parent
                    ? (Declaration(parent, matcher, bindings) as WithClause ?? throw new UnprovenOperand()).With(relation, names)
                    : recursive ? Sql.WithRecursive(relation, names) : Sql.With(relation, names);
            }
            else
            {
                if (call.Instance is not { } receiver || Declaration(receiver, matcher, bindings) is not WithAsStep pending) throw new UnprovenOperand();
                var body = Projection(args[0].Value);
                result = call.TargetMethod.Name switch
                {
                    nameof(WithAsStep.As) => pending.As(body),
                    nameof(WithAsStep.AsMaterialized) => pending.AsMaterialized(body),
                    nameof(WithAsStep.AsNotMaterialized) => pending.AsNotMaterialized(body),
                    _ => throw new UnprovenOperand()
                };
            }
        }
        else if (binding.ResultRuleId == "metadata.cte-list")
        {
            var parent = call.Instance is { } receiver ? Declaration(receiver, matcher, bindings) as WithClause : null;
            switch (binding.OperationId)
            {
                case "cte.model-definitions" when parent is not null:
                    result = parent.GetCommonTableExpressions();
                    break;
                case "cte.model-recursive" when parent is not null:
                    result = parent.GetRecursive();
                    break;
                case "cte.change-recursive" when parent is not null && args[0].Value.ConstantValue is { HasValue: true, Value: bool value }:
                    result = parent.WithRecursive(value);
                    break;
                case "cte.append" when parent is not null && call.TargetMethod.IsGenericMethod:
                    var definition = Declaration(args[0].Value, matcher, bindings) as Cte<DynamicRecord> ?? throw new UnprovenOperand();
                    result = parent.With(definition);
                    break;
                case "cte.start":
                case "cte.recursive":
                case "cte.replace-definitions" when parent is not null:
                case "cte.append" when parent is not null:
                    var items = Elements(args[0].Value, "Korda.Orm.Cte")
                        .Select(item => Declaration(item, matcher, bindings) as Cte ?? throw new UnprovenOperand()).ToArray();
                    result = binding.OperationId switch
                    {
                        "cte.start" => Sql.With(items),
                        "cte.recursive" => Sql.WithRecursive(items),
                        "cte.replace-definitions" => parent!.WithCommonTableExpressions(items),
                        _ => parent!.With(items)
                    };
                    break;
                default:
                    throw new UnprovenOperand();
            }
        }
        else if (call.TargetMethod.ContainingType.Name == nameof(NameOperations) && call.TargetMethod.Name is
            nameof(NameOperations.As) or nameof(NameOperations.AsMaterialized) or nameof(NameOperations.AsNotMaterialized))
        {
            var relation = Name(args[0].Value, matcher, bindings) ?? throw new UnprovenOperand();
            var body = Projection(args[1].Value);
            result = call.TargetMethod.Name switch
            {
                nameof(NameOperations.AsMaterialized) => relation.AsMaterialized(body),
                nameof(NameOperations.AsNotMaterialized) => relation.AsNotMaterialized(body),
                _ => relation.As(body)
            };
        }
        else if (call.TargetMethod.Name == nameof(NameOperations.Fields))
        {
            var relation = Name(args[0].Value, matcher, bindings) ?? throw new UnprovenOperand();
            var aliases = args.Skip(1).SelectMany(a => a.Parameter!.Type is IArrayTypeSymbol array
                ? Elements(a.Value, array.ElementType.ToDisplayString()) : [a.Value]);
            result = new DerivedColumnList(relation, aliases.Select(a => a.Type?.SpecialType == SpecialType.System_String
                ? Text(a) : NameOperations.Segment(Name(a, matcher, bindings) ?? throw new UnprovenOperand())));
        }
        else if (call.Instance is { } instance)
        {
            if (Declaration(instance, matcher, bindings) is not DerivedColumnList columns) throw new UnprovenOperand();
            result = call.TargetMethod.Name switch
            {
                nameof(DerivedColumnList.GetTableName) => columns.GetTableName(),
                nameof(DerivedColumnList.GetColumnNames) => columns.GetColumnNames(),
                nameof(DerivedColumnList.As) => columns.Bind(Projection(args[0].Value), CteMaterialization.Default),
                nameof(DerivedColumnList.AsMaterialized) => columns.Bind(Projection(args[0].Value), CteMaterialization.Materialized),
                nameof(DerivedColumnList.AsNotMaterialized) => columns.Bind(Projection(args[0].Value), CteMaterialization.NotMaterialized),
                _ => throw new UnprovenOperand()
            };
        }
        else if (Declaration(args[0].Value, matcher, bindings) is Cte cte)
        {
            result = call.TargetMethod.Name switch
            {
                nameof(CteModel.GetDerivedColumnList) => cte.GetDerivedColumnList(),
                nameof(CteModel.GetMaterialized) => (int)cte.GetMaterialized(),
                _ => throw new UnprovenOperand()
            };
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result;

        Query<DynamicRecord> Projection(IOperation input)
        {
            if (input is not IInvocationOperation fields || matcher.Match(fields.TargetMethod).Binding is not { } select)
                throw new UnprovenOperand();
            WithClause? prefix = null;
            if (select.ResultRuleId == "metadata.cte-select" && fields.Instance is { } receiver)
                prefix = Declaration(receiver, matcher, bindings) as WithClause ?? throw new UnprovenOperand();
            else if (fields.TargetMethod.Name != nameof(Sql.Select) || fields.TargetMethod.ContainingType.Name != nameof(Sql))
                throw new UnprovenOperand();
            IField[] values = select.OperationId switch
            {
                "cte.select-one" => [Sql.Literal(1)],
                "cte.select-zero" => [Sql.Literal(0)],
                _ when fields.Arguments.Length is >= 1 and <= 22 => [.. fields.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => Field(a.Value))],
                _ => throw new UnprovenOperand()
            };
            bindings.Add(select);
            var projection = QueryProjection.Create<DynamicRecord>(values, ordinalAliases: values.Length > 1);
            var query = prefix is null ? Sql.Select(projection) : prefix.Select(projection);
            return select.OperationId == "cte.select-distinct" ? query.Distinct() : query;
        }

        IField Field(IOperation input)
        {
            if (input is not IInvocationOperation value || matcher.Match(value.TargetMethod).Binding is not { OperationId: "atom.a02.literal" } literal ||
                value.Arguments is not [{ Parameter.Type.SpecialType: SpecialType.System_Int32, Value.ConstantValue: { HasValue: true, Value: int number } }])
                throw new UnprovenOperand();
            bindings.Add(literal);
            return Sql.Literal(number);
        }
    }
}
