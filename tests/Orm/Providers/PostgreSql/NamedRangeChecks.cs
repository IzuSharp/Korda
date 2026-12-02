using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;
using NpgsqlTypes;

internal static class NamedRangeChecks
{
    private const string Codec = "postgresql.range.registered-subtype.v1";

    private static PostgresTypeDeclaration<NpgsqlRange<T>> Type<T>(string name, SqlType<T> element) where T : struct =>
        Sql.PostgresRange<NpgsqlRange<T>,T>(Sql.Name("korda_range_fixture", name), element, Codec, value => value);

    internal static async Task Verify(string connectionString)
    {
        var second = Type("another_amount", SqlTypes.Decimal);
        var wrong = Type("wrong_subtype", SqlTypes.Decimal);
        var ranges = new[] {
            PostgreSqlRangeMapping.Create(Type("small_value", SqlTypes.Int32)), PostgreSqlRangeMapping.Create(Type("big_value", SqlTypes.Int64)),
            PostgreSqlRangeMapping.Create(Type("amount", SqlTypes.Decimal)), PostgreSqlRangeMapping.Create(Type("day", SqlTypes.Date)),
            PostgreSqlRangeMapping.Create(Type("wall", SqlTypes.Timestamp)), PostgreSqlRangeMapping.Create(Type("instant", SqlTypes.TimestampTz)),
            PostgreSqlRangeMapping.Create(second), PostgreSqlRangeMapping.Create(wrong)
        };
        try
        {
            new NpgsqlSlimDataSourceBuilder(connectionString).EnableKordaRanges(ranges[0], ranges[0]);
            throw new InvalidDataException("Duplicate qualified range registrations were accepted.");
        }
        catch (ArgumentException) { }
        using var source = new NpgsqlSlimDataSourceBuilder(connectionString).EnableExtraConversions().EnableKordaRanges(ranges).Build();
        using var connection = source.OpenConnection();
        await using var transaction = await connection.BeginTransactionAsync();
        using var command = connection.CreateCommand();
        // An explicitly named range must retain its DataTypeName, even in the system schema.
        var qualified = Sql.PostgresRange<NpgsqlRange<int>,int>(Sql.Name("pg_catalog", "korda_test_range"),
            SqlTypes.Int32, Codec, value => value);
        var qualifiedCatalog = PostgreSqlRangeMapping.Create(qualified).Register(
            new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs)).Build();
        var qualifiedServices = new PostgreSqlServices(PostgreSqlProfile.Create(), qualifiedCatalog);
        var namedParameter = qualifiedServices.Parameters.Create(command, qualified.Type, NpgsqlRange<int>.Empty,
            new(default, -1, 0, "", qualified.Type.Descriptor));
        if (namedParameter is not NpgsqlParameter { DataTypeName: "pg_catalog.korda_test_range" })
            throw new InvalidDataException("The registered range name was replaced by an inferred driver type.");
        command.Transaction = transaction;
        command.CommandText = """
            CREATE SCHEMA korda_range_fixture;
            CREATE TYPE korda_range_fixture.small_value AS RANGE (subtype = int4);
            CREATE TYPE korda_range_fixture.big_value AS RANGE (subtype = int8);
            CREATE TYPE korda_range_fixture.amount AS RANGE (subtype = numeric);
            CREATE TYPE korda_range_fixture.day AS RANGE (subtype = date);
            CREATE TYPE korda_range_fixture.wall AS RANGE (subtype = timestamp);
            CREATE TYPE korda_range_fixture.instant AS RANGE (subtype = timestamptz);
            CREATE TYPE korda_range_fixture.another_amount AS RANGE (subtype = numeric);
            CREATE TYPE korda_range_fixture.wrong_subtype AS RANGE (subtype = date);
            """;
        command.ExecuteNonQuery();
        connection.ReloadTypes();
        var profile = PostgreSqlProfile.Create();
        await using (var without = OrmSession.Borrow(connection, profile, new PostgreSqlServices(profile, PostgreSqlServices.DefaultCodecs), transaction))
        {
            try { _ = NamedRangeQueries.Numeric(NpgsqlRange<decimal>.Empty, without); throw new InvalidDataException("Unregistered SQL range was bound."); }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        }
        var builder = new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs);
        foreach (var mapping in ranges) mapping.Register(builder);
        var services = new PostgreSqlServices(profile, builder.Build());
        await using var session = OrmSession.Borrow(connection, profile, services, transaction);
        Values(17, 24, NamedRangeQueries.Int32, NamedRangeQueries.OptionalInt32, NamedRangeQueries.Int32Contains);
        Values(42L, 4200000000, NamedRangeQueries.Int64, NamedRangeQueries.OptionalInt64, NamedRangeQueries.Int64Contains);
        Values(2.000000000000000000001m, 3.75m, NamedRangeQueries.Numeric, NamedRangeQueries.OptionalNumeric, NamedRangeQueries.NumericContains);
        Values(new DateOnly(2026,1,1), new DateOnly(2026,1,5), NamedRangeQueries.Date, NamedRangeQueries.OptionalDate, NamedRangeQueries.DateContains);
        var local = new DateTime(2026,1,1).AddTicks(30);
        Values(local, local.AddDays(1), NamedRangeQueries.Timestamp, NamedRangeQueries.OptionalTimestamp, NamedRangeQueries.TimestampContains);
        var instant = new DateTimeOffset(2026,1,1,9,0,0,TimeSpan.Zero).AddTicks(20);
        Values(instant, instant.AddHours(1), NamedRangeQueries.Instant, NamedRangeQueries.OptionalInstant, NamedRangeQueries.InstantContains);

        command.CommandText = """
            SELECT '[4.5,)'::korda_range_fixture.amount, '[4.5,)'::korda_range_fixture.another_amount,
                   'empty'::korda_range_fixture.wrong_subtype
            """;
        using (var data = command.ExecuteReader())
        {
            if (!data.Read() || data.GetDataTypeOID(0) == data.GetDataTypeOID(1) || data.GetPostgresType(0).Namespace != "korda_range_fixture")
                throw new InvalidDataException("Expected two distinct qualified range OIDs.");
            if (services.BindRawDynamicReader(data,0)(data,0) is not DynamicCell<NpgsqlRange<decimal>?> { Value: { UpperBoundInfinite: true, LowerBound: 4.5m } })
                throw new InvalidDataException("A raw named range lost its registered subtype or unbounded endpoint.");
            var read = services.BindReader<NpgsqlRange<decimal>>(second.Type.Descriptor, Codec);
            if (read(data,1).LowerBound != 4.5m) throw new InvalidDataException("The second range with the same subtype was not registered.");
            try { _ = read(data,0); throw new InvalidDataException("A range from another qualified type was accepted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
            try { _ = services.BindReader<NpgsqlRange<decimal>>(wrong.Type.Descriptor, Codec)(data,2); throw new InvalidDataException("A mismatched subtype was accepted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        }
        command.CommandText = "SELECT $1";
        command.Parameters.Add(new NpgsqlParameter<NpgsqlRange<decimal>> {
            DataTypeName = "korda_range_fixture.wrong_subtype", TypedValue = NpgsqlRange<decimal>.Empty
        });
        try
        {
            _ = command.ExecuteScalar();
            throw new InvalidDataException("A mismatched range subtype reached PostgreSQL.");
        }
        catch (Exception error) when (InvalidDeclaration(error)) { }
        command.Parameters.Clear();
        command.CommandText = "SELECT 53";
        if (command.ExecuteScalar() is not 53) throw new InvalidDataException("Connection failed after a range refusal.");
        await transaction.RollbackAsync();

        static bool InvalidDeclaration(Exception? error)
        {
            for (; error is not null; error = error.InnerException)
                if (error is KordaOrmException { Code: "KORM-TYPE-001" }) return true;
            return false;
        }

        void Values<T>(T lower, T upper, Func<NpgsqlRange<T>,OrmSession,NpgsqlRange<T>> read,
            Func<NpgsqlRange<T>?,OrmSession,NpgsqlRange<T>?> optional, Func<NpgsqlRange<T>,T,OrmSession,int> contains) where T : struct
        {
            // User-defined discrete ranges have no canonicalizer unless one was declared.
            var input = new NpgsqlRange<T>(lower, false, upper, true);
            var unbounded = new NpgsqlRange<T>(lower, true, false, default, false, true);
            if (read(input,session) != input || read(unbounded,session) != unbounded || !read(NpgsqlRange<T>.Empty,session).IsEmpty ||
                optional(null,session) != null || contains(input,lower,session) != 0 || contains(input,upper,session) != 1)
                throw new InvalidDataException("The named range changed its bounds, membership, emptiness or nullability.");
        }
    }
}
