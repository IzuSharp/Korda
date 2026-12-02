using System.Collections.Immutable;
using System.Data.Common;

namespace Korda.Orm.Execution;

internal sealed class DynamicRecordCompiledMapping() : CompiledMapping<DynamicRecord>([])
{
    public override Dapper.RowFactory<DynamicRecord> Bind(ResultShape shape, ProviderServices services)
    {
        ExecutionArgument.NotNull(shape, "KORM-MAP-002");
        ExecutionArgument.NotNull(services);
        var reads = new Func<DbDataReader, int, DynamicCell>[shape.Columns.Length];
        var physical = new RowMember[reads.Length];
        if (shape.Members.Length != reads.Length) throw ProviderCodecCatalog.Mismatch("", 0);
        for (int i = 0; i < reads.Length; ++i)
        {
            var column = shape.Columns[i];
            physical[i] = ScalarMember(shape, i, i);
            services.ValidateResult(column, physical[i]);
            reads[i] = services.BindDynamicReader(column.Type, column.ConversionId);
        }
        return new Factory(services, shape, reads, physical);
    }

    internal static RowMember ScalarMember(ResultShape shape, int index, int ordinal)
    {
        var column = shape.Columns[index];
        var member = shape.Members[index];
        if (member.Kind != ResultMemberKind.Scalar || member.Width != 1 || member.FirstOrdinal != index ||
            member.LogicalType != column.Type)
            throw ProviderCodecCatalog.Mismatch(column.Alias, ordinal);
        return new(ordinal, column.Alias, column.Type.ClrType,
            column.Type.Nullability != SqlNullability.NonNull, column.ConversionId);
    }

    public override Dapper.RowFactory<DynamicRecord> BindRaw(ProviderServices services) => new Factory(ExecutionArgument.NotNull(services));

    private sealed class ReaderPlan(string[] aliases, Func<DbDataReader, int, DynamicCell>[] reads, ResultShape? shape)
    {
        internal DynamicRecord Read(DbDataReader reader)
        {
            var cells = ImmutableArray.CreateBuilder<DynamicCell>(reads.Length);
            for (int i = 0; i < reads.Length; ++i) cells.Add(reads[i](reader, i));
            shape ??= ResultShape.Flat(cells.Select((cell, i) => new ResultColumn(i, aliases[i], cell.Type)).ToImmutableArray());
            return new DynamicRecord(shape, cells.MoveToImmutable());
        }
    }

    private sealed class Factory(ProviderServices services, ResultShape? shape = null,
        Func<DbDataReader, int, DynamicCell>[]? reads = null, RowMember[]? members = null) : Dapper.RowFactory<DynamicRecord>
    {
        public override object Tokenize(DbDataReader reader, Span<int> tokens, int columnOffset)
        {
            int count = reader.FieldCount;
            if (columnOffset != 0 || shape is not null && count != shape.Columns.Length)
                throw ProviderCodecCatalog.Mismatch("", 0);
            var aliases = new string[count];
            var accessors = reads ?? new Func<DbDataReader, int, DynamicCell>[count];
            var seen = shape is null ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : null;
            for (int i = 0; i < count; ++i)
            {
                string alias = aliases[i] = reader.GetName(i);
                if (shape is null)
                {
                    if (string.IsNullOrWhiteSpace(alias) || !seen!.Add(alias))
                        throw ProviderCodecCatalog.Mismatch(alias, i);
                    accessors[i] = services.BindRawDynamicReader(reader, i);
                }
                else
                {
                    var column = shape.Columns[i];
                    if (alias != column.Alias) throw ProviderCodecCatalog.Mismatch(column.Alias, i);
                    services.ValidateReaderColumn(reader, i, column, members![i]);
                }
            }
            return new ReaderPlan(aliases, accessors, shape);
        }

        public override DynamicRecord Read(DbDataReader reader, ReadOnlySpan<int> tokens, int columnOffset, object? state)
            => ((ReaderPlan)state!).Read(reader);
    }
}
