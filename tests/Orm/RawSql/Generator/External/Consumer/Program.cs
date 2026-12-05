using System.Runtime.CompilerServices;
using ExternalFixtures;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;

if (RuntimeFeature.IsDynamicCodeSupported)
    throw new InvalidOperationException("Run the published Native AOT consumer.");

await using var session = await SqliteSession.OpenAsync("Data Source=:memory:");
// The consumer has no Raw parameter call site. Each binder must come from a referenced producer.
Func<string, object?, CommandOptions?, int> read = session.QuerySingle<int>;
Check(new OnlyFromA(17), 17);
Check(new OnlyFromB(23), 23);
Check(new Arguments(41), 41);

void Check(object arguments, int expected)
{
    int actual = read("SELECT @Id", arguments, null);
    if (actual != expected)
        throw new InvalidOperationException($"Expected {expected} from the external binder, got {actual}.");
}
