using System.Numerics;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public static partial class Sql
{
    private static DdlBuilder<V, D.Sequence> SequenceTarget<V, T>(DdlBuilder<V, D.Sequence> command, SqlSequence<T> target) =>
        new(command.Node with { DeclaredSequenceType = target.Type.Descriptor }, command.Captured, sourceDeclaration: target);

    /// <summary>Targets the declared sequence and retains the type of its numeric options.</summary>
    public static DdlBuilder<D.Create, D.Sequence> CreateSequence<T>(SqlSequence<T> sequence) =>
        SequenceTarget(CreateSequence(sequence?.Name ?? throw new ArgumentNullException(nameof(sequence))), sequence);

    /// <summary>Targets the declared sequence and retains the type of its numeric options.</summary>
    public static DdlBuilder<D.Create, D.Sequence> CreateSequenceIfNotExists<T>(SqlSequence<T> sequence) =>
        SequenceTarget(CreateSequenceIfNotExists(sequence?.Name ?? throw new ArgumentNullException(nameof(sequence))), sequence);

    /// <summary>Targets the declared sequence and retains the type of its numeric options.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> AlterSequence<T>(SqlSequence<T> sequence) =>
        SequenceTarget(AlterSequence(sequence?.Name ?? throw new ArgumentNullException(nameof(sequence))), sequence);

    /// <summary>Targets the declared sequence and retains the type of its numeric options.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> AlterSequenceIfExists<T>(SqlSequence<T> sequence) =>
        SequenceTarget(AlterSequenceIfExists(sequence?.Name ?? throw new ArgumentNullException(nameof(sequence))), sequence);

    /// <summary>Drops a sequence identified by its typed schema declaration.</summary>
    public static DdlBuilder<D.Drop, D.Sequence> DropSequence<T>(SqlSequence<T> sequence) =>
        SequenceTarget(DropSequence(sequence?.Name ?? throw new ArgumentNullException(nameof(sequence))), sequence);

    /// <summary>Drops a declared sequence if it exists.</summary>
    public static DdlBuilder<D.Drop, D.Sequence> DropSequenceIfExists<T>(SqlSequence<T> sequence) =>
        SequenceTarget(DropSequenceIfExists(sequence?.Name ?? throw new ArgumentNullException(nameof(sequence))), sequence);

}

public static partial class DdlOperations
{
    /// <summary>Selects the standard SQL integer type for the sequence AS clause.</summary>
    public static DdlBuilder<D.Create, D.Sequence> As<T>(this DdlBuilder<D.Create, D.Sequence> b) where T : struct, IBinaryInteger<T> =>
        b.As(Sql.StandardSqlType<T>());

    internal static SqlNode SequenceOperand(DdlCommandNode command, SqlTypeDescriptor type, SqlNode expression)
    {
        if (type != SqlTypes.Int16.Descriptor && type != SqlTypes.Int32.Descriptor && type != SqlTypes.Int64.Descriptor)
            throw Invalid("A sequence option requires an integral SQL operand.");
        // CREATE AS selects the exposed flag-step type; an ALTER target already has its declared type.
        var expected = command.Verb == DdlVerb.Alter ? command.DeclaredSequenceType :
            command.Actions is [DefineSequence { Type: { } storageType }] ? storageType : null;
        if (expected is not null && type != expected)
            throw Invalid("The sequence option uses a different SQL type from the declared flag step.");
        return expression;
    }

    /// <summary>Sets StartWith using a typed SQL field.</summary>
    public static DdlBuilder<D.Create, D.Sequence> StartWith<T>(this DdlBuilder<D.Create, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Start = Option(s.Start, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets StartWith using a typed SQL param.</summary>
    public static DdlBuilder<D.Create, D.Sequence> StartWith<T>(this DdlBuilder<D.Create, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Start = Option(s.Start, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets IncrementBy using a typed SQL field.</summary>
    public static DdlBuilder<D.Create, D.Sequence> IncrementBy<T>(this DdlBuilder<D.Create, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets IncrementBy using a typed SQL param.</summary>
    public static DdlBuilder<D.Create, D.Sequence> IncrementBy<T>(this DdlBuilder<D.Create, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets MinValue using a typed SQL field.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MinValue<T>(this DdlBuilder<D.Create, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Min = Option(s.Min, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets MinValue using a typed SQL param.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MinValue<T>(this DdlBuilder<D.Create, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Min = Option(s.Min, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets MaxValue using a typed SQL field.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MaxValue<T>(this DdlBuilder<D.Create, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Max = Option(s.Max, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets MaxValue using a typed SQL param.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MaxValue<T>(this DdlBuilder<D.Create, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Max = Option(s.Max, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets Cache using a typed SQL field.</summary>
    public static DdlBuilder<D.Create, D.Sequence> Cache<T>(this DdlBuilder<D.Create, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets Cache using a typed SQL param.</summary>
    public static DdlBuilder<D.Create, D.Sequence> Cache<T>(this DdlBuilder<D.Create, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets StartWith using a typed SQL field.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> StartWith<T>(this DdlBuilder<D.Alter, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Start = Option(s.Start, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets StartWith using a typed SQL param.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> StartWith<T>(this DdlBuilder<D.Alter, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Start = Option(s.Start, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets IncrementBy using a typed SQL field.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> IncrementBy<T>(this DdlBuilder<D.Alter, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets IncrementBy using a typed SQL param.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> IncrementBy<T>(this DdlBuilder<D.Alter, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets MinValue using a typed SQL field.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MinValue<T>(this DdlBuilder<D.Alter, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Min = Option(s.Min, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets MinValue using a typed SQL param.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MinValue<T>(this DdlBuilder<D.Alter, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Min = Option(s.Min, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets MaxValue using a typed SQL field.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MaxValue<T>(this DdlBuilder<D.Alter, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Max = Option(s.Max, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets MaxValue using a typed SQL param.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MaxValue<T>(this DdlBuilder<D.Alter, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Max = Option(s.Max, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets Cache using a typed SQL field.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> Cache<T>(this DdlBuilder<D.Alter, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SequenceOperand(b.Node, value.Type.Descriptor, value.Node)) }, value.Captured);

    /// <summary>Sets Cache using a typed SQL param.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> Cache<T>(this DdlBuilder<D.Alter, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))) });

    /// <summary>Sets RestartWith using a typed SQL field.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> RestartWith<T>(this DdlBuilder<D.Alter, D.Sequence> b, Field<T> value)
        where T : struct, IBinaryInteger<T> =>
        AlterAction(b, new RestartSequence(SequenceOperand(b.Node, value.Type.Descriptor, value.Node)), value.Captured);

    /// <summary>Sets RestartWith using a typed SQL param.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> RestartWith<T>(this DdlBuilder<D.Alter, D.Sequence> b, Param<T> value)
        where T : struct, IBinaryInteger<T> =>
        AlterAction(b, new RestartSequence(SequenceOperand(b.Node, value.Type.Descriptor, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor))));
}
