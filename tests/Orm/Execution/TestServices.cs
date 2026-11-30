using System.Data;
using System.Data.Common;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

internal sealed class TestServices : ProviderServices
{
    internal int Lowerings { get; private set; }
    public override SqlProfile Profile { get; }
    public override ProviderCapabilities Capabilities => new(true, true, true);
    public override ParameterEncoder Parameters { get; } = new Encoder();
    public override CommandFactory<BoundArguments> Commands { get; }
    public TestServices()
    {
        Profile = RenderProfiles.Sqlite(() => Lowerings++);
        Commands = new LayoutCommandFactory(Parameters, this);
    }

    public override void ValidateConnection(DbConnection connection, DbTransaction? transaction)
    {
        if (transaction is not null && transaction.Connection != connection) throw new InvalidOperationException();
    }

    internal ProviderCodecCatalog? RequiredInputs { get; set; }
    public override void ValidateParameter(SqlTypeDescriptor type) => RequiredInputs?.GetWrite(type).ValidateDescriptor(type);
    public override void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) { }

    public override void ValidateResult(ResultColumn column, RowMember member)
    {
        if (member.ClrType != column.Type.ClrType) throw new InvalidDataException("Read carrier mismatch.");
    }

    internal Action? BeforeRead { get; set; }
    public override Func<DbDataReader, int, T> BindReader<T>(SqlTypeDescriptor type, string? conversionId = null)
    {
        if (typeof(T) == typeof(long?))
        {
            Func<DbDataReader, int, long?> optional = (reader, i) => reader.IsDBNull(i) ? null : reader.GetInt64(i);
            return (Func<DbDataReader, int, T>)(object)optional;
        }
        if (typeof(T) != typeof(long)) throw new InvalidDataException("Unexpected read codec.");
        Func<DbDataReader, int, long> read = (reader, i) =>
        {
            BeforeRead?.Invoke();
            return reader.IsDBNull(i)
                ? throw new KordaOrmException("KORM-MAP-003", "Read", "NULL in required column.") : reader.GetInt64(i);
        };
        return (Func<DbDataReader, int, T>)(object)read;
    }

    public override Func<DbDataReader, int, DynamicCell> BindDynamicReader(SqlTypeDescriptor type, string? conversionId = null) =>
        (reader, i) => DynamicCells.Create(SqlTypes.Int64, reader.GetInt64(i));
    public override Func<DbDataReader, int, T> BindRawReader<T>(DbDataReader reader, int ordinal, RowMember member)
        => BindReader<T>(SqlTypes.Int64.Descriptor);
    internal int RawBindings { get; private set; }
    internal int CellReads { get; private set; }

    public override Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(DbDataReader reader, int ordinal)
    {
        RawBindings++;
        return (row, i) =>
        {
            CellReads++;
            if (row.IsDBNull(i)) return DynamicCells.Create(SqlTypes.NullableInt64, (long?)null);
            if (row.GetFieldType(i) == typeof(long)) return DynamicCells.Create(SqlTypes.NullableInt64, (long?)row.GetInt64(i));
            return DynamicCells.Create(SqlTypes.Text, row.GetString(i));
        };
    }

    public override void ValidateReaderColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
    {
        if (reader.GetName(ordinal) != expected.Alias || !reader.IsDBNull(ordinal) && reader.GetFieldType(ordinal) != typeof(long))
            throw new InvalidDataException("Unexpected physical column.");
    }

    public override PreparedParameterWriter<T> PrepareWriter<T>(SqlType<T> type) => new(type, new TestWriteCodec<T>(Parameters));

    private sealed class TestWriteCodec<T>(ParameterEncoder encoder) : IProviderWriteCodec<T>
    {
        public void ValidateType(SqlTypeDescriptor type) { }
        public void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence) { }
        public DbParameter Create(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
            => encoder.Create(target, type, value, occurrence);
    }
    public override ParameterNameRules GetParameterNameRules(CommandType commandType) => new(true, false, StringComparer.Ordinal);
    public override ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection) => new(false, false, false, false, false, false);
    public override int GetDefaultCommandTimeout(DbConnection connection) => 30;
    internal int BatchFallbacks { get; private set; }
    public override DbParameter CreateBatchParameter(DbBatchCommand command)
    {
        if (command is not BatchTargetProbe) throw new NotSupportedException();
        BatchFallbacks++;
        return new SqliteParameter();
    }
    public override void ValidateOutput<T>(SqlType<T> type, ParameterDirection direction) => throw new NotSupportedException();
    public override T ReadOutput<T>(DbParameter parameter, SqlType<T> type) => throw new NotSupportedException();

    private sealed class Encoder : ParameterEncoder
    {
        public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            var parameter = target.CreateParameter();
            parameter.ParameterName = occurrence.Name;
            parameter.Value = value is null ? DBNull.Value : value;
            return parameter;
        }
        public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
            ParameterDirection direction, T input, ParameterOccurrence occurrence) => throw new NotSupportedException();
    }
}
