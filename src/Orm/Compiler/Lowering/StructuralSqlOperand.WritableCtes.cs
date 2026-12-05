using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal static ClosedMutationCommand? ReadWritableCommand(IInvocationOperation call, KnownMethodMatcher matcher, out string diagnostic)
    {
        diagnostic = "ORMPC004";
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes) { ReadProjectedColumns = ContainsWriteSource(call, matcher) || call.Descendants().Any(IsReturningCommand) };
        try
        {
            if (reader.Read(call, call.Type!) is not Mutation body || !ReferenceEquals(body.Captured, ParameterValues.Empty)) return null;
            return new(call, body, [.. reader.TableReads], recipes.ToImmutable())
            {
                StructuralRelationCount = ids.Used,
                ReceiverOperations = reader.ReceiverOperations.ToImmutable()
            };
        }
        catch (Unproved failure) { diagnostic = failure.Problem.Code; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { diagnostic = "ORMPC008"; }
        return null;
    }

    private bool TryReadWritableCte(IOperation source, out object? result)
    {
        result = null;
        if (source is IPropertyReferenceOperation { Instance: { } owner, Property.GetMethod: { } getter } &&
            matcher.Match(getter).Binding is { OperationId: "cte.model.returning-body", ReplayRecipeId: { } read })
        {
            if (Read(owner, owner.Type!) is not CteQueryBody<object> { Returning: { } command })
                throw new Unproved(source, "ORMPC004", "The CTE body must be a returning command.");
            recipes.Add(read);
            result = command;
            return true;
        }
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding)
            return false;
        var method = call.TargetMethod;
        if (binding.ResultRuleId == "mutation.returning.fixed")
        {
            var args = Arguments();
            if (args is not [Mutation command, ..] || args.Skip(1).Any(arg => arg is not IField)) return false;
            var kind = command.Node switch { InsertNode => "insert", UpdateNode => "update", DeleteNode => "delete", _ => null };
            if (kind is null) return false;
            RecordReceiverOperation(binding, call, kind);
            var projection = QueryProjection.Create<object>([.. args.Skip(1).Cast<IField>()], ordinalAliases: args.Length > 2);
            result = command.Returning(projection);
        }
        else if (binding.ResultRuleId == "cte.mutation-body")
        {
            object? receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
            var args = Arguments();
            result = (method.Name, receiver, args) switch
            {
                (nameof(Sql.Cte), _, [string name, ReturningMutation<object> body]) => Sql.Cte(name, body),
                (nameof(DmlOperations.With), _, [InsertBuilder insert, Cte[] ctes]) => insert.With(ctes),
                (nameof(DmlOperations.With), _, [UpdateBuilder update, Cte[] ctes]) => update.With(ctes),
                (nameof(DmlOperations.With), _, [DeleteBuilder delete, Cte[] ctes]) => delete.With(ctes),
                (nameof(DmlOperations.With), _, [ReturningMutation<object> returning, Cte[] ctes]) => returning.With(ctes),
                (nameof(InsertRowsN.With), InsertBuilder insert, [Cte[] ctes]) => insert.With(ctes),
                (nameof(MutationModel.GetInsert), _, [ReturningMutation<object> returning]) => returning.GetInsert(),
                (nameof(MutationModel.GetUpdate), _, [ReturningMutation<object> returning]) => returning.GetUpdate(),
                (nameof(MutationModel.GetDelete), _, [ReturningMutation<object> returning]) => returning.GetDelete(),
                (nameof(MutationModel.WithInsert), _, [ReturningMutation<object> returning, InsertBuilder body]) => returning.WithInsert(body),
                (nameof(MutationModel.WithUpdate), _, [ReturningMutation<object> returning, UpdateBuilder body]) => returning.WithUpdate(body),
                (nameof(MutationModel.WithDelete), _, [ReturningMutation<object> returning, DeleteBuilder body]) => returning.WithDelete(body),
                _ => null
            };
        }
        else if (binding.ResultRuleId == "insert.closed-rows" && method.Name == nameof(InsertRowsN.AsInsert) &&
            call.Instance is IInvocationOperation wrapping && matcher.Match(wrapping.TargetMethod).Binding?.ResultRuleId == "cte.mutation-body")
            result = Read(wrapping, wrapping.Type!);
        else if (method.ReturnType.ContainingAssembly?.Name is "Korda.Orm.Contracts" or "Korda.Orm.Language" &&
            (method.ReturnType.Name is nameof(InsertBuilder) or nameof(UpdateBuilder) or nameof(DeleteBuilder) or nameof(MergeBuilder) ||
             method.ReturnType.Name.StartsWith("InsertRows", StringComparison.Ordinal)))
        {
            var proof = NameInspectionLiteral.ReadClosedMutationCommand(call, matcher, out var diagnostic);
            if (proof is not { Values: null, AssignmentGroups.IsEmpty: true })
            {
                if (diagnostic == "ORMPC008") throw new Unproved(call, diagnostic, "The mutation declaration is invalid.");
                return false;
            }
            TableReads.AddRange(proof.Reads);
            recipes.AddRange(proof.Recipes);
            result = proof.Mutation;
            return true;
        }
        if (result is null) return false;
        recipes.Add(binding.ReplayRecipeId!);
        IncludesStructuralQuery = true;
        return true;

        object?[] Arguments()
        {
            var values = new object?[method.Parameters.Length];
            foreach (var arg in call.Arguments)
            {
                var parameter = arg.Parameter!;
                values[parameter.Ordinal] = parameter.Ordinal == 0 && binding.ResultRuleId == "mutation.returning.fixed" &&
                    TryReadBoundMutation(arg.Value, out var command) ? command : Read(arg.Value, parameter.Type);
            }
            return values;
        }
    }
}
