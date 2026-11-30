using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;

internal sealed class MappingServices : ProviderServices
{
    internal List<int> ReadOrdinals { get; } = [];
    internal List<string?> BindIds { get; } = [];
    internal int IdentityReads { get; private set; }

    public override void ValidateResult(ResultColumn column, RowMember member)
    {
        if (column.Type.ClrType != member.ClrType)
            throw new KordaOrmException("KORM-MAP-002", "Bind", "Fixture carrier mismatch.");
    }

    public override Func<DbDataReader, int, T> BindReader<T>(SqlTypeDescriptor sourceType, string? conversionId = null)
    {
        BindIds.Add(conversionId);
        if (conversionId == "fixture.missing") throw new KordaOrmException("KORM-MAP-002", "Bind", "Absent fixture codec.");
        var read = Reader<T>();
        return (reader, ordinal) =>
        {
            ReadOrdinals.Add(ordinal);
            if (!reader.IsDBNull(ordinal))
            {
                if (conversionId == "fixture.identity.int64") IdentityReads++;
                return read(reader, ordinal);
            }
            if (sourceType.Nullability == SqlNullability.Nullable) return default!;
            throw new KordaOrmException("KORM-MAP-003", "Read", "A required fixture column was SQL NULL.");
        };
    }

    public override Func<DbDataReader, int, T> BindRawReader<T>(DbDataReader reader, int ordinal, RowMember member)
        => Reader<T>();

    private static Func<DbDataReader, int, T> Reader<T>()
    {
        Delegate read;
        if (typeof(T) == typeof(long)) read = (Func<DbDataReader, int, long>)((r, i) => r.GetInt64(i));
        else if (typeof(T) == typeof(long?)) read = (Func<DbDataReader, int, long?>)((r, i) => r.IsDBNull(i) ? (long?)null : r.GetInt64(i));
        else if (typeof(T) == typeof(ReadOnlyMemory<byte>))
            read = (Func<DbDataReader, int, ReadOnlyMemory<byte>>)((r, i) => System.Text.Encoding.UTF8.GetBytes(r.GetString(i)));
        else if (typeof(T) == typeof(short)) read = (Func<DbDataReader, int, short>)((r, i) => checked((short)r.GetInt64(i)));
        else if (typeof(T) == typeof(int)) read = (Func<DbDataReader, int, int>)((r, i) => checked((int)r.GetInt64(i)));
        else if (typeof(T) == typeof(decimal?)) read = (Func<DbDataReader, int, decimal?>)((r, i) => r.IsDBNull(i) ? null : r.GetDecimal(i));
        else if (typeof(T) == typeof(string)) read = (Func<DbDataReader, int, string>)((r, i) => r.GetString(i));
        else throw new InvalidOperationException("Unexpected fixture codec.");
        return (Func<DbDataReader, int, T>)read;
    }

    public override void ValidateReaderColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
    {
        if (reader.GetName(ordinal) != expected.Alias) throw new InvalidDataException(expected.Alias);
    }

    public override SqlProfile Profile => throw new NotSupportedException();
    public override ProviderCapabilities Capabilities => throw new NotSupportedException();
    public override CommandFactory<BoundArguments> Commands => throw new NotSupportedException();
    public override ParameterEncoder Parameters => throw new NotSupportedException();
    public override void ValidateConnection(DbConnection connection, DbTransaction? transaction) => throw new NotSupportedException();
    public override void ValidateParameter(SqlTypeDescriptor type) => throw new NotSupportedException();
    public override void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) => throw new NotSupportedException();
    public override Func<DbDataReader, int, DynamicCell> BindDynamicReader(SqlTypeDescriptor type, string? conversionId = null) => throw new NotSupportedException();
    public override Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(DbDataReader reader, int ordinal) => throw new NotSupportedException();
    public override PreparedParameterWriter<T> PrepareWriter<T>(SqlType<T> type) => throw new NotSupportedException();
    public override ParameterNameRules GetParameterNameRules(CommandType type) => throw new NotSupportedException();
    public override ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection) => throw new NotSupportedException();
    public override int GetDefaultCommandTimeout(DbConnection connection) => throw new NotSupportedException();
    public override DbParameter CreateBatchParameter(DbBatchCommand command) => throw new NotSupportedException();
    public override void ValidateOutput<T>(SqlType<T> type, ParameterDirection direction) => throw new NotSupportedException();
    public override T ReadOutput<T>(DbParameter parameter, SqlType<T> type) => throw new NotSupportedException();
}
