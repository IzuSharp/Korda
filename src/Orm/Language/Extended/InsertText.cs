namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Replaces a range of characters, in INSERT(source, start, length, replacement) order.</summary>
    public static Field<string> InsertText(Field<string> source, int start, int length, string replacement) =>
        Overlay(source, replacement, start, length);

    /// <summary>Replaces the specified range using typed SQL operands.</summary>
    public static Field<string> InsertText(Field<string> source, Field<int> start, Field<int> length, Field<string> replacement) =>
        Overlay(source, replacement, start, length);

    /// <summary>Replaces a range of characters and propagates SQL NULL.</summary>
    public static Field<string?> InsertTextNullable(Field<string?> source, int? start, int? length, string? replacement) =>
        OverlayNullable(source, replacement, start, length);

    /// <summary>Applies positional replacement to nullable typed SQL operands.</summary>
    public static Field<string?> InsertTextNullable(Field<string?> source, Field<int?> start, Field<int?> length, Field<string?> replacement) =>
        OverlayNullable(source, replacement, start, length);
}
