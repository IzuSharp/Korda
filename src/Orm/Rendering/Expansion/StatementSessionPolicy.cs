namespace Korda.Orm;

// Design precompile-coverage §4.1. Runtime and compiled plans retain this preflight
// independently of the SQL text and the physical count a provider returns.
internal static class StatementSessionPolicy
{
    internal static StatementSessionRequirement Classify(SqlNode node, SqlProfile profile)
    {
        if (node is StatementBlockNode block)
        {
            if (profile.Family != DatabaseFamily.PostgreSql) return StatementSessionRequirement.DriverOnly;
            var requirement = StatementSessionRequirement.None;
            foreach (var statement in block.Statements)
            {
                var child = statement switch
                {
                    ControlStatementNode or StatementBlockNode => Classify(statement, profile),
                    // PostgreSQL CTAS, CREATE VIEW and non-returning INSERT SELECT participate in the caller's transaction.
                    DdlCommandNode { Verb: DdlVerb.Create, Object: DdlObject.Table, Actions: [DefineTable { As: not null }] }
                        or DdlCommandNode { Verb: DdlVerb.Create, Object: DdlObject.View, Actions: [DefineView { As: not null }] }
                        or InsertNode { Source: QuerySource, Returning: null }
                        when HasKnownEffects(statement) => StatementSessionRequirement.None,
                    _ => StatementSessionRequirement.DriverOnly
                };
                if (child > requirement) requirement = child;
            }
            return requirement;
        }
        if (node is not ControlStatementNode control) return StatementSessionRequirement.None;
        return control.Operation switch
        {
            ControlStatementKind.StartTransaction or ControlStatementKind.Commit or ControlStatementKind.Rollback =>
                StatementSessionRequirement.DriverOnly,
            ControlStatementKind.Savepoint or ControlStatementKind.ReleaseSavepoint or ControlStatementKind.RollbackToSavepoint =>
                StatementSessionRequirement.CallerSavepoints,
            ControlStatementKind.SetSchema or ControlStatementKind.SetCatalog or ControlStatementKind.NullStatement =>
                StatementSessionRequirement.None,
            ControlStatementKind.Set or ControlStatementKind.SetLocal
                when profile.Family == DatabaseFamily.PostgreSql && control.Name!.Segments is [var name] &&
                    string.Equals(name, "application_name", StringComparison.OrdinalIgnoreCase) =>
                control.Operation == ControlStatementKind.SetLocal
                    ? StatementSessionRequirement.CallerTransaction : StatementSessionRequirement.None,
            _ => StatementSessionRequirement.DriverOnly
        };
    }

    private static bool HasKnownEffects(SqlNode node) =>
        node is not (SqlFragmentNode or NamedFunctionNode or TableFunctionNode { Operation: TableFunctionKind.Named }) &&
            QueryExpressions.Children(node).All(HasKnownEffects);

    internal static void WriteFingerprintSuffix(BinaryWriter writer, StatementSessionRequirement requirement)
    {
        if (!Enum.IsDefined(requirement)) throw Diagnostics.Conflict();
        ReadOnlySpan<byte> domain = "statement-session-v1"u8;
        writer.Write((uint)domain.Length);
        writer.Write(domain);
        writer.Write((byte)requirement);
    }
}
