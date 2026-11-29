namespace Korda.Orm;

/// <summary>A typed SQL command that can occupy one independent entry in a statement collection.</summary>
public interface IStatementPart
{
    internal SqlNode StatementNode { get; }
    internal ParameterValues StatementCaptures { get; }
    /// <summary>The declared row shape when this command returns rows.</summary>
    ResultShape? DeclaredResult { get; }
}
