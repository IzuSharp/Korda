using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A physical result column with its exact alias, SQL type and optional read conversion.</summary>
public sealed record ResultColumn(int Ordinal, string Alias, SqlTypeDescriptor Type, string? ConversionId = null);
/// <summary>The logical mapping applied to a member’s physical range.</summary>
public enum ResultMemberKind
{
    /// <summary>The scalar option.</summary>
    Scalar,
    /// <summary>The required row option.</summary>
    RequiredRow,
    /// <summary>The optional row option.</summary>
    OptionalRow,
    /// <summary>The collection option.</summary>
    Collection,
}
/// <summary>How a nested result determines whether a related row is present.</summary>
public enum NestedPresencePolicy
{
    /// <summary>The required option.</summary>
    Required,
    /// <summary>Use the specified key as the presence discriminator.</summary>
    Key,
    /// <summary>Use an all-NULL test as the presence discriminator.</summary>
    AllNull,
}
/// <summary>Limits applied when decoding one nested result payload.</summary>
public sealed record NestedBudget(int MaxBytes, int MaxItems, int MaxDepth)
{
    /// <summary>Maximum UTF-8 payload size in bytes.</summary>
    public int MaxBytes { get; init => field = Limit(value, 2, 1_048_576, nameof(MaxBytes)); }
        = Limit(MaxBytes, 2, 1_048_576, nameof(MaxBytes));
    /// <summary>Maximum number of elements in each decoded collection.</summary>
    public int MaxItems { get; init => field = Limit(value, 0, 10_000, nameof(MaxItems)); }
        = Limit(MaxItems, 0, 10_000, nameof(MaxItems));
    /// <summary>Maximum total nesting depth.</summary>
    public int MaxDepth { get; init => field = Limit(value, 1, 32, nameof(MaxDepth)); }
        = Limit(MaxDepth, 1, 32, nameof(MaxDepth));

    private static int Limit(int value, int min, int max, string name) =>
        value >= min && value <= max ? value : throw Diagnostics.Range("KORM-NESTED-005", name, "Nested budget is outside its supported range.");
}
/// <summary>A logical result member and the physical column range supplying it.</summary>
public sealed record ResultMember(string Name, int FirstOrdinal, int Width,
    ResultMemberKind Kind, SqlTypeDescriptor LogicalType, NestedShapeDescriptor? Nested = null);
/// <summary>A positional cell inside the JSON envelope of a nested row.</summary>
public sealed record NestedJsonMember(int CellIndex, string Name, ResultMemberKind Kind,
    SqlTypeDescriptor LogicalType, NestedShapeDescriptor? Nested = null, string? ConversionId = null);
/// <summary>The nested row layout, presence policy, decode budgets and static mapping identity.</summary>
public sealed record NestedShapeDescriptor(string Id, ImmutableArray<ResultColumn> RowColumns,
    ImmutableArray<ResultMember> RowMembers, ImmutableArray<NestedJsonMember> JsonMembers,
    NestedPresencePolicy Presence, NestedBudget Budget, string MappingId)
{
    /// <summary>The physical columns of one nested row, relative to its start.</summary>
    public ImmutableArray<ResultColumn> RowColumns { get; init => field = ResultShape.FreezeColumns(value); }
        = ResultShape.FreezeColumns(RowColumns);
    /// <summary>The logical members of one nested row.</summary>
    public ImmutableArray<ResultMember> RowMembers { get; init => field = ResultShape.FreezeMembers(value, PayloadStart(Presence)); }
        = ResultShape.FreezeMembers(RowMembers, PayloadStart(Presence));
    /// <summary>The presence policy determining the starting ordinal of logical payload members.</summary>
    public NestedPresencePolicy Presence
    {
        get;
        init
        {
            var start = PayloadStart(value);
            if (!RowMembers.IsDefaultOrEmpty && RowMembers[0].FirstOrdinal != start)
                throw Diagnostics.Argument("KORM-MODEL-001", nameof(value), "Presence policy differs from the payload layout.");
            field = value;
        }
    } = Presence;
    private static int PayloadStart(NestedPresencePolicy policy) => policy switch
    {
        NestedPresencePolicy.Required => 0,
        NestedPresencePolicy.Key or NestedPresencePolicy.AllNull => 1,
        _ => throw Diagnostics.Argument("KORM-MODEL-001", nameof(policy), "Invalid nested presence policy.")
    };
    /// <summary>The cells of the positional nested JSON representation.</summary>
    public ImmutableArray<NestedJsonMember> JsonMembers { get; init => field = FreezeJson(value); }
        = FreezeJson(JsonMembers);

    private static ImmutableArray<NestedJsonMember> FreezeJson(ImmutableArray<NestedJsonMember> members)
    {
        var frozen = Frozen.Copy(members);
        for (int i = 0; i < frozen.Length; ++i)
            if (frozen[i] is not { } member || member.CellIndex != i)
                throw Diagnostics.Argument("KORM-MODEL-001", nameof(members), "JSON member indices must be contiguous.");
        return frozen;
    }
}

