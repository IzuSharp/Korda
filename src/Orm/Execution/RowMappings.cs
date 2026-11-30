using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dapper;

namespace Korda.Orm.Execution;

internal static class RowMembers
{
    internal static RowMember Member<T>(int index) => new(index,
        "Value" + (index + 1).ToString(CultureInfo.InvariantCulture), typeof(T), default(T) is null);
}

internal interface IRowFieldBinder
{
    Func<DbDataReader, T> Bind<T>(int memberIndex);
}

internal sealed class ClosedRowMapping<TRow>(ImmutableArray<RowMember> members,
    Func<IRowFieldBinder, Func<DbDataReader, TRow>> construct) : CompiledMapping<TRow>(members)
{

    internal void Register()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Count(int count)
        {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes, checked((uint)count));
            hash.AppendData(bytes);
        }
        void Field(string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value);
            Count(bytes.Length);
            hash.AppendData(bytes);
        }
        var row = ClrTypeIdentity.FromRuntime(typeof(TRow)).CanonicalName;
        Field("korda.orm.mapping/1");
        Field(row);
        Count(Members.Length);
        foreach (var member in Members)
        {
            Field(row);
            Field(member.Alias);
            Field(member.Alias);
            Field(ClrTypeIdentity.FromRuntime(member.ClrType).CanonicalName);
            Field(member.IsNullable ? "nullable" : "required");
            Field("");
            Field("scalar");
        }
        Field(".ctor");
        Count(Members.Length);
        foreach (var member in Members) Field(member.Alias);
        Count(0);
        Mapping<TRow>.RegisterGenerated(this, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    public override RowFactory<TRow> Bind(ResultShape shape, ProviderServices services)
    {
        ExecutionArgument.NotNull(shape, "KORM-MAP-002");
        ExecutionArgument.NotNull(services);
        if (shape.Columns.Length != Members.Length || shape.Members.Length != Members.Length)
            throw ProviderCodecCatalog.Mismatch("", 0);
        var ordinals = new int[Members.Length];
        var physical = new RowMember[Members.Length];
        var byName = Members.ToDictionary(m => m.Alias, StringComparer.Ordinal);
        foreach (var member in shape.Members)
        {
            int ordinal = member.FirstOrdinal;
            if (!byName.Remove(member.Name, out var descriptor) || member.Kind != ResultMemberKind.Scalar ||
                member.Width != 1)
                throw ProviderCodecCatalog.Mismatch(member.Name, ordinal);
            var column = shape.Columns[ordinal];
            ordinals[descriptor.Index] = ordinal;
            physical[ordinal] = descriptor;
            services.ValidateResult(column, descriptor);
        }
        var read = construct(new DeclaredBinder(shape, Members, ordinals, services));
        return new DeclaredFactory(shape, physical, services, read);
    }

    public override RowFactory<TRow> BindRaw(ProviderServices services) => new RawFactory(Members, ExecutionArgument.NotNull(services), construct);

    private sealed class DeclaredBinder(ResultShape shape, ImmutableArray<RowMember> members, int[] ordinals,
        ProviderServices services) : IRowFieldBinder
    {
        public Func<DbDataReader, T> Bind<T>(int memberIndex)
        {
            int ordinal = ordinals[memberIndex];
            var column = shape.Columns[ordinal];
            var read = services.BindReader<T>(column.Type, ProviderCodecCatalog.EffectiveConversion(column, members[memberIndex]));
            return reader => read(reader, ordinal);
        }
    }

    private sealed class DeclaredFactory(ResultShape shape, RowMember[] physical, ProviderServices services,
        Func<DbDataReader, TRow> read) : RowFactory<TRow>
    {
        public override object? Tokenize(DbDataReader reader, Span<int> tokens, int columnOffset)
        {
            if (columnOffset != 0 || reader.FieldCount != physical.Length) throw ProviderCodecCatalog.Mismatch("", 0);
            foreach (var column in shape.Columns)
            {
                if (reader.GetName(column.Ordinal) != column.Alias)
                    throw ProviderCodecCatalog.Mismatch(column.Alias, column.Ordinal);
                services.ValidateReaderColumn(reader, column.Ordinal, column, physical[column.Ordinal]);
            }
            return null;
        }

        public override TRow Read(DbDataReader reader, ReadOnlySpan<int> tokens, int columnOffset, object? state) => read(reader);
    }

    private sealed class RawBinder(DbDataReader metadata, ImmutableArray<RowMember> members, int[] ordinals,
        ProviderServices services) : IRowFieldBinder
    {
        public Func<DbDataReader, T> Bind<T>(int memberIndex)
        {
            int ordinal = ordinals[memberIndex];
            var read = services.BindRawReader<T>(metadata, ordinal, members[memberIndex]);
            return reader => read(reader, ordinal);
        }
    }

    private sealed class RawFactory(ImmutableArray<RowMember> members, ProviderServices services,
        Func<IRowFieldBinder, Func<DbDataReader, TRow>> construct) : RowFactory<TRow>
    {
        public override object Tokenize(DbDataReader reader, Span<int> tokens, int columnOffset)
        {
            if (columnOffset != 0 || reader.FieldCount != members.Length) throw ProviderCodecCatalog.Mismatch("", 0);
            var byName = members.ToDictionary(m => m.Alias, StringComparer.OrdinalIgnoreCase);
            var ordinals = new int[members.Length];
            for (int i = 0; i < reader.FieldCount; ++i)
            {
                var alias = reader.GetName(i);
                if (!byName.Remove(alias, out var descriptor)) throw ProviderCodecCatalog.Mismatch(alias, i);
                ordinals[descriptor.Index] = i;
            }
            return construct(new RawBinder(reader, members, ordinals, services));
        }

        public override TRow Read(DbDataReader reader, ReadOnlySpan<int> tokens, int columnOffset, object? state)
            => ((Func<DbDataReader, TRow>)state!)(reader);
    }
}

