using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Korda.Orm;

/// <summary>A statically declared attribute of a PostgreSQL composite SQL type.</summary>
public abstract class SqlCompositeAttribute
{
    internal UdtMemberDescriptor Descriptor { get; }
    internal SqlCompositeAttribute(UdtMemberDescriptor descriptor) => Descriptor = descriptor;
}

/// <summary>A composite attribute and its closed SQL value type.</summary>
public sealed class SqlCompositeAttribute<T> : SqlCompositeAttribute
{
    /// <summary>The attribute's declared SQL identity, facets and nullability.</summary>
    public SqlType<T> Type { get; }
    internal SqlCompositeAttribute(SqlName name, SqlType<T> type, string? conversion)
        : base(new(name, type.Descriptor, conversion)) => Type = type;
}

/// <summary>An immutable composite declaration that establishes member order and qualified SQL identity.</summary>
public sealed class SqlComposite<T> : SqlCompositeDeclaration
{
    /// <summary>The closed field and parameter type for this composite.</summary>
    public SqlType<T> Type { get; }
    private readonly ImmutableArray<UdtMemberDescriptor> members;

    internal SqlComposite(SqlName name, SqlType<T> type, ImmutableArray<UdtMemberDescriptor> members, bool synthetic)
        : base(name, type.Descriptor, synthetic) => (Type, this.members) = (type, members);

    /// <summary>Inspects the immutable constructor arguments, declaring type and validated SQL expression.</summary>
    public SqlCompositeConstructor<T> Constructor(params IField[] arguments) => new(this, arguments);

    /// <summary>Constructs one SQL composite value in its declaration order.</summary>
    public Field<T> Construct(params IField[] values)
    {
        var (arguments, types, captures) = DocumentArguments.Freeze(values);
        var node = SqlSemanticBuilder.CompositeConstructor(Name, members, arguments, types, Type.Descriptor);
        return new(Type, node, captures);
    }

    /// <summary>Accesses an explicitly declared attribute, retaining its conversion metadata.</summary>
    public Field<TResult> Member<TResult>(Field<T> source, SqlCompositeAttribute<TResult> attribute)
    {
        SqlSemanticBuilder.RequireMatch(Type.Descriptor, source.TypeDescriptor, "Composite.Member.Source");
        var declared = members.FirstOrDefault(m => m.Name.Segments.SequenceEqual(attribute.Descriptor.Name.Segments, StringComparer.Ordinal));
        if (declared is null || declared.Type != attribute.Type.Descriptor || declared.ConversionId != attribute.Descriptor.ConversionId)
            throw SqlSemanticBuilder.TypeMismatch("Composite.Member");
        return new(attribute.Type, new UdtMemberNode(Name, source.Node, [declared], declared.Type, declared.ConversionId), source.Captured);
    }
}

/// <summary>A statically named SQL sequence. Its values are obtained by database execution.</summary>
public sealed class SqlSequence<T> : IDdlSourceDeclaration, ISqlSequenceDeclaration
{
    /// <summary>The qualified database sequence name.</summary>
    public SqlName Name { get; }
    /// <summary>The SQL type of each sequence result.</summary>
    public SqlType<T> Type { get; }
    SqlTypeDescriptor ISqlSequenceDeclaration.Descriptor => Type.Descriptor;
    /// <summary>The schema-declared initial value, when specified.</summary>
    public Field<T>? StartWith { get; }
    /// <summary>The schema-declared increment.</summary>
    public Field<T>? IncrementBy { get; }
    /// <summary>The declared minimum value.</summary>
    public Field<T>? MinValue { get; }
    /// <summary>The declared maximum value.</summary>
    public Field<T>? MaxValue { get; }
    /// <summary>The declared cache size.</summary>
    public Field<T>? Cache { get; }
    /// <summary>Whether the declared sequence cycles at its bound.</summary>
    public bool Cycle { get; }

    internal SqlSequence(SqlName name, SqlType<T> type, Field<T>? start = null, Field<T>? increment = null,
        Field<T>? min = null, Field<T>? max = null, Field<T>? cache = null, bool cycle = false)
    {
        foreach (var option in new[] { start, increment, min, max, cache })
            if (option != null) SqlSemanticBuilder.RequireMatch(type.Descriptor, option.TypeDescriptor, "Sequence.Option");
        (Name, Type, StartWith, IncrementBy, MinValue, MaxValue, Cache, Cycle) = (name, type, start, increment, min, max, cache, cycle);
    }

    /// <summary>Describes the declared sequence options without reading or advancing the sequence.</summary>
    public SqlSequence<T> WithOptions(Field<T>? start = null, Field<T>? increment = null, Field<T>? min = null,
        Field<T>? max = null, Field<T>? cache = null, bool cycle = false) => new(Name, Type, start, increment, min, max, cache, cycle);

    /// <summary>Advances once per generated row, binding the size as a typed integer parameter.</summary>
    public Query<T> NextVals(int size) => NextVals(Sql.Value(size, SqlTypes.Int32));

    /// <summary>Advances once per generated row up to the declared size.</summary>
    public Query<T> NextVals(Field<int> size)
    {
        SqlSemanticBuilder.RequireMatch(SqlTypes.Int32.Descriptor, size.TypeDescriptor, "Sequence.Size");
        return Sql.Select(NextVal().As("nextval")).From(Sql.GenerateSeries(Sql.Literal(1, SqlTypes.Int32), size).As("generate_series"));
    }

