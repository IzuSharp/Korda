using System.Data;
using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private const string TupleIdConversion = "postgresql.tid.exact.v1";
    private const string CustomTupleIdConversion = "test.tid.block.v1";

    private sealed class BlockCodec(PostgreSqlServices defaults) : IProviderReadCodec<uint>
    {
        public void ValidateType(SqlTypeDescriptor sourceType) =>
            defaults.BindReader<SqlTupleId>(sourceType, TupleIdConversion);

        public void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member) =>
            defaults.ValidateReaderColumn(reader, ordinal, expected with { ConversionId = TupleIdConversion },
                member with { ClrType = typeof(SqlTupleId), ConversionId = TupleIdConversion });

        public Func<DbDataReader, int, uint> Bind(SqlTypeDescriptor sourceType)
        {
            var decode = defaults.BindReader<SqlTupleId>(sourceType, TupleIdConversion);
            return (reader, ordinal) => decode(reader, ordinal).BlockNumber;
        }
    }

    private static async Task TupleIdentifiers(NpgsqlConnection connection, PostgreSqlServices defaults)
    {
        var type = SqlTypes.TupleId.Descriptor;
        var member = new RowMember(0, "value", typeof(SqlTupleId), false, TupleIdConversion);
        var builtIn = new ResultColumn(0, "value", type, TupleIdConversion);
        var catalog = new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs)
            .AddRead<uint>(type.Id, CustomTupleIdConversion, new BlockCodec(defaults)).Build();
        var custom = new PostgreSqlServices(PostgreSqlProfile.Create(), catalog);
        var block = member with { ClrType = typeof(uint), ConversionId = CustomTupleIdConversion };
        var converted = builtIn with { ConversionId = CustomTupleIdConversion };

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT '(10,2)'::tid AS value, '(10,2)'::text AS label, encode(tidsend('(10,2)'::tid),'hex')";
        await using (var rows = await command.ExecuteReaderAsync())
        {
            Check(await rows.ReadAsync());
            Check(rows.GetString(2) == "0000000a0002");
            custom.ValidateResult(converted, block);
            custom.ValidateReaderColumn(rows, 0, converted, block);
            Check(custom.BindReader<uint>(type, CustomTupleIdConversion)(rows, 0) == 10u);
            Check(custom.BindRawReader<uint>(rows, 0, block)(rows, 0) == 10u);
            Check(defaults.BindRawReader<SqlTupleId>(rows, 0, member)(rows, 0) == new SqlTupleId(10, 2));
            Check(defaults.BindReader<SqlTupleId>(type, TupleIdConversion)(rows, 0) == new SqlTupleId(10, 2));
            ExpectMappingFailure(() => custom.ValidateResult(builtIn, block));
            ExpectMappingFailure(() => defaults.BindReader<uint>(type, CustomTupleIdConversion));
            ExpectMappingFailure(() => defaults.ValidateReaderColumn(rows, 1, builtIn, member));
        }

        command.CommandText = "SELECT '(65537,258)'::tid";
        await using (var sequential = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess))
        {
            Check(await sequential.ReadAsync());
            Check(defaults.BindReader<SqlTupleId>(type, TupleIdConversion)(sequential, 0) == new SqlTupleId(65537, 258));
        }

        // Supply controlled non-null payloads to the same length check used by the closed decoder.
        // PostgreSQL itself only emits six-byte fields for the actual tid type.
        command.CommandText = "SELECT decode(repeat('00', 5), 'hex'), decode(repeat('00', 7), 'hex')";
        await using (var lengths = await command.ExecuteReaderAsync())
        {
            Check(await lengths.ReadAsync());
            for (int ordinal = 0; ordinal < 2; ordinal++)
            {
                try { ScalarCodecs.ReadTupleId(lengths, ordinal); }
                catch (FormatException error) when (error.Message.Contains("six-byte", StringComparison.Ordinal)) { continue; }
                throw new Exception("Expected a malformed non-null tuple identifier length to fail before decoding.");
            }
        }

        command.CommandText = "SELECT '(10,2)'::tid";
        // "(10,2)" has exactly six ASCII bytes: width alone cannot distinguish this text-format field.
        command.AllResultTypesAreUnknown = true;
        await using var text = await command.ExecuteReaderAsync();
        Check(await text.ReadAsync() && text.GetString(0) == "(10,2)");
        ExpectMappingFailure(() => defaults.ValidateReaderColumn(text, 0, builtIn, member));
    }

    private static void ExpectMappingFailure(Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { return; }
        throw new Exception("Expected KORM-MAP-002 for an incompatible tuple identifier mapping.");
    }
}
