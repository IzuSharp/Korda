using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object PredicateStage(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, Func<IOperation, object?>? resolve = null)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var state = resolve is null ? Declaration(args[0], matcher, bindings) : resolve(args[0]);
        string name = call.TargetMethod.Name;
        if (name == nameof(DmlOperations.AddConditions) || name == nameof(DmlOperations.Where) && args.Length == 2 &&
            call.TargetMethod.Parameters[^1].Type is IArrayTypeSymbol or INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T })
        {
            var group = Elements(args[^1], "Korda.Orm.Condition").Select(v => ClosedCondition(v, matcher, bindings)).ToArray();
            var kind = args.Length == 2 ? ConditionOperator.And : args[1].ConstantValue is { HasValue: true, Value: int ordinal }
                ? (ConditionOperator)ordinal : throw new UnprovenOperand();
            object grouped = (state, name) switch
            {
                (UpdateBuilder update, nameof(DmlOperations.Where)) => update.Where(group),
                (UpdateBuilder update, _) => update.AddConditions(kind, group),
                (DeleteBuilder delete, nameof(DmlOperations.Where)) => delete.Where(group),
                (DeleteBuilder delete, _) => delete.AddConditions(kind, group),
                _ => throw new UnprovenOperand()
            };
            bindings.Add(binding);
            return grouped;
        }
        Condition condition;
        if (name.EndsWith("Exists", StringComparison.Ordinal))
        {
            if (call.TargetMethod.Parameters[1].Type.Name == "TableLike")
                condition = MutationPredicates.Exists(Declaration(args[1], matcher, bindings) as TableLike ?? throw new UnprovenOperand());
            else
                condition = Sql.Exists(ExistenceQuery(args[1], matcher, bindings));
            if (name.EndsWith("NotExists", StringComparison.Ordinal)) condition = condition.Not();
        }
        else if (args.Length == 2 && call.TargetMethod.Parameters[1].Type.Name != nameof(SqlFragment))
            condition = ClosedCondition(args[1], matcher, bindings);
        else if (args.Length == 2)
        {
            if (args[1] is not IInvocationOperation fragment || matcher.Match(fragment.TargetMethod).Binding is not { } source ||
                source.OperationId is not ("declared.raw" or "declared.fragment")) throw new UnprovenOperand();
            var values = fragment.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            condition = Fragment(values, source.OperationId == "declared.raw").AsCondition();
            bindings.Add(source);
        }
        else condition = Fragment(args[1..], false).AsCondition();

        object result = (state, name) switch
        {
            (UpdateBuilder update, nameof(DmlOperations.Where) or nameof(DmlOperations.WhereExists) or nameof(DmlOperations.WhereNotExists)) => update.Where(condition),
            (UpdateBuilder update, nameof(DmlOperations.And) or nameof(DmlOperations.AndExists) or nameof(DmlOperations.AndNotExists)) => update.And(condition),
            (UpdateBuilder update, nameof(DmlOperations.Or) or nameof(DmlOperations.OrExists) or nameof(DmlOperations.OrNotExists)) => update.Or(condition),
            (UpdateBuilder update, nameof(DmlOperations.AndNot)) => update.AndNot(condition),
            (UpdateBuilder update, nameof(DmlOperations.OrNot)) => update.OrNot(condition),
            (DeleteBuilder delete, nameof(DmlOperations.Where) or nameof(DmlOperations.WhereExists) or nameof(DmlOperations.WhereNotExists)) => delete.Where(condition),
            (DeleteBuilder delete, nameof(DmlOperations.And) or nameof(DmlOperations.AndExists) or nameof(DmlOperations.AndNotExists)) => delete.And(condition),
            (DeleteBuilder delete, nameof(DmlOperations.Or) or nameof(DmlOperations.OrExists) or nameof(DmlOperations.OrNotExists)) => delete.Or(condition),
            (DeleteBuilder delete, nameof(DmlOperations.AndNot)) => delete.AndNot(condition),
            (DeleteBuilder delete, nameof(DmlOperations.OrNot)) => delete.OrNot(condition),
            (ConflictBuilder conflict, nameof(DmlOperations.Where)) => conflict.Where(condition),
            (InsertBuilder insert, nameof(DmlOperations.Where) or nameof(DmlOperations.WhereExists) or nameof(DmlOperations.WhereNotExists)) => insert.Where(condition),
            (InsertBuilder insert, nameof(DmlOperations.And) or nameof(DmlOperations.AndExists) or nameof(DmlOperations.AndNotExists)) => insert.And(condition),
            (InsertBuilder insert, nameof(DmlOperations.Or) or nameof(DmlOperations.OrExists) or nameof(DmlOperations.OrNotExists)) => insert.Or(condition),
            (MergeSource merge, nameof(MergeSource.On)) => merge.On(condition),
            (MergeBuilder merge, nameof(MergeOperations.And) or nameof(MergeOperations.AndExists) or nameof(MergeOperations.AndNotExists)) => merge.And(condition),
            (MergeBuilder merge, nameof(MergeOperations.Or) or nameof(MergeOperations.OrExists) or nameof(MergeOperations.OrNotExists)) => merge.Or(condition),
            (MergeBuilder merge, nameof(MergeOperations.WhenMatched)) => merge.WhenMatched(condition),
            (MergeBuilder merge, nameof(MergeOperations.WhenNotMatchedBySource)) => merge.WhenNotMatchedBySource(condition),
            (MergeBuilder merge, nameof(MergeOperations.WhenNotMatchedByTarget)) => merge.WhenNotMatchedByTarget(condition),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return result;

        SqlFragment Fragment(IOperation[] values, bool raw)
        {
            if (values[0].SemanticModel is not { } model || values[0] is not IInvocationOperation ||
                SessionProfileFacts.ExactFactoryProfile(values[0], model, default) is not { } profile ||
                values[1].ConstantValue is not { HasValue: true, Value: string text }) throw new UnprovenOperand();
            if (raw) return Sql.Raw(profile, text);
            if (values.Length == 4)
            {
                var fields = Elements(values[3], "Korda.Orm.IField").Select(v => ClosedField(v, matcher, bindings)).ToArray();
                return Sql.Fragment(profile, text, DeclaredSql.FieldParts(ClosedField(values[2], matcher, bindings), fields));
            }
            var parts = new List<SqlTemplatePart>();
            foreach (var item in Elements(values[2], "Korda.Orm.SqlTemplatePart"))
            {
                if (item is not IInvocationOperation { Arguments: [var child] } part || matcher.Match(part.TargetMethod).Binding is not
                    { OperationId: "declared.template-child" or "identifier.keyword-part" or "identifier.template-part" } from) throw new UnprovenOperand();
                parts.Add(from.DocumentationId switch
                {
                    "M:Korda.Orm.SqlTemplatePart.From(Korda.Orm.SqlName)" when Name(child.Value, matcher, bindings) is { } name => SqlTemplatePart.From(name),
                    "M:Korda.Orm.SqlTemplatePart.From(Korda.Orm.SqlKeyword)" when Declaration(child.Value, matcher, bindings) is SqlKeyword keyword => SqlTemplatePart.From(keyword),
                    "M:Korda.Orm.SqlTemplatePart.From(Korda.Orm.IField)" => SqlTemplatePart.From(ClosedField(child.Value, matcher, bindings)),
                    "M:Korda.Orm.SqlTemplatePart.From(Korda.Orm.Condition)" => SqlTemplatePart.From(ClosedCondition(child.Value, matcher, bindings)),
                    _ => throw new UnprovenOperand()
                });
                bindings.Add(from);
            }
            return Sql.Fragment(profile, text, [.. parts]);
        }
    }

    private static Query<DynamicRecord> ExistenceQuery(IOperation source, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (source is IInvocationOperation { Arguments.Length: 2 } step && matcher.Match(step.TargetMethod).Binding is { } recipe &&
            recipe.OperationId is "select.where" or "select.from")
        {
            var args = step.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            var query = ExistenceQuery(args[0], matcher, bindings);
            var result = recipe.OperationId == "select.from" ? query.From(Declaration(args[1], matcher, bindings) as TableLike ?? throw new UnprovenOperand()) :
                query.Where(ClosedCondition(args[1], matcher, bindings));
            bindings.Add(recipe);
            return result;
        }
        return ClosedProjection(source, matcher, bindings, allowSourceAlias: true, allowScalarFields: true);
    }
}
