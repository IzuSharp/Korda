using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadCteQuery(IOperation input, out object? value)
    {
        value = null;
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
            if (declaration.ReplayRecipeId == "Korda.Orm.NameOperations.Fields" && producer.TargetMethod.ReturnType.Name == nameof(DerivedColumnList1))
            {
                var operands = new object?[producer.TargetMethod.Parameters.Length];
                foreach (var arg in producer.Arguments) operands[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
                value = operands switch
                {
                    [SqlName table, string name] => table.Fields(name),
                    [SqlName table, SqlName name] => table.Fields(name),
                    _ => null
                };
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
            binding.ResultRuleId is not ("cte.query-model" or "cte.row-body" or "metadata.cte-prefix" or "metadata.cte-list" or "cte.closed-select" or "metadata.cte-select"))
            return false;
        var method = call.TargetMethod;
        string type = method.ContainingType.Name;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{type}.{method.Name}") return false;
        object? receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
        var args = new object?[method.Parameters.Length];
        foreach (var arg in call.Arguments)
            args[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
        if (type == nameof(Sql))
        {
            bool recursive = method.Name == nameof(Sql.WithRecursive);
            value = (method.Name, args) switch
            {
                (nameof(Sql.Cte), [string name, Query<object> query]) => Sql.Cte(name, query),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [Cte[] list]) => recursive ? Sql.WithRecursive(list) : Sql.With(list),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [IReadOnlyCollection<Cte> list]) => recursive ? Sql.WithRecursive(list) : Sql.With(list),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [string name]) => recursive ? Sql.WithRecursive(name) : Sql.With(name),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [string name, string alias]) => recursive ? Sql.WithRecursive(name, alias) : Sql.With(name, alias),
                (nameof(Sql.With) or nameof(Sql.WithRecursive), [string name, string[] aliases]) => recursive ? Sql.WithRecursive(name, aliases) : Sql.With(name, aliases),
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
        else if (binding.ResultRuleId == "cte.row-body" && args is [Query<object> term])
        {
            // The one-column row overload accepts the original projection and its frozen inputs.
            var body = new Query<Row<object>>(new(term.Projection.Shape, term.Projection.Fields), term.Node, term.Captured);
            if (receiver is DerivedColumnList1 columns)
            {
                var definition = method.Name switch
                {
                    nameof(DerivedColumnList1.As) => columns.As(body),
                    nameof(DerivedColumnList1.AsMaterialized) => columns.AsMaterialized(body),
                    nameof(DerivedColumnList1.AsNotMaterialized) => columns.AsNotMaterialized(body),
                    _ => null
                };
                if (definition is not null) value = Retype(definition);
            }
            else if (receiver is WithAsStep1 typed)
            {
                var complete = method.Name switch
                {
                    nameof(WithAsStep1.As) => typed.As(body),
                    nameof(WithAsStep1.AsMaterialized) => typed.AsMaterialized(body),
                    nameof(WithAsStep1.AsNotMaterialized) => typed.AsNotMaterialized(body),
                    _ => null
                };
                if (complete is not null) value = new WithClause<object>(complete, Retype(complete.Definition));
            }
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

    private static Cte<object> Retype<T>(Cte<T> cte) =>
        new(cte.Node, new(cte.Projection.Shape, cte.Projection.Fields), cte.Captured,
            new(cte.BodyProjection.Shape, cte.BodyProjection.Fields));
}
