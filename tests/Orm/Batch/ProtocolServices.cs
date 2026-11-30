using System.Data;
using System.Data.Common;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;

namespace Korda.Orm.Testing;

/// <summary>SQLite transport control with closed scalar readers and independently selectable batch capabilities.</summary>
public sealed class ProtocolServices : ProviderServices
{
    public override SqlProfile Profile { get; } = RenderProfiles.Sqlite();
    public override ProviderCapabilities Capabilities { get; } = new(false, false, true);
    public override ParameterEncoder Parameters { get; } = new Encoder();
    public override CommandFactory<BoundArguments> Commands { get; }
    public int Bindings { get; private set; }
    public ProtocolServices() => Commands = new LayoutCommandFactory(Parameters, this);

    public override void ValidateConnection(DbConnection connection, DbTransaction? transaction)
    {
        if (transaction is not null && transaction.Connection != connection) throw new InvalidOperationException();
    }
    public override void ValidateParameter(SqlTypeDescriptor type) { }
    public override void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) { }
    public override void ValidateResult(ResultColumn column, RowMember member)
    {
        if (column.Type.ClrType != member.ClrType) throw new InvalidOperationException("Invalid result type.");
    }
    public override Func<DbDataReader, int, T> BindReader<T>(SqlTypeDescriptor sourceType, string? conversionId = null)
        => Read<T>;
    private static T Read<T>(DbDataReader reader, int ordinal)
        => reader.IsDBNull(ordinal) && default(T) is null ? default! : reader.GetFieldValue<T>(ordinal);
    public override Func<DbDataReader, int, T> BindRawReader<T>(DbDataReader reader, int ordinal, RowMember member)
    {
        Bindings++;
        return Read<T>;
    }
    public override void ValidateReaderColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
    {
        if (reader.GetName(ordinal) != expected.Alias) throw new InvalidOperationException("Invalid result column.");
    }
    public override ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection) =>
        new(connection.CanCreateBatch, true, false, false, false, true);
    public override int GetDefaultCommandTimeout(DbConnection connection) => 30;
    public override DbParameter CreateBatchParameter(DbBatchCommand command) => throw new NotSupportedException();
    public override Func<DbDataReader, int, DynamicCell> BindDynamicReader(SqlTypeDescriptor sourceType, string? conversionId = null) => throw new NotSupportedException();
    public override Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(DbDataReader reader, int ordinal) => throw new NotSupportedException();
    public override PreparedParameterWriter<T> PrepareWriter<T>(SqlType<T> type) => throw new NotSupportedException();
    public override ParameterNameRules GetParameterNameRules(CommandType commandType) => new(true, false, StringComparer.Ordinal);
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
        public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type, ParameterDirection direction,
            T input, ParameterOccurrence occurrence) => throw new NotSupportedException();
    }
}
