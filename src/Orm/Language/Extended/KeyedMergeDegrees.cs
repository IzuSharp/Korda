using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Holds the typed input columns of a degree-1 keyed command.</summary>
public sealed class KeyedMergeColumns<T1> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-2 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-3 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-4 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-5 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-6 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-7 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-8 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-9 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-10 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-11 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-12 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-13 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-14 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> :
            KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>
            original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-15 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> :
            KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>
            original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-16 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> :
            KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15,
            T16> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-17 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> :
            KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15,
            T16, T17> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this,
            keys);
}

/// <summary>Holds the typed input columns of a degree-18 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15,
            T16, T17, T18> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this,
            keys);
}

/// <summary>Holds the typed input columns of a degree-19 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18, T19> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15,
            T16, T17, T18, T19> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-20 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18, T19, T20> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15,
            T16, T17, T18, T19, T20> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-21 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18, T19, T20, T21> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15,
            T16, T17, T18, T19, T20, T21> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21>(this, keys);
}

/// <summary>Holds the typed input columns of a degree-22 keyed command.</summary>
public sealed class KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18, T19, T20, T21, T22> : KeyedMergeColumns
{
    internal KeyedMergeColumns(Table target, IField[] columns) : base(target, columns) { }
    private KeyedMergeColumns(KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15,
            T16, T17, T18, T19, T20, T21, T22> original,
        ImmutableArray<ColumnNode> keys) : base(original, keys) { }
    internal override KeyedMergeColumns CopyKeys(ImmutableArray<ColumnNode> keys) =>
        new KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21, T22>(this, keys);
}

public static partial class Sql
{
    /// <summary>Declares a keyed command with 1 typed target columns.</summary>
    public static KeyedMergeColumns<T1>
        MergeInto<T1>(
        Table target, Field<T1> column1) =>
        new(target, [column1]);

    /// <summary>Declares a keyed command with 2 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2>
        MergeInto<T1, T2>(
        Table target, Field<T1> column1, Field<T2> column2) =>
        new(target, [column1, column2]);

    /// <summary>Declares a keyed command with 3 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3>
        MergeInto<T1, T2, T3>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3) =>
        new(target, [column1, column2, column3]);

    /// <summary>Declares a keyed command with 4 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4>
        MergeInto<T1, T2, T3, T4>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4) =>
        new(target, [column1, column2, column3, column4]);

    /// <summary>Declares a keyed command with 5 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5>
        MergeInto<T1, T2, T3, T4, T5>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5)
            =>
        new(target, [column1, column2, column3, column4, column5]);

    /// <summary>Declares a keyed command with 6 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6>
        MergeInto<T1, T2, T3, T4, T5, T6>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6) =>
        new(target, [column1, column2, column3, column4, column5, column6]);

    /// <summary>Declares a keyed command with 7 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7>
        MergeInto<T1, T2, T3, T4, T5, T6, T7>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7]);

    /// <summary>Declares a keyed command with 8 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8]);

    /// <summary>Declares a keyed command with 9 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9]);

    /// <summary>Declares a keyed command with 10 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10]);

    /// <summary>Declares a keyed command with 11 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11]);

    /// <summary>Declares a keyed command with 12 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12]);

    /// <summary>Declares a keyed command with 13 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13]);

    /// <summary>Declares a keyed command with 14 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14]);

    /// <summary>Declares a keyed command with 15 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15)
            =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15]);

    /// <summary>Declares a keyed command with 16 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
            Field<T16> column16) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15, column16]);

    /// <summary>Declares a keyed command with 17 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
            Field<T16> column16, Field<T17> column17) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15, column16, column17]);

    /// <summary>Declares a keyed command with 18 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
            Field<T16> column16, Field<T17> column17, Field<T18> column18) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15, column16, column17, column18]);

    /// <summary>Declares a keyed command with 19 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
            Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15, column16, column17, column18, column19]);

    /// <summary>Declares a keyed command with 20 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
            Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19, Field<T20> column20)
            =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15, column16, column17, column18, column19, column20]);

    /// <summary>Declares a keyed command with 21 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
            Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19, Field<T20> column20,
            Field<T21> column21) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15, column16, column17, column18, column19, column20,
            column21]);

    /// <summary>Declares a keyed command with 22 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21, T22>
        MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21,
            T22>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
            Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
            Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
            Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19, Field<T20> column20,
            Field<T21> column21, Field<T22> column22) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
            column11, column12, column13, column14, column15, column16, column17, column18, column19, column20,
            column21, column22]);
}