    /// <summary>Obtains this session's current value from the SQL sequence.</summary>
    public Field<T> CurrVal() => new(Type, new SequenceValueNode(Name, SequenceAction.Current, Type.Descriptor, SqlVolatility.Volatile), ParameterValues.Empty);
    /// <summary>Advances the database sequence once at execution.</summary>
    public Field<T> NextVal() => new(Type, new SequenceValueNode(Name, SequenceAction.Next, Type.Descriptor, SqlVolatility.Volatile), ParameterValues.Empty);
}

public static partial class Sql
{
    /// <summary>Declares a composite attribute with its exact type and optional read conversion.</summary>
    public static SqlCompositeAttribute<T> CompositeAttribute<T>(string name, SqlType<T> type, string? conversionId = null) =>
        new(new([name]), type, conversionId);

    /// <summary>Declares a composite type using a closed carrier, snapshot policy and ordered attributes.</summary>
    public static SqlComposite<T> Composite<T>(SqlName name, Func<T,T> snapshot, params SqlCompositeAttribute[] attributes) =>
        Composite(name, snapshot, false, attributes);

    /// <summary>Declares a named composite and its schema-provided synthetic flag.</summary>
    public static SqlComposite<T> Composite<T>(SqlName name, Func<T,T> snapshot, bool synthetic, params SqlCompositeAttribute[] attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        var members = attributes.Select(a => a.Descriptor).ToImmutableArray();
        if (members.IsEmpty || members.Select(a => a.Name.Segments[0]).Distinct(StringComparer.Ordinal).Count() != members.Length)
            throw new KordaOrmException("KORM-QUERY-002", "Composite", "Composite members require distinct names in declaration order.");
        var id = SqlSemanticBuilder.QualifiedTypeId("pg.composite", name);
        var type = SqlTypes.Define(new SqlTypeDescriptor(id, typeof(T), SqlNullability.NonNull, new()), snapshot);
        return new(name, type, members, synthetic);
    }

    /// <summary>Looks up a database enum by its one-based declaration position in the generated label table.</summary>
    public static TEnum? EnumType<TEnum>(IReadOnlyList<TEnum> labels, int index) where TEnum : struct, Enum =>
        DeclaredEnumAt(labels, index);

    internal static TValue? DeclaredEnumAt<TValue>(IReadOnlyList<TValue> labels, int index) where TValue : struct
    {
        ArgumentNullException.ThrowIfNull(labels);
        return index > 0 && index <= labels.Count ? labels[index - 1] : null;
    }

    /// <summary>Declares a named sequence whose integral results use the exact BigInteger carrier.</summary>
    public static SqlSequence<BigInteger> Sequence(SqlName name) => Sequence(name, SqlTypes.DecimalInteger);

    /// <summary>Declares an integer sequence without accessing the database.</summary>
    public static SqlSequence<T> Sequence<T>(SqlName name, SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(type);
        if (type.Descriptor != SqlTypes.DecimalInteger.Descriptor && type.Descriptor != SqlTypes.NullableDecimalInteger.Descriptor &&
            type.Descriptor != SqlTypes.Int16.Descriptor && type.Descriptor != SqlTypes.Int32.Descriptor && type.Descriptor != SqlTypes.Int64.Descriptor &&
            type.Descriptor != SqlTypes.NullableInt16.Descriptor && type.Descriptor != SqlTypes.NullableInt32.Descriptor && type.Descriptor != SqlTypes.NullableInt64.Descriptor)
            throw SqlSemanticBuilder.TypeMismatch("Sequence.Type");
        return new(name, type);
    }
}

internal static partial class SqlSemanticBuilder
{
    private static readonly UTF8Encoding TypeNameEncoding = new(false, true);
    internal static SqlTypeId QualifiedTypeId(string prefix, SqlName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var id = new StringBuilder(prefix);
        foreach (string s in name.Segments)
        {
            try { id.Append('|').Append(TypeNameEncoding.GetByteCount(s).ToString(CultureInfo.InvariantCulture)).Append(':').Append(s); }
            catch (EncoderFallbackException error) { throw new KordaOrmException("KORM-TYPE-001", "TypeName", "A type name must be valid Unicode.", error); }
        }
        return new(id.ToString());
    }

    // QualifiedTypeId stores each segment's UTF-8 byte count. Dots, quotes and
    // even the separators in a segment are identifier content, never SQL syntax.
    internal static SqlName? DecodeQualifiedTypeName(ReadOnlySpan<char> encoded)
    {
        var segments = new List<string>();
        while (!encoded.IsEmpty)
        {
            int colon = encoded.IndexOf(':');
            if (encoded[0] != '|' || colon < 2 || !int.TryParse(encoded[1..colon], NumberStyles.None,
                    CultureInfo.InvariantCulture, out int remaining) || remaining == 0)
                return null;
            encoded = encoded[(colon + 1)..];
            int chars = 0;
            while (remaining > 0)
            {
                if (Rune.DecodeFromUtf16(encoded[chars..], out var rune, out int length) != OperationStatus.Done)
                    return null;
                remaining -= rune.Utf8SequenceLength;
                chars += length;
            }
            if (remaining != 0) return null;
            segments.Add(encoded[..chars].ToString());
            encoded = encoded[chars..];
        }
        return new([.. segments]);
    }

    // jOOQ UDTConstructor.accept and UDTPathFieldImpl, 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177).
    internal static UdtConstructorNode CompositeConstructor(SqlName name, ImmutableArray<UdtMemberDescriptor> members,
        ImmutableArray<SqlNode> arguments, ImmutableArray<SqlTypeDescriptor> types, SqlTypeDescriptor result)
    {
        if (members.Length != arguments.Length || !types.SequenceEqual(members.Select(m => m.Type)) ||
            result.Id != QualifiedTypeId("pg.composite", name))
            throw TypeMismatch("Composite.Constructor");
        return new(name, members, arguments, result, null);
    }
}
