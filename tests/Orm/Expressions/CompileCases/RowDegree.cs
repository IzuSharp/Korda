using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compilation;

namespace ExpressionConsumer;

internal class InvalidUse
{
    internal void Check(Field<int> f)
    {
        _ = Sql.Row(f, f).Eq(Sql.Row(f, f, f));
    }
}
