namespace Korda.Orm.Compiler.Model;

internal sealed record CompiledStatement(SqlNode StatementNode, ResultShape DeclaredResult) : IStatementPart
{
    public ParameterValues StatementCaptures => ParameterValues.Empty;
}
