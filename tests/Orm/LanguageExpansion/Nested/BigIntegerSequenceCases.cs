using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using Korda.Orm;

internal static class BigIntegerSequenceCases
{
    internal static void Run(string output, string profiles)
    {
        var name = Sql.Name("wide_seq");
        SqlSequence<BigInteger> sequence = Sql.Sequence(name);
        var nullable = Sql.Sequence(name, SqlTypes.NullableDecimalInteger);
        var next = sequence.NextVal();
        var current = nullable.CurrVal();
        var query = sequence.NextVals(Sql.Literal(2));
        if (sequence.Type != SqlTypes.DecimalInteger || Sql.Sequence<BigInteger>(name).Type != sequence.Type ||
            next.TypeDescriptor != SqlTypes.DecimalInteger.Descriptor || current.TypeDescriptor != SqlTypes.NullableDecimalInteger.Descriptor ||
            query.Projection.Shape.Columns[0].Type != next.TypeDescriptor ||
            next.Node is not SequenceValueNode { Action: SequenceAction.Next, Volatility: SqlVolatility.Volatile } ||
            next.Captured != ParameterValues.Empty || current.Captured != ParameterValues.Empty)
            throw new InvalidOperationException("A named sequence must retain its exact declared reader and volatility.");

        var ddl = Sql.CreateSequence(sequence).StartWith(-9_007_199_254_740_993L);
        if (!ReferenceEquals(ddl.GetSequence(SqlTypes.DecimalInteger), sequence) ||
            ddl.GetStartWith()?.Type != SqlTypes.Int64.Descriptor)
            throw new InvalidOperationException("Sequence scalar arguments must retain their physical integral type.");

        var pgProfile = LoadProfile(profiles, "postgresql-18");
        var mariaProfile = LoadProfile(profiles, "mariadb-11.8");
        var pg = new Leaf(DatabaseFamily.PostgreSql, pgProfile);
        var maria = new Leaf(DatabaseFamily.MariaDb, mariaProfile);
        Reject(() => new Leaf(DatabaseFamily.PostgreSql, pgProfile with { Rules = null }).Render(next.Node));
        Reject(() => maria.Render(sequence.CurrVal().Node));
        Reject(() => new Leaf(DatabaseFamily.Sqlite).Render(next.Node));
        Reject(() => new Leaf(DatabaseFamily.MySql).Render(next.Node));
        var pgNext = pg.Render(next.Node);
        var pgCurrent = pg.Render(sequence.CurrVal().Node);
        File.WriteAllText(Path.Combine(output, "wide-pg.sql"),
            "CREATE TEMP SEQUENCE wide_seq AS BIGINT MINVALUE -9223372036854775808 START WITH -9007199254740993;\n" +
            $"SELECT {pgNext}; SELECT pg_typeof({pgCurrent}), {pgCurrent}; " +
            "ALTER SEQUENCE wide_seq RESTART WITH 9223372036854775806;\n" + pg.Render(query.Node) + ";");
        var mariaNext = maria.Render(next.Node);
        var mariaPrevious = maria.Render(current.Node);
        var many = maria.Render(query.Node);
        File.WriteAllText(Path.Combine(output, "wide-maria-rows.sql"),
            "USE mysql; CREATE TEMPORARY SEQUENCE wide_seq AS BIGINT UNSIGNED MINVALUE 1 MAXVALUE 18446744073709551614 START WITH 9223372036854775810; " +
            many + "; SELECT " + mariaPrevious + ";");
        File.WriteAllText(Path.Combine(output, "wide-maria.sql"),
            "USE mysql; CREATE TEMPORARY SEQUENCE wide_seq AS BIGINT MINVALUE -9223372036854775807 START WITH -9007199254740993;\n" +
            $"SELECT {mariaPrevious}; SELECT {mariaNext}; SELECT {mariaPrevious}; DROP TEMPORARY SEQUENCE wide_seq;\n" +
            "CREATE TEMPORARY SEQUENCE wide_seq AS BIGINT UNSIGNED MINVALUE 1 MAXVALUE 18446744073709551614 START WITH 9223372036854775810;\n" +
            $"SELECT {mariaPrevious}; SELECT {mariaNext}; SELECT {mariaPrevious};");
    }

    private static SqlProfile LoadProfile(string directory, string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, file + ".json")));
        var domain = document.RootElement.GetProperty("ProfileDomain");
        string Text(string key) => domain.GetProperty(key).GetString()!;
        var settings = domain.GetProperty("RequiredSettings").EnumerateObject().ToImmutableDictionary(pair => pair.Name,
            pair => pair.Value.ValueKind == JsonValueKind.Array ? pair.Value[0].GetString()! : pair.Value.GetString()!);
        return new SqlProfile(Enum.Parse<DatabaseFamily>(Text("Family")), Version.Parse(Text("MinimumVersion")),
            Version.Parse(Text("MaximumExclusive")), Enum.Parse<PlaceholderStyle>(Text("Placeholders")), settings) { Rules = new SequenceRules() };
    }

    private sealed class SequenceRules : IDialectRules
    {
        public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => ExpansionCatalog.Describe(profile);
        public SqlNode Lower(SqlNode root, SqlProfile profile) => throw new NotSupportedException();
        public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence) => throw new NotSupportedException();
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { return; }
        throw new InvalidOperationException("The sequence expression lacks the required profile or NULL semantics.");
    }
}