/// <summary>Ordered physical columns and the logical members that consume them.</summary>
public sealed record ResultShape
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<ResultColumn> Columns
    {
        get;
        init
        {
            var columns = FreezeColumns(value);
            if (!Members.IsDefault)
                CheckWidth(columns, Members);
            field = columns;
        }
    }
    /// <summary>The logical result members in projection order.</summary>
    public ImmutableArray<ResultMember> Members
    {
        get;
        init
        {
            var members = FreezeMembers(value);
            if (!Columns.IsDefault)
                CheckWidth(Columns, members);
            field = members;
        }
    }

    /// <summary>Freezes a contiguous physical layout and its corresponding logical member ranges.</summary>
    public ResultShape(ImmutableArray<ResultColumn> Columns, ImmutableArray<ResultMember> Members)
    {
        this.Columns = Columns;
        this.Members = Members;
    }

    private static void CheckWidth(ImmutableArray<ResultColumn> columns, ImmutableArray<ResultMember> members)
    {
        if ((members.IsEmpty ? 0 : (long)members[^1].FirstOrdinal + members[^1].Width) != columns.Length)
            throw Diagnostics.Argument("KORM-MODEL-001", nameof(members), "Member ranges must cover the physical columns.");
    }

    /// <summary>Returns the physical columns and logical members in order.</summary>
    public void Deconstruct(out ImmutableArray<ResultColumn> Columns, out ImmutableArray<ResultMember> Members) =>
        (Columns, Members) = (this.Columns, this.Members);

    internal static ImmutableArray<ResultColumn> FreezeColumns(ImmutableArray<ResultColumn> columns)
    {
        var result = Frozen.Copy(columns);
        var aliases = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < result.Length; ++i)
        {
            if (result[i] is not { } column || column.Ordinal != i || column.Type is null)
                throw Diagnostics.Argument("KORM-MODEL-001", nameof(columns), "Column ordinals must be contiguous and typed.");
            if (!aliases.Add(SqlName.Segment(column.Alias)))
                throw Diagnostics.Argument("KORM-SCOPE-002", nameof(columns), "Duplicate result alias.");
        }
        return result;
    }

    internal static ImmutableArray<ResultMember> FreezeMembers(ImmutableArray<ResultMember> members, int firstOrdinal = 0)
    {
        var result = Frozen.Copy(members);
        var names = new HashSet<string>(StringComparer.Ordinal);
        long end = firstOrdinal;
        foreach (var member in result)
        {
            if (member is null || member.FirstOrdinal != end || member.Width <= 0 || member.LogicalType is null
                || !names.Add(SqlName.Segment(member.Name))
                || ((member.Kind is ResultMemberKind.Scalar or ResultMemberKind.Collection) && member.Width != 1))
                throw Diagnostics.Argument("KORM-MODEL-001", nameof(members), "Invalid logical member range or name.");
            end += member.Width;
        }
        return result;
    }

    /// <summary>Builds a result shape with one scalar member for each physical column.</summary>
    public static ResultShape Flat(ImmutableArray<ResultColumn> columns)
    {
        var frozen = FreezeColumns(columns);
        var members = frozen.Select(column =>
            new ResultMember(column.Alias, column.Ordinal, 1, ResultMemberKind.Scalar, column.Type));
        return new(frozen, members.ToImmutableArray());
    }

    internal ResultColumn RequireColumn(string alias)
    {
        foreach (var column in Columns)
            if (string.Equals(alias, column.Alias, StringComparison.Ordinal))
                return column;
        throw new KordaOrmException("KORM-MAP-002", "Column", "No result column matches the supplied alias.");
    }
}

