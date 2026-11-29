namespace Korda.Orm;

internal static class TableSampleWriter
{
    internal static void Write(RelationDecorationNode table, ISqlWriter writer)
    {
        var sample = table.Sample!;
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw ExpansionSelect.Unsupported(writer.Profile, writer.Profile.Family == DatabaseFamily.MySql
                ? "table.sample.secondary-engine" : "table.sample.syntax");
        if (table.Source is not TableNode || sample.Unit == SampleSizeType.Rows)
            throw ExpansionSelect.Unsupported(writer.Profile, "table.sample.physical-percent");
        writer.Visit(table.Source, 0);
        writer.Write(sample.Method == SampleMethod.System ? " TABLESAMPLE SYSTEM (" : " TABLESAMPLE BERNOULLI (");
        writer.Visit(sample.Size, 0);
        writer.Write(")");
        if (sample.Seed is not null)
        {
            writer.Write(" REPEATABLE (");
            writer.Visit(sample.Seed, 0);
            writer.Write(")");
        }
    }
}
