using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;

internal static partial class Program
{
    private sealed class TestCodec<T> : IProviderWriteCodec<T>, IProviderReadCodec<T>
    {
        public void ValidateType(SqlTypeDescriptor type) { }
        public void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence) { }
        public void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member) { }
        public Func<DbDataReader, int, T> Bind(SqlTypeDescriptor type) => static (_, _) => default!;
        public DbParameter Create(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
            => throw new NotSupportedException();
    }

    private static void CatalogChecks()
    {
        var id = SqlTypes.Int16.Descriptor.Id;
        var required = new TestCodec<short>();
        var optional = new TestCodec<short?>();
        var builder = new ProviderCodecCatalogBuilder();
        builder.AddWrite(id, required).AddRead(id, null, required).AddWrite(id, optional).AddRead(id, null, optional);
        Code("KORM-TYPE-001", () => builder.AddRead(id, null, required));
        Code("KORM-TYPE-001", () => builder.AddWrite(id, required));
        var first = builder.Build();
        Code("KORM-TYPE-001", () => builder.Build());
        Code("KORM-TYPE-001", () => builder.AddWrite(id, required));
        Require(ReferenceEquals(first.GetWrite<short>(id), required) && ReferenceEquals(first.GetRead<short?>(id, null), optional),
            "A required/nullable codec crossed closures.");
        Code("KORM-MAP-002", () => first.GetRead<long>(id, null));
        Code("KORM-BIND-005", () => first.GetWrite<long>(id));
        var other = new ProviderCodecCatalogBuilder(first).AddRead(id, "explicit", required).Build();
        Require(ReferenceEquals(other.GetRead<short>(id, "explicit"), required), "The derived catalog lost a conversion.");
        Code("KORM-MAP-002", () => first.GetRead<short>(id, "explicit"));

        var converted = new ResultColumn(0, "n", SqlTypes.Int16.Descriptor) { ConversionId = "explicit" };
        var member = new RowMember(0, "n", typeof(short), false);
        Require(ProviderCodecCatalog.EffectiveConversion(converted, member) == "explicit" &&
                ProviderCodecCatalog.EffectiveConversion(converted, member with { ConversionId = "explicit" }) == "explicit",
            "The column's conversion identity changed.");
        Code("KORM-MAP-002", () => ProviderCodecCatalog.EffectiveConversion(converted, member with { ConversionId = "foreign" }));
    }
}
