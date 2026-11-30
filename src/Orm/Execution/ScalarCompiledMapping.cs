using System.Data.Common;

namespace Korda.Orm.Execution;

internal sealed class ScalarCompiledMapping<T>() : CompiledMapping<T>([])
{
    public override Dapper.RowFactory<T> Bind(ResultShape shape, ProviderServices services)
    {
        ExecutionArgument.NotNull(shape, "KORM-MAP-002");
        ExecutionArgument.NotNull(services);
        if (shape.Members.Length != 1 || shape.Columns.Length != 1 || shape.Members[0].Kind != ResultMemberKind.Scalar)
            throw ProviderCodecCatalog.Mismatch(shape.Columns.FirstOrDefault()?.Alias ?? "", 0);
        var column = shape.Columns[0];
        var member = new RowMember(0, column.Alias, typeof(T), AcceptsNull(column.Type));
        services.ValidateResult(column, member);
        var read = services.BindReader<T>(column.Type, column.ConversionId);
        return new ScalarFactory(services, column, member, read);
    }

    public override Dapper.RowFactory<T> BindRaw(ProviderServices services) => new ScalarFactory(ExecutionArgument.NotNull(services));

    private static bool AcceptsNull(SqlTypeDescriptor? declared) => typeof(T).IsValueType
        ? default(T) is null : declared?.Nullability != SqlNullability.NonNull;

    private sealed class ScalarFactory(ProviderServices services, ResultColumn? column = null,
        RowMember? member = null, Func<DbDataReader, int, T>? read = null) : Dapper.RowFactory<T>
    {
        public override object? Tokenize(DbDataReader reader, Span<int> tokens, int columnOffset)
        {
            if (reader.FieldCount != 1 || columnOffset != 0) throw ProviderCodecCatalog.Mismatch(column?.Alias ?? "", 0);
            var alias = reader.GetName(0);
            if (column is null) return services.BindRawReader<T>(reader, 0, new(0, alias, typeof(T), AcceptsNull(null)));
            if (alias != column.Alias) throw ProviderCodecCatalog.Mismatch(column.Alias, 0);
            services.ValidateReaderColumn(reader, 0, column, member!);
            return read;
        }

        public override T Read(DbDataReader reader, ReadOnlySpan<int> tokens, int columnOffset, object? state)
            => ((Func<DbDataReader, int, T>)state!)(reader, 0);
    }
}
