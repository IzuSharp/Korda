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
}
