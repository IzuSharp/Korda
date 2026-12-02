using System.Collections.Immutable;
using System.Data.Common;

namespace Korda.Orm.Execution;

/// <summary>Binds a required variable-degree row inside a generated DTO mapping.</summary>
public static class NestedDynamicRowReader
{
    /// <summary>Validates each physical column before the containing mapping binds any reader.</summary>
    public static void Validate(NestedShapeDescriptor shape, ProviderServices services, int start, RowMember[] leaves)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(leaves);
        if (start < 0 || start > leaves.Length - shape.RowColumns.Length) throw ProviderCodecCatalog.Mismatch("", start);
        var record = LogicalShape(shape);
        for (int i = 0; i < record.Columns.Length; ++i)
        {
            int ordinal = start + i;
            var physical = shape.RowColumns[i];
            var member = DynamicRecordCompiledMapping.ScalarMember(record, i, ordinal) with { Alias = physical.Alias };
            if (leaves[ordinal] is not null) throw ProviderCodecCatalog.Mismatch(physical.Alias, ordinal);
            services.ValidateResult(physical with { Ordinal = ordinal }, member);
            leaves[ordinal] = member;
        }
    }

    /// <summary>Binds the declared typed readers and returns cells with the row's logical column names.</summary>
    public static Func<DbDataReader, DynamicRecord> Bind(NestedShapeDescriptor shape, ProviderServices services, int start)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(services);
        var record = LogicalShape(shape);
        if (start < 0 || start > int.MaxValue - record.Columns.Length) throw ProviderCodecCatalog.Mismatch("", start);
        var readers = record.Columns.Select(column => services.BindDynamicReader(column.Type, column.ConversionId)).ToArray();
        return reader =>
        {
            var cells = ImmutableArray.CreateBuilder<DynamicCell>(readers.Length);
            for (int i = 0; i < readers.Length; ++i) cells.Add(readers[i](reader, start + i));
            return new DynamicRecord(record, cells.MoveToImmutable());
        };
    }

    private static ResultShape LogicalShape(NestedShapeDescriptor shape)
    {
        if (shape.Presence != NestedPresencePolicy.Required || shape.RowColumns.IsEmpty ||
            shape.RowColumns.Length != shape.RowMembers.Length ||
            shape.MappingId != ClrTypeIdentity.FromRuntime(typeof(DynamicRecord)).CanonicalName)
            throw ProviderCodecCatalog.Mismatch("", 0);
        var columns = ImmutableArray.CreateBuilder<ResultColumn>(shape.RowColumns.Length);
        for (int i = 0; i < shape.RowMembers.Length; ++i)
        {
            var physical = shape.RowColumns[i];
            var member = shape.RowMembers[i];
            if (member.Kind != ResultMemberKind.Scalar || member.Width != 1 || member.FirstOrdinal != i ||
                member.LogicalType != physical.Type)
                throw ProviderCodecCatalog.Mismatch(physical.Alias, i);
            columns.Add(physical with { Alias = member.Name });
        }
        return new(columns.MoveToImmutable(), shape.RowMembers);
    }
}
