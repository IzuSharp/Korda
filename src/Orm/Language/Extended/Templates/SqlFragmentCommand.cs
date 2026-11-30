namespace Korda.Orm;

/// <summary>A single declared nonreturning DML command and its frozen typed inputs.</summary>
public sealed class DeclaredSqlCommand : IStatementPart
{
    internal SqlFragmentCommandNode Node { get; }
    internal ParameterValues Captured { get; }
    SqlNode IStatementPart.StatementNode => Node;
    ParameterValues IStatementPart.StatementCaptures => Captured;
    /// <summary>Declared nonreturning DML produces no rowset.</summary>
    public ResultShape? DeclaredResult => null;
    internal DeclaredSqlCommand(SqlFragmentCommandNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

public sealed partial class SqlFragment
{
    /// <summary>Declares a single row-count INSERT, UPDATE or DELETE for its exact profile.</summary>
    public DeclaredSqlCommand AsCommand(bool allowAllRows = false)
    {
        if (node.CommandKind is not { } kind)
            throw new KordaOrmException("KORM-QUERY-002", "SqlFragment.AsCommand", "Expected a single nonreturning INSERT, UPDATE or DELETE.");
        if (kind is DeclaredDmlKind.Update or DeclaredDmlKind.Delete && !node.HasOuterWhere && !allowAllRows)
            throw new KordaOrmException("KORM-QUERY-003", "SqlFragment.AsCommand", "A declared UPDATE or DELETE requires outer WHERE or explicit all-row permission.");
        foreach (var child in node.Children) QueryValidator.ValidateExpression(child, [], [], "SqlFragment.AsCommand");
        return new(new(node, kind, allowAllRows), captured);
    }
}

public static partial class Sql
{
    /// <summary>Preserves trusted literal SQL without interpreting template braces or question-mark operators.</summary>
    public static SqlFragment Raw(SqlProfile profile, string text)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (text.Contains('\0')) throw new KordaOrmException("KORM-MODEL-001", "Sql.Raw", "NUL is invalid in SQL text.");
        return new(SqlFragmentLexer.Parse(profile, text, [], raw: true), ParameterValues.Empty);
    }

    /// <summary>Declares nonreturning DML from trusted text and ordered typed SQL parts.</summary>
    public static DeclaredSqlCommand Command(SqlProfile profile, string text, params SqlTemplatePart[] parts) =>
        Fragment(profile, text, parts).AsCommand();

    /// <summary>Declares nonreturning DML using typed fields for its ordered placeholders.</summary>
    public static DeclaredSqlCommand Command(SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)).AsCommand();
}
