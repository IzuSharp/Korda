namespace Korda.Orm;

/// <summary>A scalar operand read from a typed SQL expression model.</summary>
public sealed class SqlFieldOperand
{
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }

    /// <summary>The exact declared SQL and CLR type of the operand.</summary>
    public SqlTypeDescriptor Type { get; }
    /// <summary>The logical conversion of the operand, when declared.</summary>
    public string? ConversionId => SqlSemanticBuilder.EffectiveConversion(Node);

    /// <summary>Freezes the typed expression and its captures for use in an immutable model replacement.</summary>
    public static SqlFieldOperand From(IField field)
    {
        var payload = QueryProjection.Payload(field);
        return new(payload.Node, payload.Captured, field.TypeDescriptor);
    }

    internal SqlFieldOperand(SqlNode node, ParameterValues source, SqlTypeDescriptor? declared = null)
    {
        Node = node;
        Type = declared ?? SqlSemanticBuilder.RelationalFieldType(node) ?? throw new KordaOrmException("KORM-TYPE-003",
            "Operand", "This operand is not a scalar SQL field with a declared type.");
        Captured = ModelCaptures.From(source, [node]);
    }

    /// <summary>Returns a typed field after checking its exact descriptor, preserving its captured inputs.</summary>
    public Field<T> AsField<T>(SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.Descriptor != Type) throw new KordaOrmException("KORM-TYPE-003", "Operand", "The requested type differs from the SQL operand.");
        return new(type, Node, Captured);
    }
}

/// <summary>An immutable ordering expression and its SQL direction and NULL policy.</summary>
public sealed class SqlSortOperand
{
    /// <summary>The ordered scalar operand.</summary>
    public SqlFieldOperand Field { get; }
    /// <summary>The direction of this ordering.</summary>
    public SortDirection Direction { get; }
    /// <summary>The declared ordering of NULL values.</summary>
    public NullOrder Nulls { get; }

    internal SqlSortOperand(SortNode sort, ParameterValues source) =>
        (Field, Direction, Nulls) = (new(sort.Expression, source), sort.Direction, sort.Nulls);

    /// <summary>Checks the requested field type and recovers this complete ordering.</summary>
    public SortField AsSort<T>(SqlType<T> type) => new(Field.AsField(type), Direction, Nulls);
}

internal static class ModelCaptures
{
    internal static ParameterValues From(ParameterValues source, IEnumerable<SqlNode> nodes) =>
        source.SelectCaptured(nodes.SelectMany(QueryExpressions.CapturedSlots));
}
