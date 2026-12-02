using System.Numerics;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial record StructuralDdlBuilder
{
    private static StructuralDdlBuilder? StartSequence(string operation, ISqlSequenceDeclaration value)
    {
        return value switch
        {
            SqlSequence<short> sequence => Start(sequence), SqlSequence<short?> sequence => Start(sequence),
            SqlSequence<int> sequence => Start(sequence), SqlSequence<int?> sequence => Start(sequence),
            SqlSequence<long> sequence => Start(sequence), SqlSequence<long?> sequence => Start(sequence),
            SqlSequence<BigInteger> sequence => Start(sequence), SqlSequence<BigInteger?> sequence => Start(sequence),
            _ => null
        };
        StructuralDdlBuilder? Start<T>(SqlSequence<T> sequence) => operation switch
        {
            "d06.entry.create-sequence" => Bind(Sql.CreateSequence(sequence)),
            "d06.entry.create-sequence-if-not-exists" => Bind(Sql.CreateSequenceIfNotExists(sequence)),
            "d06.entry.alter-sequence" => Bind(Sql.AlterSequence(sequence)),
            "d06.entry.alter-sequence-if-exists" => Bind(Sql.AlterSequenceIfExists(sequence)),
            "d06.entry.drop-sequence" => Bind(Sql.DropSequence(sequence)),
            "d06.entry.drop-sequence-if-exists" => Bind(Sql.DropSequenceIfExists(sequence)),
            _ => null
        };
    }

    internal sealed record SequenceParameter(Func<string, object, StructuralDdlBuilder?> Apply);

    internal static SequenceParameter Parameter<T>(Param<T> handle) where T : struct, IBinaryInteger<T> =>
        new((operation, receiver) => (operation, receiver) switch
        {
            ("d06.create-sequence-flags.start-with", DdlBuilder<Ddl.Create, Ddl.Sequence> sequence) => Bind(sequence.StartWith(handle)),
            ("d06.create-sequence-flags.increment-by", DdlBuilder<Ddl.Create, Ddl.Sequence> sequence) => Bind(sequence.IncrementBy(handle)),
            ("d06.create-sequence-flags.minvalue", DdlBuilder<Ddl.Create, Ddl.Sequence> sequence) => Bind(sequence.MinValue(handle)),
            ("d06.create-sequence-flags.maxvalue", DdlBuilder<Ddl.Create, Ddl.Sequence> sequence) => Bind(sequence.MaxValue(handle)),
            ("d06.create-sequence-flags.cache", DdlBuilder<Ddl.Create, Ddl.Sequence> sequence) => Bind(sequence.Cache(handle)),
            ("d06.alter-sequence-flags.start-with", DdlBuilder<Ddl.Alter, Ddl.Sequence> sequence) => Bind(sequence.StartWith(handle)),
            ("d06.alter-sequence-flags.increment-by", DdlBuilder<Ddl.Alter, Ddl.Sequence> sequence) => Bind(sequence.IncrementBy(handle)),
            ("d06.alter-sequence-flags.minvalue", DdlBuilder<Ddl.Alter, Ddl.Sequence> sequence) => Bind(sequence.MinValue(handle)),
            ("d06.alter-sequence-flags.maxvalue", DdlBuilder<Ddl.Alter, Ddl.Sequence> sequence) => Bind(sequence.MaxValue(handle)),
            ("d06.alter-sequence-flags.cache", DdlBuilder<Ddl.Alter, Ddl.Sequence> sequence) => Bind(sequence.Cache(handle)),
            ("d06.alter-sequence-flags.restart-with", DdlBuilder<Ddl.Alter, Ddl.Sequence> sequence) => Bind(sequence.RestartWith(handle)),
            _ => null
        });

    private static ISqlSequenceDeclaration ReadSequence<V>(DdlBuilder<V, Ddl.Sequence> sequence, SqlTypeDescriptor type)
    {
        if (type.ClrType == typeof(short)) return sequence.GetSequence(new SqlType<short>(type));
        if (type.ClrType == typeof(short?)) return sequence.GetSequence(new SqlType<short?>(type));
        if (type.ClrType == typeof(int)) return sequence.GetSequence(new SqlType<int>(type));
        if (type.ClrType == typeof(int?)) return sequence.GetSequence(new SqlType<int?>(type));
        if (type.ClrType == typeof(long)) return sequence.GetSequence(new SqlType<long>(type));
        if (type.ClrType == typeof(long?)) return sequence.GetSequence(new SqlType<long?>(type));
        if (type.ClrType == typeof(BigInteger)) return sequence.GetSequence(new SqlType<BigInteger>(type));
        if (type.ClrType == typeof(BigInteger?)) return sequence.GetSequence(new SqlType<BigInteger?>(type));
        throw new ArgumentException("The requested type differs from the sequence declaration.");
    }

    private static StructuralDdlBuilder ReplaceSequence<V>(DdlBuilder<V, Ddl.Sequence> sequence, ISqlSequenceDeclaration target) =>
        target switch
        {
            SqlSequence<short> declared => Bind(sequence.WithSequence(declared)),
            SqlSequence<short?> declared => Bind(sequence.WithSequence(declared)),
            SqlSequence<int> declared => Bind(sequence.WithSequence(declared)),
            SqlSequence<int?> declared => Bind(sequence.WithSequence(declared)),
            SqlSequence<long> declared => Bind(sequence.WithSequence(declared)),
            SqlSequence<long?> declared => Bind(sequence.WithSequence(declared)),
            SqlSequence<BigInteger> declared => Bind(sequence.WithSequence(declared)),
            SqlSequence<BigInteger?> declared => Bind(sequence.WithSequence(declared)),
            _ => throw new ArgumentException("A sequence requires a declared integral carrier.")
        };
}
