using System.Collections;

namespace Korda.Orm;

internal sealed class MergeInputRows : IFieldInputFactory
{
    private static readonly MergeInputRows Factory = new();
    private MergeInputRows() { }
    IField IFieldInputFactory.Capture<T>(T input, SqlType<T> type) => Sql.Value(input, type);

    internal static IField CaptureValue(IField column, object? input) =>
        input is IField field ? field : QueryProjection.Payload(column).CaptureInput(input, Factory);

    internal static IField[] Capture(IReadOnlyList<IField> columns, DynamicRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        SqlSemanticBuilder.RequireFlat(record.Shape, columns.Count);
        var fields = new IField[columns.Count];
        for (int i = 0; i < columns.Count; i++)
            fields[i] = QueryProjection.Payload(columns[i]).CaptureCell(record, i, Factory);
        return fields;
    }

    // Only explicitly runtime-degree or collection overloads enter here. Enumerate the caller's collection once.
    internal static IField[] Capture(IReadOnlyList<IField> columns, IEnumerable inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        var fields = new IField[columns.Count];
        int index = 0;
        foreach (var input in inputs)
        {
            if (index == fields.Length) throw DmlValidator.Invalid("Values", "The source contains too many values.");
            fields[index] = CaptureValue(columns[index], input);
            index++;
        }
        if (index != fields.Length) throw DmlValidator.Invalid("Values", "The source contains too few values.");
        return fields;
    }
}

public static partial class KeyedMergeOperations
{
    /// <summary>Snapshots a collection in enumeration order using each declared target column's closed SQL type.</summary>
    public static KeyedMerge Values<TValue>(this KeyedMergeColumns state, ICollection<TValue> values) =>
        ValuesRow(state, MergeInputRows.Capture(state.Fields, values));

    /// <summary>Snapshots an input collection against a runtime-degree target list.</summary>
    public static KeyedMerge Values<TValue>(this KeyedMergeColumnsN state, ICollection<TValue> values) =>
        ValuesRow(state, MergeInputRows.Capture(state.Fields, values));

    /// <summary>Checks each runtime-degree input expression or CLR value against its declared column.</summary>
    public static KeyedMerge Values(this KeyedMergeColumnsN state, params object?[] values) =>
        ValuesRow(state, MergeInputRows.Capture(state.Fields, values));
}

public static partial class MergeOperations
{
    /// <summary>Snapshots a typed or mixed input collection in the declared INSERT column order.</summary>
    public static MergeBuilder Values<TValue>(this MergeInsertValues state, ICollection<TValue> values) =>
        InsertValues(state, MergeInputRows.Capture(state.Fields, values));

    /// <summary>Snapshots an input collection against a runtime-degree target list.</summary>
    public static MergeBuilder Values<TValue>(this MergeInsertValuesN state, ICollection<TValue> values) =>
        InsertValues(state, MergeInputRows.Capture(state.Fields, values));

    /// <summary>Checks each runtime-degree input expression or CLR value against its declared INSERT column.</summary>
    public static MergeBuilder Values(this MergeInsertValuesN state, params object?[] values) =>
        InsertValues(state, MergeInputRows.Capture(state.Fields, values));
}
