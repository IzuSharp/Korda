using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralDdlArgument
{
    internal SqlStatement? ProveStatement(IInvocationOperation call, out ScalarProblem? problem)
    {
        try
        {
            if (Read(call, call.Type!) is SqlStatement statement)
            {
                problem = null;
                return statement;
            }
            problem = new(call, "ORMPC003", "The statement requires a proved construction.");
        }
        catch (Unproved failure) { problem = failure.Problem; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            problem = new(call, "ORMPC008", error.Message);
        }
        return null;
    }

    private bool TryReadControl(IOperation input, out object? result)
    {
        result = null;
        if (input is IInvocationOperation session && TryReadSessionControl(session, out result)) return true;
        if (input is IPropertyReferenceOperation { Instance: { } source, Property.GetMethod: { } getter } &&
            getter.ContainingType.ToDisplayString() == "Korda.Orm.SqlBlock" &&
            matcher.Match(getter).Binding is { OperationId: "r03.block.statements", ReplayRecipeId: "Korda.Orm.SqlBlock.get_Statements" } inspect)
        {
            if (Read(source, source.Type!) is not SqlBlock block) return false;
            recipes.Add(inspect.ReplayRecipeId);
            result = block.Statements;
            return true;
        }
        if (input is not IInvocationOperation call || call.TargetMethod.Name is not
            ("Begin" or "NullStatement" or "Statement" or "ToCommand" or "DeleteFrom" or "Where")) return false;
        var (binding, diagnostic) = matcher.Match(call.TargetMethod);
        if (diagnostic == "ORMPC026") throw new Unproved(call, diagnostic, "The structural statement binding must match its compiler identity.");
        if (binding?.ReplayRecipeId is not { } recipe) return false;
        if (binding.OperationId == "public.d01.complete-command" && recipe == "Korda.Orm.DdlOperations.ToCommand" &&
            call.Arguments is [{ Value: IInvocationOperation builder }])
        {
            var proved = StaticDdlCompiler.Builder(builder, matcher, recipes, this, out var failure);
            if (proved is null) throw new Unproved(failure!.Origin, failure.Code, failure.Reason);
            result = proved.Complete();
        }
        else
        {
            if (recipe is not ("Korda.Orm.Sql.Begin" or "Korda.Orm.Sql.NullStatement" or "Korda.Orm.Sql.Statement" or
                "Korda.Orm.Sql.DeleteFrom" or "Korda.Orm.DmlOperations.Where")) return false;
            if (recipe == "Korda.Orm.DmlOperations.Where" && binding.OperationId != "delete.where") return false;
            object?[] args = new object?[call.TargetMethod.Parameters.Length];
            foreach (var argument in call.Arguments)
                args[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            result = (binding.OperationId, args) switch
            {
                ("public.r03.block.null-statement", []) => Sql.NullStatement(),
                ("r03.entry.begin", [SqlStatement[] items]) => Sql.Begin(items),
                ("r03.entry.begin", [IEnumerable<SqlStatement> items]) => Sql.Begin(items),
                ("public.r03.block.statement", [DdlCommand command]) => Sql.Statement(command),
                ("public.r03.block.statement", [Mutation mutation]) => Sql.Statement(mutation),
                ("delete.target", [Table table]) => Sql.DeleteFrom(table),
                ("delete.where", [DeleteBuilder mutation, Condition condition]) => mutation.Where(condition),
                _ => null
            };
            if (result is null)
                throw new Unproved(call, "ORMPC004", "The statement needs closed, typed operands.");
        }
        recipes.Add(recipe);
        return true;
    }
}