public static partial class KeyedMergeOperations
{
    /// <summary>Declares a keyed command with 1 typed target columns.</summary>
    public static KeyedMergeColumns<T1>
        Columns<T1>(
        this MergeTarget target, Field<T1> column1) =>
        new(target.Target, [column1]);

    /// <summary>Supplies one degree-1 keyed value row.</summary>
    public static KeyedMerge Values<T1>(
        this KeyedMergeColumns<T1> state,
        Field<T1> value1) =>
        ValuesRow(state, [value1]);

    /// <summary>Supplies one degree-1 keyed value row.</summary>
    public static KeyedMerge Values<T1>(
        this KeyedMergeColumns<T1> state,
        T1 value1) =>
        ValuesRow(state, [state.Capture(0, value1)]);

    /// <summary>Uses a degree-1 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1>(
        this KeyedMergeColumns<T1> state,
        Query<T1> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 2 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2>
        Columns<T1, T2>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2) =>
        new(target.Target, [column1, column2]);

    /// <summary>Supplies one degree-2 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2>(
        this KeyedMergeColumns<T1, T2> state,
        Field<T1> value1, Field<T2> value2) =>
        ValuesRow(state, [value1, value2]);

    /// <summary>Supplies one degree-2 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2>(
        this KeyedMergeColumns<T1, T2> state,
        T1 value1, T2 value2) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2)]);

    /// <summary>Uses a degree-2 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2>(
        this KeyedMergeColumns<T1, T2> state,
        Query<Row<T1, T2>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 3 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3>
        Columns<T1, T2, T3>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3) =>
        new(target.Target, [column1, column2, column3]);

    /// <summary>Supplies one degree-3 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3>(
        this KeyedMergeColumns<T1, T2, T3> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3) =>
        ValuesRow(state, [value1, value2, value3]);

    /// <summary>Supplies one degree-3 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3>(
        this KeyedMergeColumns<T1, T2, T3> state,
        T1 value1, T2 value2, T3 value3) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3)]);

    /// <summary>Uses a degree-3 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3>(
        this KeyedMergeColumns<T1, T2, T3> state,
        Query<Row<T1, T2, T3>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 4 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4>
        Columns<T1, T2, T3, T4>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4) =>
        new(target.Target, [column1, column2, column3, column4]);

    /// <summary>Supplies one degree-4 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4>(
        this KeyedMergeColumns<T1, T2, T3, T4> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4) =>
        ValuesRow(state, [value1, value2, value3, value4]);

    /// <summary>Supplies one degree-4 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4>(
        this KeyedMergeColumns<T1, T2, T3, T4> state,
        T1 value1, T2 value2, T3 value3, T4 value4) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4)]);

    /// <summary>Uses a degree-4 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4>(
        this KeyedMergeColumns<T1, T2, T3, T4> state,
        Query<Row<T1, T2, T3, T4>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 5 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5>
        Columns<T1, T2, T3, T4, T5>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5) =>
        new(target.Target, [column1, column2, column3, column4, column5]);

    /// <summary>Supplies one degree-5 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5) =>
        ValuesRow(state, [value1, value2, value3, value4, value5]);

    /// <summary>Supplies one degree-5 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5)]);

    /// <summary>Uses a degree-5 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5> state,
        Query<Row<T1, T2, T3, T4, T5>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 6 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6>
        Columns<T1, T2, T3, T4, T5, T6>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6]);

    /// <summary>Supplies one degree-6 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6)
            =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6]);

    /// <summary>Supplies one degree-6 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6)]);

    /// <summary>Uses a degree-6 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6> state,
        Query<Row<T1, T2, T3, T4, T5, T6>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 7 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7>
        Columns<T1, T2, T3, T4, T5, T6, T7>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7]);

    /// <summary>Supplies one degree-7 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7]);

    /// <summary>Supplies one degree-7 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6,
            value7)]);

    /// <summary>Uses a degree-7 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 8 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8]);

    /// <summary>Supplies one degree-8 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8]);

    /// <summary>Supplies one degree-8 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8)]);

    /// <summary>Uses a degree-8 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 9 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9]);

    /// <summary>Supplies one degree-9 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9]);

    /// <summary>Supplies one degree-9 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9)]);

    /// <summary>Uses a degree-9 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 10 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10]);

    /// <summary>Supplies one degree-10 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10]);

    /// <summary>Supplies one degree-10 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10)]);

    /// <summary>Uses a degree-10 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 11 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11]);

    /// <summary>Supplies one degree-11 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10,
            value11]);

    /// <summary>Supplies one degree-11 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11)]);

    /// <summary>Uses a degree-11 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 12 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12]);

    /// <summary>Supplies one degree-12 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12]);

    /// <summary>Supplies one degree-12 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12)]);

    /// <summary>Uses a degree-12 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 13 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13]);

    /// <summary>Supplies one degree-13 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13]);

    /// <summary>Supplies one degree-13 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13)]);

    /// <summary>Uses a degree-13 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 14 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14)
            =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14]);

    /// <summary>Supplies one degree-14 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14]);

    /// <summary>Supplies one degree-14 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14)]);

    /// <summary>Uses a degree-14 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> source) => SelectQuery(state,
            source);

    /// <summary>Declares a keyed command with 15 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15]);

    /// <summary>Supplies one degree-15 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15]);

    /// <summary>Supplies one degree-15 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15)]);

    /// <summary>Uses a degree-15 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> source) => SelectQuery(state,
            source);

    /// <summary>Declares a keyed command with 16 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15, Field<T16> column16) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15, column16]);

    /// <summary>Supplies one degree-16 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15, Field<T16> value16) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16]);

    /// <summary>Supplies one degree-16 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15), state.Capture(15, value16)]);

    /// <summary>Uses a degree-16 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> source) =>
            SelectQuery(state, source);

    /// <summary>Declares a keyed command with 17 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15, Field<T16> column16, Field<T17> column17) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15, column16, column17]);

    /// <summary>Supplies one degree-17 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15, Field<T16> value16, Field<T17>
            value17) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17]);

    /// <summary>Supplies one degree-17 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15), state.Capture(15, value16), state.Capture(16, value17)]);

    /// <summary>Uses a degree-17 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> source) =>
            SelectQuery(state, source);

    /// <summary>Declares a keyed command with 18 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15, column16, column17, column18]);

    /// <summary>Supplies one degree-18 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>
            state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15, Field<T16> value16, Field<T17>
            value17, Field<T18> value18) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18]);

    /// <summary>Supplies one degree-18 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>
            state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18
            value18) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15), state.Capture(15, value16), state.Capture(16, value17), state.Capture(17,
            value18)]);

    /// <summary>Uses a degree-18 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
            T18>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>
            state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> source) =>
            SelectQuery(state, source);

    /// <summary>Declares a keyed command with 19 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19)
            =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15, column16, column17, column18, column19]);

    /// <summary>Supplies one degree-19 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>
            state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15, Field<T16> value16, Field<T17>
            value17, Field<T18> value18, Field<T19> value19) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19]);

    /// <summary>Supplies one degree-19 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>
            state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18
            value18, T19 value19) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15), state.Capture(15, value16), state.Capture(16, value17), state.Capture(17,
            value18), state.Capture(18, value19)]);

    /// <summary>Uses a degree-19 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>
            state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> source) =>
            SelectQuery(state, source);

    /// <summary>Declares a keyed command with 20 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
            Field<T20> column20) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15, column16, column17, column18, column19,
            column20]);

    /// <summary>Supplies one degree-20 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15, Field<T16> value16, Field<T17>
            value17, Field<T18> value18, Field<T19> value19, Field<T20> value20) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19, value20]);

    /// <summary>Supplies one degree-20 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18
            value18, T19 value19, T20 value20) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15), state.Capture(15, value16), state.Capture(16, value17), state.Capture(17,
            value18), state.Capture(18, value19), state.Capture(19, value20)]);

    /// <summary>Uses a degree-20 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>
            source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 21 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
            Field<T20> column20, Field<T21> column21) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15, column16, column17, column18, column19,
            column20, column21]);

    /// <summary>Supplies one degree-21 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15, Field<T16> value16, Field<T17>
            value17, Field<T18> value18, Field<T19> value19, Field<T20> value20, Field<T21> value21) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19, value20, value21]);

    /// <summary>Supplies one degree-21 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18
            value18, T19 value19, T20 value20, T21 value21) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15), state.Capture(15, value16), state.Capture(16, value17), state.Capture(17,
            value18), state.Capture(18, value19), state.Capture(19, value20), state.Capture(20, value21)]);

    /// <summary>Uses a degree-21 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>
            source) => SelectQuery(state, source);

    /// <summary>Declares a keyed command with 22 typed target columns.</summary>
    public static KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21, T22>
        Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21,
            T22>(
        this MergeTarget target, Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4,
            Field<T5> column5, Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9,
            Field<T10> column10, Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
            Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
            Field<T20> column20, Field<T21> column21, Field<T22> column22) =>
        new(target.Target, [column1, column2, column3, column4, column5, column6, column7, column8, column9,
            column10, column11, column12, column13, column14, column15, column16, column17, column18, column19,
            column20, column21, column22]);

    /// <summary>Supplies one degree-22 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21, T22>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21, T22> state,
        Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4, Field<T5> value5, Field<T6> value6,
            Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10> value10, Field<T11> value11, Field<T12>
            value12, Field<T13> value13, Field<T14> value14, Field<T15> value15, Field<T16> value16, Field<T17>
            value17, Field<T18> value18, Field<T19> value19, Field<T20> value20, Field<T21> value21, Field<T22>
            value22) =>
        ValuesRow(state, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19, value20, value21, value22]);

    /// <summary>Supplies one degree-22 keyed value row.</summary>
    public static KeyedMerge Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21, T22>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21, T22> state,
        T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10
            value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18
            value18, T19 value19, T20 value20, T21 value21, T22 value22) =>
        ValuesRow(state, [state.Capture(0, value1), state.Capture(1, value2), state.Capture(2, value3),
            state.Capture(3, value4), state.Capture(4, value5), state.Capture(5, value6), state.Capture(6, value7),
            state.Capture(7, value8), state.Capture(8, value9), state.Capture(9, value10), state.Capture(10,
            value11), state.Capture(11, value12), state.Capture(12, value13), state.Capture(13, value14),
            state.Capture(14, value15), state.Capture(15, value16), state.Capture(16, value17), state.Capture(17,
            value18), state.Capture(18, value19), state.Capture(19, value20), state.Capture(20, value21),
            state.Capture(21, value22)]);

    /// <summary>Uses a degree-22 query with corresponding static field carriers.</summary>
    public static KeyedMerge Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18,
            T19, T20, T21, T22>(
        this KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19,
            T20, T21, T22> state,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21,
            T22>> source) => SelectQuery(state, source);
}
