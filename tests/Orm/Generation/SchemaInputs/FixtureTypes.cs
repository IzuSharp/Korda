using Korda.Orm;

namespace SchemaFixture;

internal static class FixtureTypes
{
    internal static SqlType<long> Required => SqlTypes.Int64;
    private static SqlType<long> Inaccessible => SqlTypes.Int64;
}
