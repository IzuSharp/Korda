using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static class DeclaredLabelChecks
{
    private enum State { Waiting, Ready }

    internal static async Task Verify(NpgsqlConnection connection)
    {
        await using var transaction = await connection.BeginTransactionAsync();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE SCHEMA korda_label_fixture;
            CREATE TYPE korda_label_fixture.state AS ENUM ('Ready', 'ready', '', 'other');
            CREATE TYPE korda_label_fixture.foreign_state AS ENUM ('Ready');
            """;
        command.ExecuteNonQuery();
        connection.ReloadTypes();

        var name = Sql.Name("korda_label_fixture", "state");
        var declaration = Sql.PostgresType<string>(PostgresTypeFamily.Enum, name, "postgresql.enum.text-labels.v1", label => label);
        var profile = PostgreSqlProfile.Create();
        await using (var missing = OrmSession.Borrow(connection, profile, new PostgreSqlServices(profile, PostgreSqlServices.DefaultCodecs), transaction))
            Expect(() => DeclaredLabelQueries.Optional("Ready", missing), "KORM-BIND-005");
        string[] labels = ["Ready", "ready", ""];
        var catalog = new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs).AddPostgreSqlEnumLabels(declaration, labels).Build();
        labels[0] = "different";
        var services = new PostgreSqlServices(profile, catalog);
        await using var session = OrmSession.Borrow(connection, profile, services, transaction);
        int count = 0;
        if (DeclaredLabelQueries.Label(() => { count++; return "Ready"; }, session) != "Ready" || count != 1 ||
            DeclaredLabelQueries.Optional("ready", session) != "ready" || DeclaredLabelQueries.Optional("", session) != "" ||
            DeclaredLabelQueries.Optional(null, session) != null)
            throw new InvalidDataException("A declared enum label lost case, emptiness, nullability or capture order.");
        Expect(() => DeclaredLabelQueries.Optional("other", session), "KORM-TYPE-008");

        command.CommandText = """
            SELECT 'Ready'::korda_label_fixture.state, 'other'::korda_label_fixture.state,
                   NULL::korda_label_fixture.state, 'Ready'::korda_label_fixture.foreign_state, 'Ready'::text
            """;
        using (var row = command.ExecuteReader())
        {
            if (!row.Read()) throw new InvalidDataException("Expected the physical enum row.");
            var read = services.BindReader<string>(declaration.Type.Descriptor, declaration.CodecId);
            if (read(row, 0) != "Ready" || services.BindRawReader<string>(row,0,new(0,"Label",typeof(string),false))(row,0) != "Ready" ||
                services.BindRawDynamicReader(row, 2)(row,2) is not DynamicCell<string> { Value: null })
                throw new InvalidDataException("The typed or raw dynamic enum reader lost its identity or SQL NULL.");
            Expect(() => read(row,1), "KORM-TYPE-008");
            Expect(() => read(row,3), "KORM-MAP-002");
            Expect(() => read(row,4), "KORM-MAP-002");

            var typed = EnumMap<State>.Create(name, [(State.Ready, "Ready"), (State.Waiting, "ready")]);
            var mixed = new PostgreSqlServices(profile, new ProviderCodecCatalogBuilder(catalog).AddPostgreSqlEnum(typed).Build());
            Expect(() => mixed.BindRawDynamicReader(row,0), "KORM-MAP-002");
        }
        Expect(() => new ProviderCodecCatalogBuilder().AddPostgreSqlEnumLabels(declaration, ["Ready","Ready"]), "KORM-TYPE-001");
        Expect(() => new ProviderCodecCatalogBuilder().AddPostgreSqlEnumLabels(declaration, [new string('é',32)]), "KORM-TYPE-001");
        // The schema and both native types only exist in the test transaction.
        await transaction.RollbackAsync();
    }

    private static void Expect<T>(Func<T> action, string code)
    {
        try { _ = action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidDataException($"Expected {code} from the declared label codec.");
    }
}