/// <summary>A result cell with a statically known SQL descriptor.</summary>
public abstract class DynamicCell
{
    /// <summary>The declared SQL type of the value.</summary>
    public SqlTypeDescriptor Type { get; }
    internal abstract bool IsNull { get; }
    internal abstract IField Capture(IFieldInputFactory factory);
    internal DynamicCell(SqlTypeDescriptor type) => Type = type;
}

/// <summary>A result value with its closed CLR carrier and SQL descriptor.</summary>
public sealed class DynamicCell<T> : DynamicCell
{
    /// <summary>The value represented by this handle.</summary>
    public T Value { get; }
    internal override bool IsNull => Value is null;
    private readonly SqlType<T> declaration;
    internal override IField Capture(IFieldInputFactory factory) => factory.Capture(Value, declaration);
    internal CapturedParameter<T> CaptureToken() => ParameterCapture.Capture(declaration, Value);
    internal DynamicCell(SqlType<T> type, T value) : base(type.Descriptor) => (Value, declaration) = (value, type);
}

/// <summary>Creates result cells through closed generic types.</summary>
public static class DynamicCells
{
    /// <summary>Constructs a typed result cell.</summary>
    public static DynamicCell Create<T>(SqlType<T> type, T value) => new DynamicCell<T>(type, value);
}

/// <summary>A row whose physical columns are selected at runtime.</summary>
public sealed class DynamicRecord
{
    /// <summary>The declared physical and logical result layout.</summary>
    public ResultShape Shape { get; }
    /// <summary>The typed result cells in physical column order.</summary>
    public ImmutableArray<DynamicCell> Cells { get; }

    internal DynamicRecord(ResultShape shape, ImmutableArray<DynamicCell> cells)
    {
        ArgumentNullException.ThrowIfNull(shape);
        Cells = Frozen.Copy(cells);
        if (Cells.Length != shape.Columns.Length)
            throw new KordaOrmException("KORM-MAP-002", "DynamicRecord", "Result cell count differs from the declared shape.");
        for (int i = 0; i < Cells.Length; ++i)
            if (Cells[i] is null || Cells[i].Type != shape.Columns[i].Type)
                throw new KordaOrmException("KORM-MAP-002", "DynamicRecord", "Result cell descriptor differs from the declared shape.");
        Shape = shape;
    }

    /// <summary>Retrieves a result cell using exact descriptor and CLR carrier agreement.</summary>
    public T Get<T>(int ordinal, SqlType<T> type)
    {
        if ((uint)ordinal >= (uint)Cells.Length || Cells[ordinal] is not DynamicCell<T> cell || cell.Type != type.Descriptor)
            throw new KordaOrmException("KORM-MAP-002", "Get", "The requested ordinal or type does not match the result cell.");
        return cell.Value;
    }

    /// <summary>Retrieves a result cell using exact descriptor and CLR carrier agreement.</summary>
    public T Get<T>(string alias, SqlType<T> type) => Get(Shape.RequireColumn(alias).Ordinal, type);

    /// <summary>Retrieves a scalar logical member, including a name declared by a checked result coercion.</summary>
    public T GetMember<T>(string name, SqlType<T> type)
    {
        foreach (var member in Shape.Members)
            if (member.Name == name && member.Kind == ResultMemberKind.Scalar && member.Width == 1)
                return Get(member.FirstOrdinal, type);
        throw new KordaOrmException("KORM-MAP-002", "DynamicRecord", "The result has no scalar member with the requested name.") { ColumnAlias = name };
    }
}
