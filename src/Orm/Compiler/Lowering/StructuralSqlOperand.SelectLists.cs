using System.Collections.ObjectModel;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadSelection(IOperation input, out object? result)
    {
        result = null;
        if (input is IPropertyReferenceOperation { Instance: { } origin, Property.GetMethod: { } getter } property &&
            matcher.Match(getter).Binding is { ResultRuleId: "query.select-model" } member &&
            member.ReplayRecipeId == member.SemanticRecipeId &&
            member.ReplayRecipeId == $"Korda.Orm.{getter.ContainingType.Name}.{property.Property.Name}")
        {
            result = (property.Property.Name, Read(origin, origin.Type!)) switch
            {
                (nameof(SelectDestination<object>.Source), SelectDestination<object> destination) => destination.Source,
                (nameof(SqlFromClause.IsEmpty), SqlFromClause from) => from.IsEmpty,
                (nameof(SqlFromClause.JoinCount), SqlFromClause from) => from.JoinCount,
                _ => throw UnknownSelection(input)
            };
            recipes.Add(member.ReplayRecipeId);
            IncludesStructuralQuery = true;
            return true;
        }
        if (input is IInvocationOperation { Instance: { } source, Arguments: [var columns] } declared &&
            declared.TargetMethod.ContainingAssembly.Identity.GetDisplayName() == typeof(Table).Assembly.FullName &&
            declared.TargetMethod.GetDocumentationCommentId() == "M:Korda.Orm.Table.WithColumns(Korda.Orm.IField[])" &&
            Read(source, source.Type!) is Table physical && Read(columns.Value, columns.Parameter!.Type) is IField[] declaredFields)
        {
            result = physical.WithColumns(declaredFields);
            return true;
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "query.select-model" or "query.select-command" or "query.table-coercion" } method ||
            method.ReplayRecipeId != method.SemanticRecipeId ||
            method.ReplayRecipeId != $"Korda.Orm.{call.TargetMethod.ContainingType.Name}.{call.TargetMethod.Name}") return false;
        var instance = call.Instance is { } receiver ? Read(receiver, receiver.Type!) : null;
        var arguments = new object?[call.TargetMethod.Parameters.Length];
        foreach (var argument in call.Arguments)
            arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        result = (call.TargetMethod.Name, instance, arguments) switch
        {
            (nameof(Sql.SelectOne), null, []) => PreserveShape(Sql.SelectOne()),
            (nameof(Sql.SelectZero), null, []) => PreserveShape(Sql.SelectZero()),
            (nameof(Sql.SelectCount), null, []) => PreserveShape(Sql.SelectCount()),
            (nameof(Sql.SelectCountLarge), null, []) => PreserveShape(Sql.SelectCountLarge()),
            (nameof(Sql.Select), null, []) => Sql.Select(),
            (nameof(Sql.SelectQuery), null, []) => Sql.SelectQuery(),
            (nameof(Sql.SelectQuery), null, [TableLike table, IField[] fields]) => PreserveShape(Sql.SelectQuery(table, fields)),
            (nameof(Sql.Select), null, [ISelectFieldOrAsterisk[] fields]) => PreserveShape(Sql.Select(fields)),
            (nameof(Sql.Select), null, [ReadOnlyCollection<ISelectFieldOrAsterisk> fields]) => PreserveShape(Sql.Select(fields)),
            (nameof(Sql.SelectDistinct), null, [ISelectFieldOrAsterisk[] fields]) => PreserveShape(Sql.SelectDistinct(fields)),
            (nameof(Sql.SelectDistinct), null, [ReadOnlyCollection<ISelectFieldOrAsterisk> fields]) => PreserveShape(Sql.SelectDistinct(fields)),
            (nameof(Sql.SelectFrom), null, [Table table]) => PreserveShape(Sql.SelectFrom(table)),
            (nameof(Sql.SelectFrom), null, [TableLike table, IField[] fields]) => PreserveShape(Sql.SelectFrom(table, fields)),
            (nameof(Sql.SelectFrom), null, [SqlName table, Projection<object> output]) => Sql.SelectFrom(table, output),
            (nameof(Sql.SelectFrom), null, [SqlFragment text, string alias, Projection<object> output]) => Sql.SelectFrom(text, alias, output),
            (nameof(Sql.SelectFrom), null, [SqlProfile profile, string text, string alias, Projection<object> output, SqlTemplatePart[] parts]) => Sql.SelectFrom(profile, text, alias, output, parts),
            (nameof(Sql.SelectFrom), null, [SqlProfile profile, string text, string alias, Projection<object> output, IField first, IField[] rest]) => Sql.SelectFrom(profile, text, alias, output, first, rest),
            (nameof(SelectQueryStart.Select), SelectQueryStart start, [Projection<object> output]) => start.Select(output),
            (nameof(SelectQueryStart.From), SelectQueryStart start, [Table table]) => PreserveShape(start.From(table)),
            (nameof(SelectQueryStart.From), SelectQueryStart start, [TableLike table, IField[] fields]) => PreserveShape(start.From(table, fields)),
            (nameof(SelectQueryStart.AddSelect), SelectQueryStart start, [ISelectFieldOrAsterisk[] fields]) => PreserveShape(start.AddSelect(fields)),
            (nameof(ResultCoercions.Coerce), null, [Query<object> query, Table schema]) => PreserveShape(query.Coerce(schema)),
            (nameof(SelectListOperations.GetQuery), null, [Query<object> query]) => query.GetQuery(),
            (nameof(SelectListOperations.GetSelect), null, [Query<object> query]) => query.GetSelect(),
            (nameof(SelectListOperations.GetSelectParts), null, [Query<object> query]) => query.GetSelectParts(),
            (nameof(SelectListOperations.WithSelect), null, [Query<object> query, Projection<object> output]) => query.WithSelect(output),
            (nameof(SelectListOperations.WithSelect), null, [Query<object> query, ReadOnlyCollection<ISelectFieldOrAsterisk> fields]) => PreserveShape(query.WithSelect(fields)),
            (nameof(SelectListOperations.AddSelect), null, [Query<object> query, ISelectFieldOrAsterisk[] fields]) => PreserveShape(query.AddSelect(fields)),
            (nameof(SelectListOperations.AddSelect), null, [Query<object> query, ReadOnlyCollection<ISelectFieldOrAsterisk> fields]) => PreserveShape(query.AddSelect(fields)),
            (nameof(SelectRelations.GetWith), null, [Query<object> query]) => query.GetWith(),
            (nameof(SelectRelations.WithClause), null, [Query<object> query, WithClause clause]) => query.WithClause(clause),
            (nameof(SelectRelations.WithClause), null, [Query<object> query, null]) => query.WithClause(null),
            (nameof(SelectDestinationOperations.Into), null, [Query<object> query, Table table]) => query.Into(table),
            (nameof(SelectDestination<object>.ToCommand), SelectDestination<object> destination, []) => destination.ToCommand(),
            (nameof(SelectDestination<object>.WithoutIntoTable), SelectDestination<object> destination, []) => destination.WithoutIntoTable(),
            (nameof(SelectDestination<object>.WithIntoTable), SelectDestination<object> destination, [Table table]) => destination.WithIntoTable(table),
            (nameof(SelectDestination<object>.GetIntoTable), SelectDestination<object> destination, []) => destination.GetIntoTable(),
            (nameof(SelectModifiers.Hint), null, [Query<object> query, SqlProfile profile, string or null]) => query.Hint(profile, (string?)arguments[2]),
            (nameof(SelectModifiers.Option), null, [Query<object> query, SqlProfile profile, string or null]) => query.Option(profile, (string?)arguments[2]),
            _ => throw UnknownSelection(input)
        };
        IncludesStructuralQuery = true;
        recipes.Add(method.ReplayRecipeId);
        return true;
    }

    internal DdlCommand? SelectInto(IInvocationOperation completion, out ScalarProblem? issue)
    {
        try
        {
            if (Read(completion, completion.Type!) is DdlCommand command) { issue = null; return command; }
            issue = new(completion, "ORMPC003", "SELECT INTO requires the original completed destination.");
        }
        catch (Unproved failure) { issue = failure.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { issue = new(completion, "ORMPC008", error.Message); }
        return null;
    }

    private static Unproved UnknownSelection(IOperation operation) =>
        new(operation, "ORMPC004", "This SELECT construction needs ordered fields, a declared shape or a known receiver.");
}
