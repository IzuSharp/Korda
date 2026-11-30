// SQL shape from jOOQ 3.21.10 SelectIsNull and SelectIsNotNull (Apache-2.0).
namespace Korda.Orm;

internal static class SelectNullTestWriter
{
    internal static void Write(SelectNullTestNode test, ISqlWriter writer)
    {
        string predicate = test.Negated ? " IS NOT NULL" : " IS NULL";
        if (test.Columns.Length == 1)
        {
            if (writer.Profile.Family == DatabaseFamily.Sqlite && !RelationalValidator.ProvesAtMostOne(test.Query, requireNonNullKeyValues: true))
                throw new KordaOrmException("KORM-DIALECT-006", "Select.IsNull", "SQLite requires a scalar cardinality proof.")
                    { Profile = writer.Profile };
            writer.Write("((");
            writer.Visit(test.Query, 0);
            writer.Write(")" + predicate + ")");
            return;
        }
        var alias = new ExpansionNames(test.Query).Take("__korda_null_test");
        writer.Write("(1 = (SELECT COUNT(*) FROM (");
        writer.Visit(test.Query, 0);
        writer.Write(") AS " + writer.Quote(new SqlName([alias])) + " WHERE ");
        for (int i = 0; i < test.Columns.Length; i++)
        {
            if (i != 0) writer.Write(" AND ");
            writer.Write(writer.Quote(new SqlName([alias, test.Columns[i]])) + predicate);
        }
        writer.Write("))");
    }
}