/// <summary>Statically registers the closed 1-column row mapping.</summary>
public static class RowMappings<T1>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1>>([
            RowMembers.Member<T1>(0)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            return reader => new(
                read1(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 2-column row mapping.</summary>
public static class RowMappings<T1, T2>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            return reader => new(
                read1(reader), read2(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 3-column row mapping.</summary>
public static class RowMappings<T1, T2, T3>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            return reader => new(
                read1(reader), read2(reader), read3(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 4-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 5-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 6-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 7-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 8-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 9-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 10-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 11-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 12-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 13-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 14-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 15-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 16-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14),
            RowMembers.Member<T16>(15)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            var read16 = bind.Bind<T16>(15);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader),
                read16(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 17-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14),
            RowMembers.Member<T16>(15), RowMembers.Member<T17>(16)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            var read16 = bind.Bind<T16>(15);
            var read17 = bind.Bind<T17>(16);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader),
                read16(reader), read17(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 18-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14),
            RowMembers.Member<T16>(15), RowMembers.Member<T17>(16), RowMembers.Member<T18>(17)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            var read16 = bind.Bind<T16>(15);
            var read17 = bind.Bind<T17>(16);
            var read18 = bind.Bind<T18>(17);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader),
                read16(reader), read17(reader), read18(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 19-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14),
            RowMembers.Member<T16>(15), RowMembers.Member<T17>(16), RowMembers.Member<T18>(17),
            RowMembers.Member<T19>(18)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            var read16 = bind.Bind<T16>(15);
            var read17 = bind.Bind<T17>(16);
            var read18 = bind.Bind<T18>(17);
            var read19 = bind.Bind<T19>(18);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader),
                read16(reader), read17(reader), read18(reader), read19(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 20-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14),
            RowMembers.Member<T16>(15), RowMembers.Member<T17>(16), RowMembers.Member<T18>(17),
            RowMembers.Member<T19>(18), RowMembers.Member<T20>(19)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            var read16 = bind.Bind<T16>(15);
            var read17 = bind.Bind<T17>(16);
            var read18 = bind.Bind<T18>(17);
            var read19 = bind.Bind<T19>(18);
            var read20 = bind.Bind<T20>(19);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader),
                read16(reader), read17(reader), read18(reader), read19(reader), read20(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 21-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14),
            RowMembers.Member<T16>(15), RowMembers.Member<T17>(16), RowMembers.Member<T18>(17),
            RowMembers.Member<T19>(18), RowMembers.Member<T20>(19), RowMembers.Member<T21>(20)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            var read16 = bind.Bind<T16>(15);
            var read17 = bind.Bind<T17>(16);
            var read18 = bind.Bind<T18>(17);
            var read19 = bind.Bind<T19>(18);
            var read20 = bind.Bind<T20>(19);
            var read21 = bind.Bind<T21>(20);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader),
                read16(reader), read17(reader), read18(reader), read19(reader), read20(reader),
                read21(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}

/// <summary>Statically registers the closed 22-column row mapping.</summary>
public static class RowMappings<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>
{
    static RowMappings()
    {
        var mapping = new ClosedRowMapping<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>([
            RowMembers.Member<T1>(0), RowMembers.Member<T2>(1), RowMembers.Member<T3>(2),
            RowMembers.Member<T4>(3), RowMembers.Member<T5>(4), RowMembers.Member<T6>(5),
            RowMembers.Member<T7>(6), RowMembers.Member<T8>(7), RowMembers.Member<T9>(8),
            RowMembers.Member<T10>(9), RowMembers.Member<T11>(10), RowMembers.Member<T12>(11),
            RowMembers.Member<T13>(12), RowMembers.Member<T14>(13), RowMembers.Member<T15>(14),
            RowMembers.Member<T16>(15), RowMembers.Member<T17>(16), RowMembers.Member<T18>(17),
            RowMembers.Member<T19>(18), RowMembers.Member<T20>(19), RowMembers.Member<T21>(20),
            RowMembers.Member<T22>(21)
        ], static bind =>
        {
            var read1 = bind.Bind<T1>(0);
            var read2 = bind.Bind<T2>(1);
            var read3 = bind.Bind<T3>(2);
            var read4 = bind.Bind<T4>(3);
            var read5 = bind.Bind<T5>(4);
            var read6 = bind.Bind<T6>(5);
            var read7 = bind.Bind<T7>(6);
            var read8 = bind.Bind<T8>(7);
            var read9 = bind.Bind<T9>(8);
            var read10 = bind.Bind<T10>(9);
            var read11 = bind.Bind<T11>(10);
            var read12 = bind.Bind<T12>(11);
            var read13 = bind.Bind<T13>(12);
            var read14 = bind.Bind<T14>(13);
            var read15 = bind.Bind<T15>(14);
            var read16 = bind.Bind<T16>(15);
            var read17 = bind.Bind<T17>(16);
            var read18 = bind.Bind<T18>(17);
            var read19 = bind.Bind<T19>(18);
            var read20 = bind.Bind<T20>(19);
            var read21 = bind.Bind<T21>(20);
            var read22 = bind.Bind<T22>(21);
            return reader => new(
                read1(reader), read2(reader), read3(reader), read4(reader), read5(reader),
                read6(reader), read7(reader), read8(reader), read9(reader), read10(reader),
                read11(reader), read12(reader), read13(reader), read14(reader), read15(reader),
                read16(reader), read17(reader), read18(reader), read19(reader), read20(reader),
                read21(reader), read22(reader));
        });
        mapping.Register();
    }

    /// <summary>Roots the closed mapping once across all calling assemblies.</summary>
    public static void EnsureRegistered() { }
}
