using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadStatements(IOperation input, out object? result)
    {
        result = null;
        var call = input as IInvocationOperation;
        var property = input as IPropertyReferenceOperation;
        var method = call?.TargetMethod ?? property?.Property.GetMethod;
        if (method is null) return false;
        // Advancing an enumerator is observable. Fold only the first MoveNext of a fresh
        // enumerator over the statement list just proved by this reader.
        if (call is { Arguments: [], Instance: IInvocationOperation factory, SemanticModel: { } model } &&
            method.Name == nameof(System.Collections.IEnumerator.MoveNext) &&
            SymbolEqualityComparer.Default.Equals(method.ContainingType, model.Compilation.GetTypeByMetadataName("System.Collections.IEnumerator")) &&
            matcher.Match(factory.TargetMethod).Binding?.OperationId == "statement-collection.enumerate" &&
            Read(factory, factory.Type!) is IEnumerator<IStatementPart> cursor)
        {
            result = cursor.MoveNext();
            return true;
        }
        if (matcher.Match(method).Binding is not { ResultRuleId: "statement.collection", ReplayRecipeId: { } recipe } binding)
            return false;
        var owner = call?.Instance ?? property?.Instance;
        var receiver = owner is null ? null : Read(owner, owner.Type!) as SqlQueries;
        var args = call?.Arguments ?? property!.Arguments;
        object? part = null;
        if (args is [var arg])
        {
            var term = arg.Value;
            if (binding.OperationId == "statement-collection.item" && term is IConditionalOperation { WhenFalse: { } other } choose)
                term = Read(choose.Condition, choose.Condition.Type!) is true ? choose.WhenTrue : other;
            part = Read(term, arg.Parameter!.Type);
        }
        result = (binding.OperationId, receiver, part) switch
        {
            ("statement-collection.create", _, IStatementPart[] rows) => Sql.Queries(rows),
            ("statement-collection.create", _, IEnumerable<IStatementPart> rows) => Sql.Queries(rows),
            ("statement-collection.concat", { } rows, SqlQueries more) => rows.Concat(more),
            ("statement-collection.count", { } rows, _) => rows.Count,
            ("statement-collection.item", { } rows, int index) when (uint)index < rows.Count => rows[index],
            ("statement-collection.item", { }, int) => throw new Unproved(input, "ORMPC008", "The statement index is outside the frozen list."),
            ("statement-collection.block", { } rows, _) => rows.Block(),
            ("statement-collection.queries", { } rows, _) => rows.Queries(),
            ("statement-collection.stream", { } rows, _) => rows.QueryStream(),
            ("statement-collection.enumerate", { } rows, _) => rows.GetEnumerator(),
            ("statement-collection.statements", { } rows, _) => rows.Statements,
            _ => null
        };
        if (result is null) return false;
        recipes.Add(recipe);
        return true;
    }
}
