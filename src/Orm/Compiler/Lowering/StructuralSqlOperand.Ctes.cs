using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private Dictionary<ILocalSymbol, Cte<object>> RetainedDefinitions { get; init; } = new(SymbolEqualityComparer.Default);

    private Cte<object> RetainedCte(ILocalReferenceOperation read)
    {
        if (RetainedDefinitions.TryGetValue(read.Local, out var definition)) return definition;
        if (NameInspectionLiteral.UnchangedLocalInitializer(read) is not IInvocationOperation declaration ||
            matcher.Match(declaration.TargetMethod).Binding is not { OperationId: "cte.as", ReplayRecipeId: "Korda.Orm.Sql.Cte" })
            throw UnprovedCte(read);
        // The definition has already run in the caller. Its local and each alias keep distinct identities in static SQL.
        long start = -((1L + read.Local.DeclaringSyntaxReferences[0].Span.Start) << 32);
        using var ids = new RelationId.AllocationScope(start);
        var body = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>())
            { ReadProjectedColumns = true, RetainedDefinitions = RetainedDefinitions };
        if (body.Read(declaration, declaration.Type!) is not Cte<object> result || !ReferenceEquals(result.Captured, ParameterValues.Empty))
            throw UnprovedCte(read);
        RetainedDefinitions.Add(read.Local, result);
        return result;
    }

    private static Unproved UnprovedCte(IOperation at) =>
        new(at, "ORMPC004", "The CTE requires a closed definition and an unchanged reference.");

    private bool TryReadCteQuery(IOperation input, out object? value)
    {
        value = null;
        if (ReadProjectedColumns && input is ILocalReferenceOperation { Type: INamedTypeSymbol { Arity: 1 } localType } readLocal &&
            localType.ContainingAssembly.Identity.GetDisplayName() == typeof(Cte<>).Assembly.FullName)
        {
            if (localType.Name == nameof(Cte<object>))
                value = RetainedCte(readLocal);
            else if (localType.Name == nameof(CteReference<object>))
            {
                if (NameInspectionLiteral.UnchangedLocalInitializer(readLocal) is not IInvocationOperation alias ||
                    matcher.Match(alias.TargetMethod).Binding is not { OperationId: "cte.reference-alias", ReplayRecipeId: "Korda.Orm.RelationalOperations.As" } ||
                    alias.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is not ILocalReferenceOperation definition ||
                    alias.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value.ConstantValue is not { HasValue: true, Value: string name })
                    throw UnprovedCte(readLocal);
                var cte = RetainedCte(definition);
                var identity = new RelationId(-1L - readLocal.Local.DeclaringSyntaxReferences[0].Span.Start);
                value = new CteReference<object>(new(cte.Node.Id, identity, SqlName.Segment(name)), cte.Projection.Shape, ParameterValues.Empty);
            }
            if (value is not null)
            {
                TableReads.Add(readLocal);
                IncludesStructuralQuery = true;
                return true;
            }
        }
        if (input is IPropertyReferenceOperation { Property.GetMethod: { } getter, Instance: { } owner } &&
            matcher.Match(getter).Binding is { ReplayRecipeId: { } read } property &&
            property.ResultRuleId is "cte.query-model" or "metadata.cte-definition")
        {
            value = (Read(owner, owner.Type!), getter.Name) switch
            {
                (CteQueryBody<object> body, "get_Select") => body.Select,
                (WithClause<object> prefix, "get_Definition") => prefix.Definition,
                _ => null
            };
            if (value is null) return false;
            recipes.Add(read);
            IncludesStructuralQuery = true;
            return true;
        }
        if (input is IInvocationOperation producer && matcher.Match(producer.TargetMethod).Binding is { } declaration &&
            declaration.ReplayRecipeId == declaration.SemanticRecipeId)
        {
            if (declaration.ReplayRecipeId == "Korda.Orm.NameOperations.Fields" &&
                declaration.ResultRuleId == "metadata.cte-declaration")
            {
                var operands = new object?[producer.TargetMethod.Parameters.Length];
                foreach (var arg in producer.Arguments) operands[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
                if (TryCteNames(operands, out var table, out var columns))
                    value = table.Fields(columns);
                else if (operands is [SqlName declared, Func<IField, string> name])
                    value = declared.Fields(name);
                else if (operands is [SqlName indexed, Func<IField, int, string> map])
                    value = indexed.Fields(map);
            }
            else if (declaration.ReplayRecipeId == "Korda.Orm.Sql.Project" && producer.Arguments is [var fields] &&
                Read(fields.Value, fields.Parameter!.Type) is IField[] members)
                value = Sql.Project<object>(members);
            else if (declaration.ReplayRecipeId == "Korda.Orm.Sql.Select" && producer.Arguments is [var layout] &&
                layout.Parameter?.Type is INamedTypeSymbol { Name: nameof(Projection<object>) } && Read(layout.Value, layout.Parameter.Type) is Projection<object> projection)
                value = Sql.Select(projection);
            if (value is not null)
            {
                recipes.Add(declaration.ReplayRecipeId!);
                return true;
            }
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding ||
            binding.ResultRuleId is not ("cte.query-model" or "cte.row-body" or "metadata.cte-declaration" or "metadata.cte-prefix" or "metadata.cte-list" or "cte.closed-select" or "metadata.cte-select"))
            return false;
        var method = call.TargetMethod;
        string type = method.ContainingType.Name;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{type}.{method.Name}") return false;
        object? receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
        var args = new object?[method.Parameters.Length];
        foreach (var arg in call.Arguments)
            args[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
        if (binding.ResultRuleId == "metadata.cte-prefix" && method.Name is nameof(Sql.With) or nameof(Sql.WithRecursive) &&
            TryCteNames(args, out var relation, out var columnNames))
        {
            value = receiver is WithClause parent ? parent.With(relation, columnNames)
                : method.Name == nameof(Sql.WithRecursive) ? Sql.WithRecursive(relation, columnNames) : Sql.With(relation, columnNames);
        }
        else if (receiver is DerivedColumnList declaredColumns && args is [Query<object> derivedBody])
        {
            value = method.Name switch
            {
                nameof(DerivedColumnList.As) => declaredColumns.As(derivedBody),
                nameof(DerivedColumnList.AsMaterialized) => declaredColumns.AsMaterialized(derivedBody),
                nameof(DerivedColumnList.AsNotMaterialized) => declaredColumns.AsNotMaterialized(derivedBody),
                _ => null
            };
        }
        else if (type == nameof(NameOperations) && args is [SqlName cteName, Query<object> namedBody])
        {
            value = method.Name switch
            {
                nameof(NameOperations.As) => cteName.As(namedBody),
                nameof(NameOperations.AsMaterialized) => cteName.AsMaterialized(namedBody),
                nameof(NameOperations.AsNotMaterialized) => cteName.AsNotMaterialized(namedBody),
                _ => null
            };
        }
        else if (type == nameof(Sql))
        {
            bool recursive = method.Name == nameof(Sql.WithRecursive);
            value = (method.Name, args) switch
            {
                (nameof(Sql.Cte), [string name, Query<object> query]) => Sql.Cte(name, query),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [Cte[] list]) => recursive ? Sql.WithRecursive(list) : Sql.With(list),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [IReadOnlyCollection<Cte> list]) => recursive ? Sql.WithRecursive(list) : Sql.With(list),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [string name, Func<IField, string> map]) => recursive ? Sql.WithRecursive(name, map) : Sql.With(name, map),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [string name, Func<IField, int, string> map]) => recursive ? Sql.WithRecursive(name, map) : Sql.With(name, map),
                _ => null
            };
        }
        else if (receiver is WithClause prefix)
        {
            value = (method.Name, args) switch
            {
                (nameof(WithClause.With), [string name, Func<IField, string> map]) => prefix.With(name, map),
                (nameof(WithClause.With), [string name, Func<IField, int, string> map]) => prefix.With(name, map),
                (nameof(WithClause.With), [Cte[] definitions]) => prefix.With(definitions),
                (nameof(WithClause.With), [Cte<object> definition]) => prefix.With(definition),
                (nameof(WithClause.With), [IReadOnlyCollection<Cte> list]) => prefix.With(list),
                (nameof(WithClause.WithCommonTableExpressions), [IReadOnlyCollection<Cte> list]) => prefix.WithCommonTableExpressions(list),
                (nameof(WithClause.Select) or nameof(WithClause.SelectDistinct), _) when
                    method.Arity == args.Length && args.Length is >= 1 and <= 22 && args.All(field => field is IField) =>
                    FixedSelection(prefix, args, method.Name == nameof(WithClause.SelectDistinct)),
                (nameof(WithClause.SelectCount), []) => PreserveShape(prefix.SelectCount()),
                (nameof(WithClause.SelectOne), []) => PreserveShape(prefix.SelectOne()),
                (nameof(WithClause.SelectZero), []) => PreserveShape(prefix.SelectZero()),
                (nameof(WithClause.Select), [Projection<object> projection]) => prefix.Select(projection),
                (nameof(WithClause.Select), [IEnumerable<ISelectFieldOrAsterisk> fields]) => PreserveShape(prefix.Select(fields)),
                (nameof(WithClause.SelectDistinct), [IEnumerable<ISelectFieldOrAsterisk> fields]) => PreserveShape(prefix.SelectDistinct(fields)),
                (nameof(WithClause.SelectFrom), [TableLike from, IField[] cols]) => PreserveShape(prefix.SelectFrom(from, cols)),
                (nameof(WithClause.SelectFrom), [SqlName name, Projection<object> output]) => prefix.SelectFrom(name, output),
                (nameof(WithClause.SelectFrom), [SqlFragment fragment, string alias, Projection<object> output]) => prefix.SelectFrom(fragment, alias, output),
                (nameof(WithClause.SelectFrom), [SqlProfile profile, string sql, string alias, Projection<object> output, SqlTemplatePart[] parts]) =>
                    prefix.SelectFrom(profile, sql, alias, output, parts),
                (nameof(WithClause.SelectFrom), [SqlProfile profile, string sql, string alias, Projection<object> output, IField first, IField[] rest]) =>
                    prefix.SelectFrom(profile, sql, alias, output, first, rest),
                _ => null
            };
        }
        else if (receiver is WithAsStep pending && args is [Query<object> body])
            value = method.Name switch
            {
                nameof(WithAsStep.As) => pending.As(body),
                nameof(WithAsStep.AsMaterialized) => pending.AsMaterialized(body),
                nameof(WithAsStep.AsNotMaterialized) => pending.AsNotMaterialized(body),
                _ => null
            };
        else if (args is [Cte<object> definition, CteMaterialization materialization] && method.Name == nameof(RelationalOperations.Materialize))
            value = definition.Materialize(materialization);
        else if (args is [Cte<object> model] && method.Name == nameof(CteModel.GetQuery)) value = model.GetQuery();
        else if (args is [Query<object> select, Cte[] ctes] && method.Name == nameof(RelationalOperations.With))
            value = select.With(ctes);
        if (value is null) return false;
        recipes.Add(binding.ReplayRecipeId);
        IncludesStructuralQuery = true;
        return true;
    }

    private static Query<object> FixedSelection(WithClause prefix, object?[] fields, bool distinct)
    {
        var projection = QueryProjection.Create<object>([.. fields.Cast<IField>()], ordinalAliases: fields.Length > 1);
        var query = prefix.Select(projection);
        return distinct ? query.Distinct() : query;
    }

    private static bool TryCteNames(object?[] inputs, out SqlName name, out SqlName[] columns)
    {
        name = default!;
        columns = [];
        if (inputs is not [var first, ..] || first is not (string or SqlName)) return false;
        name = first is string text ? Sql.Name(text) : (SqlName)first;
        if (inputs is [_, IEnumerable<string> strings]) columns = [.. strings.Select(alias => Sql.Name(alias))];
        else if (inputs is [_, IEnumerable<SqlName> names]) columns = [.. names];
        else
        {
            var aliases = new SqlName[inputs.Length - 1];
            for (int i = 1; i < inputs.Length; i++)
            {
                if (inputs[i] is string alias) aliases[i - 1] = Sql.Name(alias);
                else if (inputs[i] is SqlName declared) aliases[i - 1] = declared;
                else return false;
            }
            columns = aliases;
        }
        return true;
    }
}
