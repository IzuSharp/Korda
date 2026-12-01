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
        return call.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Execution" &&
            (operation, call.TargetMethod.OriginalDefinition.GetDocumentationCommentId()) is
            ("execution.execute", prefix + "Execute(Korda.Orm.DdlCommand,Korda.Orm.Execution.OrmSession)") or
            ("execution.execute-async", prefix + "ExecuteAsync(Korda.Orm.DdlCommand,Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)");
    }

    internal static StaticDdl? Prove(IOperation operand, KnownMethodMatcher matcher, out ScalarProblem? problem)
    {
        problem = new(operand, "ORMPC003", "The DDL command must have a proved builder and completion.");
        if (operand is not IInvocationOperation completion) return null;
        var (finish, finishError) = matcher.Match(completion.TargetMethod);
        if (finishError is not null) { problem = new(completion, finishError, "The DDL completion needs an exact binding."); return null; }
        if (finish!.OperationId != "public.d01.complete-command" || finish.ReplayRecipeId != "Korda.Orm.DdlOperations.ToCommand" ||
            completion.Arguments is not [{ Value: IInvocationOperation entry }]) return null;
        var (start, startError) = matcher.Match(entry.TargetMethod);
        if (startError is not null) { problem = new(entry, startError, "The DDL builder needs an exact binding."); return null; }
        if (start!.OperationId is not ("d01.entry.drop-table" or "d01.entry.drop-table-if-exists" or
            "d05.entry.drop-view" or "d05.entry.drop-view-if-exists") ||
            start.ReplayRecipeId != "Korda.Orm.Sql." + entry.TargetMethod.Name ||
            entry.Arguments is not [{ Parameter.Type.SpecialType: SpecialType.System_String } name]) return null;
        if (!name.Value.ConstantValue.HasValue)
        {
            problem = new(name.Value, "ORMPC004", "The DDL identifier needs a structural string constant.");
            return null;
        }
        if (name.Value.ConstantValue.Value is not string segment)
        {
            problem = new(name.Value, "ORMPC008", "A SQL identifier cannot be null.");
            return null;
        }
        problem = null;
        return new(entry, completion, segment, [start.ReplayRecipeId, finish.ReplayRecipeId]);
    }

    internal static CompiledSitePlan Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        MethodBinding endpoint, StaticDdl ddl, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        DdlCommand command;
        try
        {
            command = ddl.Entry.TargetMethod.Name switch
            {
                nameof(Sql.DropTable) => Sql.DropTable(ddl.Name).ToCommand(),
                nameof(Sql.DropTableIfExists) => Sql.DropTableIfExists(ddl.Name).ToCommand(),
                nameof(Sql.DropView) => Sql.DropView(ddl.Name).ToCommand(),
                nameof(Sql.DropViewIfExists) => Sql.DropViewIfExists(ddl.Name).ToCommand(),
                _ => throw new InvalidOperationException("Unknown closed DDL builder.")
            };
        }
        catch (ArgumentException error) when (error.Data["KordaCode"] is "KORM-SCOPE-002")
        {
            throw new ScalarValidationException(ddl.Entry, error);
        }
        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        foreach (var argument in terminal.Arguments)
            if (argument.ArgumentKind != ArgumentKind.DefaultValue && argument.Parameter!.Ordinal != 0) planner.TerminalArgument(argument);
        return SchemaCommandCompiler.CompileNonQuery(model, site, terminal, endpoint, planner, command.Node, ddl.Recipes,
            profile => SqlRenderer.Render(command, profile), profiles, rejected, token) with { Ddl = ddl };
    }
}
