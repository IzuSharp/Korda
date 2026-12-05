namespace Korda.Orm;

/// <summary>A scalar expression or asterisk accepted in a returning projection.</summary>
public interface IFieldOrAsterisk { }

/// <summary>A SQL field or row expression accepted as a grouping element.</summary>
public interface IFieldOrRow { }

/// <summary>A field or structural grouping item in a GROUP BY clause.</summary>
public interface IGroupField { }

/// <summary>An SQL field or a statically expandable asterisk in a select list.</summary>
public interface ISelectFieldOrAsterisk { }

/// <summary>A SQL field whose type remains available in a variable-degree projection.</summary>
public interface IField : IOrderField, IFieldOrRow, IGroupField, ISelectFieldOrAsterisk, IFieldOrAsterisk
{
    /// <summary>The SQL descriptor of the expression.</summary>
    SqlTypeDescriptor TypeDescriptor { get; }
}

internal interface IFieldPayload
{
    SqlNode Node { get; }
    ParameterValues Captured { get; }
    SqlTypeDescriptor? ArrayBaseType { get; }
    SqlName? PhysicalColumnOwner { get; }
    SqlName? ColumnQualifier { get; }
    TableLike? ColumnSource { get; }
    IField WithExpression(SqlNode node, ParameterValues captured);
    IField RebindProjectedColumn(RelationId relation, ResultColumn column);
    IField CaptureInput(object? input, IFieldInputFactory factory);
    IField CaptureCell(DynamicRecord record, int ordinal, IFieldInputFactory factory);
}

internal interface IFieldInputFactory
{
    IField Capture<T>(T input, SqlType<T> type);
}

/// <summary>A typed SQL expression with its frozen captured parameter values.</summary>
public sealed class Field<T> : IField, IFieldPayload, IOrderField<T>
{
    /// <summary>The declared SQL type of the value.</summary>
    public SqlType<T> Type { get; }
    /// <summary>The SQL descriptor of the expression.</summary>
    public SqlTypeDescriptor TypeDescriptor => Type.Descriptor;
    internal string? DeclaredComment { get; init; }
    internal Condition? SourceCondition { get; init; }
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }
    SqlNode IFieldPayload.Node => Node;
    ParameterValues IFieldPayload.Captured => Captured;
    SqlTypeDescriptor? IFieldPayload.ArrayBaseType => Type.ArrayBaseType;
    SqlName? IFieldPayload.PhysicalColumnOwner => PhysicalColumnOwner;
    private SqlName? PhysicalColumnOwner { get; }
    SqlName? IFieldPayload.ColumnQualifier => ColumnQualifier;
    TableLike? IFieldPayload.ColumnSource => ColumnSource;
    private SqlName? ColumnQualifier { get; }
    private TableLike? ColumnSource { get; }

    IField IFieldPayload.WithExpression(SqlNode expression, ParameterValues captured) => new Field<T>(Type,expression,captured);

    IField IFieldPayload.RebindProjectedColumn(RelationId relation, ResultColumn column)
    {
        if (column.Type != Type.Descriptor)
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(column), "A projected column must keep the declared SQL type.");
        return new Field<T>(Type, new ColumnNode(relation, new SqlName([column.Alias]), column.Type, column.ConversionId),
            ParameterValues.Empty);
    }

    IField IFieldPayload.CaptureCell(DynamicRecord record, int ordinal, IFieldInputFactory factory) =>
        factory.Capture(record.Get(ordinal, Type), Type);

    // Explicitly erased builder inputs still dispatch through their declared closed carrier.
    IField IFieldPayload.CaptureInput(object? input, IFieldInputFactory factory)
    {
        if (input is T typed) return factory.Capture(typed, Type);
        if (input is null)
        {
            if (default(T) is not null || TypeDescriptor.Nullability == SqlNullability.NonNull)
                throw Diagnostics.Required();
            return factory.Capture(default!, Type);
        }
        throw new KordaOrmException("KORM-QUERY-002", "MergeValues", "The value does not have the declared column carrier.");
    }

    internal Field(SqlType<T> type, SqlNode node, ParameterValues captured) : this(type, node, captured, null) { }

    internal Field(SqlType<T> type, SqlNode node, ParameterValues captured, SqlName? physicalColumnOwner,
        TableLike? columnSource = null, SqlName? columnQualifier = null) =>
        (Type, Node, Captured, PhysicalColumnOwner, ColumnSource, ColumnQualifier) =
        (type, node, captured, physicalColumnOwner, columnSource, columnQualifier);
}
