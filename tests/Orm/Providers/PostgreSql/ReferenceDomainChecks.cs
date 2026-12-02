using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;
using NpgsqlTypes;

namespace LedgerDomain;

internal static class ReferenceDomainChecks
{
    private sealed class TextStore : IProviderReadCodec<ReferenceTag?>, IProviderWriteCodec<ReferenceTag?>
    {
        public void ValidateType(SqlTypeDescriptor type)
        {
            if (type.Id != SqlTypes.Text.Descriptor.Id || type.ClrType != typeof(ReferenceTag))
                throw new InvalidDataException("The application reference domain requested the wrong store.");
        }

        public void ValidateValue(SqlType<ReferenceTag?> type, ReferenceTag? value, ParameterOccurrence occurrence) => ValidateType(type.Descriptor);

        public DbParameter Create(in ParameterTarget target, SqlType<ReferenceTag?> type, ReferenceTag? value, ParameterOccurrence occurrence)
        {
            ValidateType(type.Descriptor);
            return new NpgsqlParameter<string>(occurrence.Name, NpgsqlDbType.Text) { TypedValue = value?.Text };
        }

        public void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
        {
            ValidateType(expected.Type);
            if (reader.GetDataTypeName(ordinal) != "text") throw new InvalidDataException("PostgreSQL did not expose the domain base OID.");
        }

        public Func<DbDataReader,int,ReferenceTag?> Bind(SqlTypeDescriptor type)
        {
            ValidateType(type);
            return (reader, ordinal) => reader.IsDBNull(ordinal) ? null : new ReferenceTag(reader.GetString(ordinal));
        }
    }

    internal static async Task Verify(NpgsqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TEMP TABLE IF NOT EXISTS domain_fixture_init (id int);
            DROP DOMAIN IF EXISTS pg_temp.reference_tag;
            CREATE DOMAIN pg_temp.reference_tag AS text CHECK (length(VALUE) BETWEEN 1 AND 12);
            """;
        command.ExecuteNonQuery();
        connection.ReloadTypes();
        var profile = PostgreSqlProfile.Create();
        await using (var missing = OrmSession.Borrow(connection, profile, new PostgreSqlServices(profile, PostgreSqlServices.DefaultCodecs)))
        {
            try { ReferenceDomainQueries.Optional(new("label"), missing); throw new InvalidDataException("An unregistered reference domain was accepted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        }
        var type = SqlTypes.Define<ReferenceTag?>(new(SqlTypes.Text.Descriptor.Id, typeof(ReferenceTag), SqlNullability.Nullable, new()), tag => tag);
        var declaration = DomainType<ReferenceTag?>.Create(Sql.Name("pg_temp", "reference_tag"), type, _ => true);
        var store = new TextStore();
        var baseCodecs = new ProviderCodecCatalogBuilder().AddWrite<ReferenceTag?>(type.Descriptor.Id, store)
            .AddRead<ReferenceTag?>(type.Descriptor.Id, null, store).Build();
        var codecs = new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs).AddPostgreSqlDomain(declaration, baseCodecs).Build();
        await using var session = OrmSession.Borrow(connection, profile, new PostgreSqlServices(profile, codecs));
        var trace = new List<string>();
        var selected = ReferenceDomainQueries.Required(() => { trace.Add("read"); return new("A'b"); },
            tag => { trace.Add("copy"); return new(tag.Text + "X"); }, session);
        if (selected.Text != "A'bX" || !trace.SequenceEqual(["read", "copy"]) ||
            ReferenceDomainQueries.Optional(null, session) != null || ReferenceDomainQueries.Optional(new("MiXeD"), session)?.Text != "MiXeD")
            throw new InvalidDataException("The application reference domain lost its snapshot, nullability or text.");
        try { ReferenceDomainQueries.Optional(new("more than twelve characters"), session); throw new InvalidDataException("The server domain CHECK did not run."); }
        catch (PostgresException error) when (error.SqlState == "23514") { }
        if (ReferenceDomainQueries.Optional(new("again"), session)?.Text != "again")
            throw new InvalidDataException("The session failed to recover from the domain violation.");
    }
}
