using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;
using Npgsql.PostgresTypes;

internal static partial class Program
{
    private enum Sky { Clear, Rain }
    private enum OtherSky { Clear }

    private static async Task NativeEnums(NpgsqlConnection connection, string schema)
    {
        const string typeName = "Sky.State";
        await using var command = connection.CreateCommand();
        command.CommandText = """CREATE TYPE "Sky.State" AS ENUM ('clair', 'PLUIE', 'unexpected'); CREATE TYPE other_sky AS ENUM ('clair')""";
        await command.ExecuteNonQueryAsync();
        await connection.ReloadTypesAsync();
        var map = EnumMap<Sky>.Create(Sql.Name(schema, typeName), [(Sky.Clear, "clair"), (Sky.Rain, "PLUIE")]);
        var catalog = new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs).AddPostgreSqlEnum(map).Build();
        var profile = PostgreSqlProfile.Create();
        var services = new PostgreSqlServices(profile, catalog);
        await using var session = OrmSession.Borrow(connection, profile, services);
        Check(await Sql.Select(Sql.Param("forecast", Sky.Rain, map.Type)).SingleAsync(session) == Sky.Rain);
        await RoundTrip(connection, services, map.Type.AsNullable(), (Sky?)null);

        var parameter = services.Parameters.Create(command, map.Type, Sky.Clear, new(default, -1, 0, "", map.Type.Descriptor));
        Check(parameter is NpgsqlParameter<string> { TypedValue: "clair" } && ((NpgsqlParameter)parameter).DataTypeName == schema + "." + typeName);
        command.Parameters.Add(parameter);
        command.CommandText = """SELECT $1, 'clair'::other_sky, 'clair'::text, 'unexpected'::"Sky.State", NULL::"Sky.State" """;
        await command.PrepareAsync();
        await using var rows = await command.ExecuteReaderAsync();
        Check(await rows.ReadAsync() && rows.GetPostgresType(0) is PostgresEnumType named &&
            named.Namespace == schema && named.InternalName == typeName && rows.GetDataTypeOID(0) == named.OID);
        var read = services.BindReader<Sky>(map.Type.Descriptor, "enum.labels");
        Check(read(rows, 0) == Sky.Clear);
        Check(services.BindRawReader<Sky>(rows, 0, new(0, "forecast", typeof(Sky), false))(rows, 0) == Sky.Clear);
        Check(services.BindRawDynamicReader(rows, 0)(rows, 0) is DynamicCell<Sky?> { Value: Sky.Clear });
        Check(services.BindRawDynamicReader(rows, 4)(rows, 4) is DynamicCell<Sky?> { Value: null });
        ExpectMappingFailure(() => read(rows, 1));
        ExpectMappingFailure(() => read(rows, 2));
        ExpectMappingFailure(() => services.BindRawDynamicReader(rows, 1));
        ExpectMappingFailure(() => services.BindReader<Sky>(map.Type.Descriptor, "enum.text"));
        try { read(rows, 3); throw new Exception("Read an undeclared native enum label."); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-008") { }

        var other = EnumMap<OtherSky>.Create(map.Name, [(OtherSky.Clear, "clair")]);
        var ambiguous = new PostgreSqlServices(profile, new ProviderCodecCatalogBuilder(catalog).AddPostgreSqlEnum(other).Build());
        ExpectMappingFailure(() => ambiguous.BindRawDynamicReader(rows, 0));
        Check(ambiguous.BindRawReader<OtherSky>(rows, 0, new(0, "forecast", typeof(OtherSky), false))(rows, 0) == OtherSky.Clear);

        try
        {
            services.ValidateValue(map.Type, (Sky)20, new(default, -1, 0, "", map.Type.Descriptor));
            throw new Exception("An undeclared enum value passed parameter preflight.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-001") { }
        var unknown = EnumMap<Sky>.Create(Sql.Name(schema, "other_sky"), [(Sky.Clear, "clair")]);
        try { services.ValidateParameter(unknown.Type.Descriptor); throw new Exception("An unrelated SQL enum used the declared codec."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        var ambiguousName = EnumMap<Sky>.Create(Sql.Name("schema.with.dot", "sky"), [(Sky.Clear, "clair")]);
        try { new ProviderCodecCatalogBuilder().AddPostgreSqlEnum(ambiguousName); throw new Exception("An ambiguous driver name was registered."); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-001") { }
    }
}
