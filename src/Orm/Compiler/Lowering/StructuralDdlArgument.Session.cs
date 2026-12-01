using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralDdlArgument
{
    private bool TryReadSessionControl(IInvocationOperation call, out object? result)
    {
        result = null;
        var method = call.TargetMethod;
        if (method.ContainingType.Name is not ("Sql" or "RollbackStatement" or "ControlStatementModel") ||
            method.ContainingAssembly.Name != "Korda.Orm.Language") return false;
        var (binding, diagnostic) = matcher.Match(method);
        if (diagnostic == "ORMPC026")
            throw new Unproved(call, diagnostic, "The session statement requires an exact method binding.");
        if (binding?.ReplayRecipeId is not { } recipe || binding.SemanticRecipeId != recipe ||
            recipe != method.ContainingType.ToDisplayString() + "." + method.Name ||
            !(binding.OperationId?.StartsWith("r02.", StringComparison.Ordinal) == true ||
              !binding.ReceiverOperations.IsEmpty && method.ContainingType.Name == nameof(ControlStatementModel))) return false;
        object? instance = call.Instance is { } source ? Read(source, source.Type!) : null;
        object?[] args = new object?[method.Parameters.Length];
        foreach (var argument in call.Arguments)
            args[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);

        string? operation = binding.OperationId;
        if (operation is null && args[0] is SqlStatement { Node: ControlStatementNode command })
        {
            string? receiver = command.Operation switch
            {
                ControlStatementKind.Savepoint => "savepoint",
                ControlStatementKind.ReleaseSavepoint => "releasesavepoint",
                ControlStatementKind.Set or ControlStatementKind.SetLocal => "setcommand",
                _ => null
            };
            operation = binding.ReceiverOperations.SingleOrDefault(r => r.ReceiverKind == receiver)?.OperationId;
            if (operation is null) throw new Unproved(call, "ORMPC008", "This statement does not have the requested name operand.");
        }
        result = (operation, instance, args) switch
        {
            ("r02.entry.start-transaction", _, []) => Sql.StartTransaction(),
            ("r02.entry.commit", _, []) => Sql.Commit(),
            ("r02.entry.rollback", _, []) => Sql.Rollback(),
            ("r02.entry.savepoint", _, [SqlName name]) => Sql.Savepoint(name),
            ("r02.entry.savepoint", _, [string name]) => Sql.Savepoint(name),
            ("r02.entry.release-savepoint", _, [SqlName name]) => Sql.ReleaseSavepoint(name),
            ("r02.entry.release-savepoint", _, [string name]) => Sql.ReleaseSavepoint(name),
            ("r02.entry.set-catalog", _, [SqlName name]) => Sql.SetCatalog(name),
            ("r02.entry.set-catalog", _, [string name]) => Sql.SetCatalog(name),
            ("r02.entry.set-schema", _, [SqlName name]) => Sql.SetSchema(name),
            ("r02.entry.set-schema", _, [string name]) => Sql.SetSchema(name),
            ("r02.rollback-to-savepoint.to-savepoint", RollbackStatement statement, [SqlName name]) => statement.ToSavepoint(name),
            ("r02.rollback-to-savepoint.to-savepoint", RollbackStatement statement, [string name]) => statement.ToSavepoint(name),
            ("r02.entry.set", _, [SqlName name, IFieldPayload value]) => Sql.Setting(name, value, local: false),
            ("r02.entry.set-local", _, [SqlName name, IFieldPayload value]) => Sql.Setting(name, value, local: true),
            ("r02.model.setschema.schema", _, [SqlStatement statement]) => statement.GetSchema(),
            ("r02.model.setcatalog.catalog", _, [SqlStatement statement]) => statement.GetCatalog(),
            ("r02.model.setcommand.local", _, [SqlStatement statement]) => statement.GetLocal(),
            ("r02.model.setcommand.value", _, [SqlStatement statement]) => statement.GetValue(),
            ("r02.model.rollback.tosavepoint", _, [SqlStatement statement]) => statement.GetToSavepoint(),
            ("r02.model.setcommand.name" or "r02.model.savepoint.name" or "r02.model.releasesavepoint.name",
                _, [SqlStatement statement]) => statement.GetName(),
            ("r02.model.setschema.schema.replace", _, [SqlStatement statement, SqlName name]) => statement.WithSchema(name),
            ("r02.model.setcatalog.catalog.replace", _, [SqlStatement statement, SqlName name]) => statement.WithCatalog(name),
            ("r02.model.rollback.tosavepoint.replace", _, [SqlStatement statement, SqlName name]) => statement.WithToSavepoint(name),
            ("r02.model.rollback.tosavepoint.replace", _, [SqlStatement statement, null]) => statement.WithToSavepoint(null),
            ("r02.model.setcommand.local.replace", _, [SqlStatement statement, bool local]) => statement.WithLocal(local),
            ("r02.model.setcommand.value.replace", _, [SqlStatement statement, IFieldPayload value]) => ControlStatementModel.WithFieldValue(statement, value),
            ("r02.model.setcommand.name.replace" or "r02.model.savepoint.name.replace" or "r02.model.releasesavepoint.name.replace",
                _, [SqlStatement statement, SqlName name]) => statement.WithName(name),
            _ => throw new Unproved(call, "ORMPC004", "The session statement requires closed operands with their declared types.")
        };
        recipes.Add(recipe);
        return true;
    }
}
