using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class StaticDdlCompiler
{
    internal static bool IsTerminal(IInvocationOperation call, string? operation)
    {
        const string prefix = "M:Korda.Orm.Execution.DdlExecutionExtensions.";
        const string statements = "M:Korda.Orm.Execution.SqlStatementExecutionExtensions.";
        return call.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Execution" &&
            (operation, call.TargetMethod.OriginalDefinition.GetDocumentationCommentId()) is
            ("execution.execute", prefix + "Execute(Korda.Orm.DdlCommand,Korda.Orm.Execution.OrmSession)") or
            ("execution.execute-async", prefix + "ExecuteAsync(Korda.Orm.DdlCommand,Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)") or
            ("execution.execute", statements + "Execute(Korda.Orm.SqlStatement,Korda.Orm.Execution.OrmSession)") or
            ("execution.execute-async", statements + "ExecuteAsync(Korda.Orm.SqlStatement,Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)");
    }

    internal static StaticDdl? Prove(IOperation operand, KnownMethodMatcher matcher, out ScalarProblem? problem)
    {
        problem = new(operand, "ORMPC003", "The DDL command must have a proved builder and completion.");
        if (operand is IConversionOperation { OperatorMethod: null, Conversion: { IsReference: true, IsImplicit: true } } cast)
            operand = cast.Operand;
        if (operand is not IInvocationOperation completion) return null;
        var (finish, finishError) = matcher.Match(completion.TargetMethod);
        if (finishError is not null) { problem = new(completion, finishError, "The DDL completion needs an exact binding."); return null; }
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var relations = new RelationId.AllocationScope();
        var operands = new StructuralSqlOperand(matcher, recipes) { CaptureDdlParameters = true };
        if (finish!.ResultRuleId == "query.select-command" && finish.OperationId == "select.into-command")
        {
            var destination = operands.SelectInto(completion, out problem);
            return destination is null ? null : new(completion, destination, recipes.ToImmutable(), relations.Used, [.. operands.TableReads]) { InlineParameters = [.. operands.InlineParameters] };
        }
        if (finish.ResultRuleId == "statement.part" || finish.OperationId == "statement-collection.block")
        {
            var statement = operands.ProveStatement(completion, out problem);
            return statement is null ? null : new(completion, statement, recipes.ToImmutable(), relations.Used, [.. operands.TableReads]) { InlineParameters = [.. operands.InlineParameters] };
        }
        if (finish.OperationId != "public.d01.complete-command" || finish.ReplayRecipeId != "Korda.Orm.DdlOperations.ToCommand" ||
            completion.Arguments is not [{ Value: IInvocationOperation builder }]) return null;

        var result = Builder(builder, matcher, recipes, operands, out problem);
        if (result is null) return null;
        try
        {
            var command = result.Complete();
            recipes.Add(finish.ReplayRecipeId);
            return new(completion, command, recipes.ToImmutable(), relations.Used, [.. operands.TableReads])
                { ReceiverOperations = operands.ReceiverOperations.ToImmutable(), InlineParameters = [.. operands.InlineParameters] };
        }
        catch (KordaOrmException error)
        {
            problem = new(completion, "ORMPC008", error.Message);
            return null;
        }
    }

    internal static StructuralDdlBuilder? Builder(IInvocationOperation call, KnownMethodMatcher matcher,
        ImmutableArray<string>.Builder recipes, StructuralSqlOperand operands, out ScalarProblem? problem)
    {
        var (binding, diagnostic) = matcher.Match(call.TargetMethod);
        problem = new(call, diagnostic ?? "ORMPC003", "The DDL builder needs a proved structural recipe.");
        if (diagnostic is not null || binding is not { ResultRuleId: "ddl.builder" or "ddl.typed-builder" or "ddl.mapped-view" or "ddl.sequence-parameter" } ||
            binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != call.TargetMethod.ContainingType.ToDisplayString() + "." + call.TargetMethod.Name) return null;
        bool entry = binding.ReceiverRole == ReceiverRole.None;
        if (!entry && binding.ReceiverRole != ReceiverRole.DdlBuilder) return null;
        StructuralDdlBuilder? parent = null;
        var values = new object?[call.Arguments.Length - (entry ? 0 : 1)];
        foreach (var argument in call.Arguments)
        {
            int ordinal = argument.Parameter!.Ordinal;
            if (ordinal == 0 && !entry)
            {
                if (argument.Value is not IInvocationOperation receiver) return null;
                parent = Builder(receiver, matcher, recipes, operands, out problem);
                if (parent is null) return null;
            }
            else if (!operands.TryRead(argument, out values[ordinal - (entry ? 0 : 1)], out problem))
                return null;
        }
        try
        {
            if (parent is not null && binding.OperationId is null && call.TargetMethod.ContainingType.Name == nameof(DdlModel))
            {
                if (!binding.ReceiverOperations.Any(route => route.ReceiverKind == parent.ModelKind))
                {
                    problem = new(call, "ORMPC004", "The DDL model has no reviewed operation for this receiver.");
                    return null;
                }
                operands.RecordReceiverOperation(binding, call, parent.ModelKind);
                var updated = (StructuralDdlBuilder)parent.InvokeModelMember(call.TargetMethod.Name, values)!;
                recipes.Add(binding.ReplayRecipeId);
                problem = null;
                return updated;
            }
            string? operation = binding.OperationId;
            if (operation is null && parent?.Receiver is DdlBuilder<Ddl.Alter, Ddl.Table> alter &&
                alter.Node.Actions is [PendingDdlSelection pending])
            {
                string? receiver = pending.Selection switch
                {
                    DdlSelection.AlterColumn => "alter-column",
                    DdlSelection.ChangeColumn => "change-column",
                    DdlSelection.RenameColumn => "rename-column",
                    DdlSelection.RenameConstraint => "rename-constraint",
                    DdlSelection.RenameIndex => "rename-index",
                    _ => null
                };
                operation = binding.ReceiverOperations.SingleOrDefault(route => route.ReceiverKind == receiver)?.OperationId;
            }
            if (operation is null)
            {
                problem = new(call, "ORMPC008", "The selected DDL action cannot apply this operation.");
                return null;
            }
            var result = binding.ResultRuleId == "ddl.typed-builder"
                ? StructuralDdlBuilder.Typed(call, parent?.Receiver, values) as StructuralDdlBuilder
                : entry ? StructuralDdlBuilder.Start(operation, values) : parent!.Apply(operation, values);
            if (result is null) { problem = new(call, "ORMPC026", "The bound DDL operation has no matching builder recipe."); return null; }
            recipes.Add(binding.ReplayRecipeId);
            problem = null;
            return result;
        }
        catch (StructuralSqlOperand.Unproved failure)
        {
            problem = failure.Problem;
            return null;
        }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        {
            problem = new(call, "ORMPC008", error.Message);
            return null;
        }
    }

    internal static CompiledSitePlan Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        MethodBinding endpoint, StaticDdl ddl, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        var command = ddl.Command;
        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        foreach (var argument in terminal.Arguments)
            if (argument.ArgumentKind != ArgumentKind.DefaultValue && argument.Parameter!.Ordinal != 0) planner.TerminalArgument(argument);
        return SchemaCommandCompiler.CompileNonQuery(model, site, terminal, endpoint, planner, command.StatementNode, ddl.Recipes,
            profile => command is SqlStatement statement ? SqlRenderer.Render(statement, profile) : SqlRenderer.Render((DdlCommand)command, profile),
            profiles, rejected, token) with { Ddl = ddl };
    }
}
