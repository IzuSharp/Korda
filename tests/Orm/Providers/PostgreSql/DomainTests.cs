using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task NativeDomains(NpgsqlConnection connection, string schema)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            CREATE DOMAIN "Invoice.Id" AS bigint CHECK (VALUE > 0 AND VALUE <> 13);
            CREATE DOMAIN "Customer.Id" AS bigint CHECK (VALUE > 0)
            """;
        await cmd.ExecuteNonQueryAsync();

        int checks = 0;
        var name = Sql.Name(schema, "Invoice.Id");
        var invoice = DomainType<long>.Create(name, SqlTypes.Int64, value => { checks++; return value > 0; });
        var customer = DomainType<long>.Create(Sql.Name(schema, "Customer.Id"), SqlTypes.Int64, value => value > 0);
        var nullable = DomainType<long?>.Create(name, SqlTypes.NullableInt64, value => value > 0);
        var profile = PostgreSqlProfile.Create();
        var services = new PostgreSqlServices(profile, new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs)
            .AddPostgreSqlDomain(invoice).AddPostgreSqlDomain(nullable).Build());
        await using var session = OrmSession.Borrow(connection, profile, services);
        var query = Sql.Select(Sql.Param("invoice", 17L, invoice.Type));
        Check(checks == 1);
        var template = SqlRenderer.Render(query, profile);
        Check(template.Sql.Contains($"CAST($1 AS \"{schema}\".\"Invoice.Id\")", StringComparison.Ordinal));
        Check(checks == 1 && template.Parameters is [{ Type: var t }] && t == invoice.Type.Descriptor);
        Check(await query.SingleAsync(session) == 17 && checks == 2);
        Check(await Sql.Select(Sql.Param("missing", (long?)null, nullable.Type)).SingleAsync(session) is null);
        var customerQuery = Sql.Select(Sql.Param("customer", 17L, customer.Type));
        Check(SqlRenderer.Render(customerQuery, profile).Id != template.Id);
        try { await customerQuery.SingleAsync(session); throw new Exception("The other domain used the registered Int64 domain codec."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        try { await Sql.Select(Sql.Param("invalid", -1L, invoice.Type)).SingleAsync(session); throw new Exception("Captured an invalid domain value."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005" && error.InnerException is KordaOrmException { Code: "KORM-TYPE-003" }) { }
        try { await Sql.Select(Sql.Param("serverCheck", 13L, invoice.Type)).SingleAsync(session); throw new Exception("PostgreSQL did not enforce its additional domain constraint."); }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.CheckViolation) { }

        var choices = Sql.ListParam("choices", invoice.Type);
        var input = Sql.Param("value", 17L, invoice.Type);
        var filtered = Sql.Select(input).Where(input.In(choices));
        var bound = SqlRenderer.RenderAndBind(filtered, profile, ParameterValues.Empty.WithList(choices, [11L, 17L]));
        Check(bound.Template.Parameters.Length == 4 && await bound.SingleAsync(session) == 17);
        foreach (int ordinal in new[] { 1, 2, 3, 4 })
            Check(bound.Template.Sql.Contains($"CAST(${ordinal} AS \"{schema}\".\"Invoice.Id\")", StringComparison.Ordinal));

        // RowDescription carries the base OID. Query pg_typeof separately to verify the actual SQL expression identity.
        cmd.CommandText = $"""SELECT pg_typeof(v)::oid = '"Invoice.Id"'::regtype::oid, v, -1::bigint, '17'::text FROM ({template.Sql}) AS run(v)""";
        cmd.Parameters.Add(services.Parameters.Create(cmd, invoice.Type, 17L, template.Parameters[0]));
        await cmd.PrepareAsync();
        await using var rows = await cmd.ExecuteReaderAsync();
        Check(await rows.ReadAsync() && rows.GetBoolean(0) && rows.GetPostgresType(1).InternalName == "int8");
        var read = services.BindReader<long>(invoice.Type.Descriptor, "domain.base");
        Check(read(rows, 1) == 17 && services.BindRawDynamicReader(rows, 1)(rows, 1) is DynamicCell<long?> { Value: 17 });
        ExpectMappingFailure(() => services.BindRawReader<long>(rows, 1, new(1, "v", typeof(long), false, "domain.base")));
        ExpectMappingFailure(() => read(rows, 3));
        try { read(rows, 2); throw new Exception("An invalid base store value populated the domain."); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-003") { }
    }
}
