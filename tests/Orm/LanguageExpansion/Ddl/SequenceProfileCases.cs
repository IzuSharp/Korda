using Korda.Orm;

internal static partial class RenderCases
{
    private static void WriteSequenceProfileFixtures(string directory)
    {
        var create = Sql.CreateSequenceIfNotExists("ddl_option_sequence").As(SqlTypes.Int16)
            .StartWith(3).IncrementBy(2).MinValue(1).MaxValue(11).Cache(2).Cycle().ToCommand();
        var defaults = Sql.CreateSequence("ddl_default_sequence").NoMinValue().NoMaxValue().NoCache().NoCycle().ToCommand();
        var alter = Sql.AlterSequenceIfExists("ddl_option_sequence").WithIncrementBy(Sql.Literal(1L))
            .WithMinValue(Sql.Literal(2L)).WithMaxValue(Sql.Literal(14L)).WithStartWith(Sql.Literal(4L))
            .WithCache(Sql.Literal(3L)).WithCycle(true).WithRestartWith(Sql.Literal(6L)).ToCommand();
        var reset = Sql.AlterSequence("ddl_option_sequence").WithNoMinValue(true).WithNoMaxValue(true)
            .WithNoCache(true).WithCycle(false).WithRestart(true).ToCommand();
        var drop = Sql.DropSequence("ddl_option_sequence").ToCommand();
        var dropIf = Sql.DropSequenceIfExists("ddl_default_sequence").ToCommand();
        var commands = new[] { create.Node, defaults.Node, alter.Node, reset.Node, drop.Node, dropIf.Node };
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            if (family is DatabaseFamily.PostgreSql or DatabaseFamily.MariaDb)
            {
                WriteOperations(directory, family + ".options.sql", commands, family);
                var bound = Sql.CreateSequence("s").StartWith(new Param<long>("n", SqlTypes.Int64)).ToCommand();
                Reject(family, bound.Node);
                Reject(family, Sql.AlterSequence("s").RestartWith(new Param<long>("n", SqlTypes.Int64)).ToCommand().Node);
            }
            else foreach (var n in commands) Reject(family, n);
        }
    }
}
