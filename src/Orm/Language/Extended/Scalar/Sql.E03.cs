// SQL semantics reference: jOOQ 3.21.10, commit 3c58109e7ab69772de75e640852935ee7e284177.
// Independently implemented C# forms freeze raw arguments and preserve explicit SQL handles.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs the SQL CharLength operation.</summary>
    public static Field<int> CharLength(string value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL CharLength operation.</summary>
    public static Field<int> CharLength(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL CharLength operation for nullable operands.</summary>
    public static Field<int?> CharLengthNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL CharLength operation for nullable operands.</summary>
    public static Field<int?> CharLengthNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL OctetLength operation.</summary>
    public static Field<int> OctetLength(string value) =>
        ScalarFunctions.Create(FunctionId.OctetLength, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL OctetLength operation.</summary>
    public static Field<int> OctetLength(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.OctetLength, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL OctetLength operation for nullable operands.</summary>
    public static Field<int?> OctetLengthNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.OctetLength, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL OctetLength operation for nullable operands.</summary>
    public static Field<int?> OctetLengthNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.OctetLength, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(string text, int start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(Field<string> text, int start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            text, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(string text, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), start);

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(Field<string> text, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            text, start);

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(string? text, int? start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(Field<string?> text, int? start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(string? text, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), start);

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(Field<string?> text, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            text, start);

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(string text, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(Field<string> text, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            text, ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(string text, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(Field<string> text, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            text, start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(string text, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(Field<string> text, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            text, ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(string text, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), start, length);

    /// <summary>Constructs the SQL Substring operation.</summary>
    public static Field<string> Substring(Field<string> text, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.Text,
            text, start, length);

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(string? text, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(Field<string?> text, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(string? text, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(Field<string?> text, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            text, start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(string? text, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(Field<string?> text, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(string? text, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), start, length);

    /// <summary>Constructs the SQL Substring operation for nullable operands.</summary>
    public static Field<string?> SubstringNullable(Field<string?> text, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Substring, SqlTypes.NullableText,
            text, start, length);

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(string text, int start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(Field<string> text, int start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            text, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(string text, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), start);

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(Field<string> text, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            text, start);

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(string? text, int? start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(Field<string?> text, int? start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(string? text, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), start);

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(Field<string?> text, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            text, start);

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(string text, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(Field<string> text, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            text, ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(string text, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(Field<string> text, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            text, start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(string text, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(Field<string> text, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            text, ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(string text, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), start, length);

    /// <summary>Constructs the SQL Mid operation.</summary>
    public static Field<string> Mid(Field<string> text, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.Text,
            text, start, length);

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(string? text, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(Field<string?> text, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(string? text, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(Field<string?> text, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            text, start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(string? text, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(Field<string?> text, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(string? text, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), start, length);

    /// <summary>Constructs the SQL Mid operation for nullable operands.</summary>
    public static Field<string?> MidNullable(Field<string?> text, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Mid, SqlTypes.NullableText,
            text, start, length);

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(string text, string search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(search, SqlTypes.Text));

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(Field<string> text, string search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            text, ExpressionOperand.Capture(search, SqlTypes.Text));

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(string text, Field<string> search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), search);

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(Field<string> text, Field<string> search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            text, search);

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(string? text, string? search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(search, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(Field<string?> text, string? search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(search, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(string? text, Field<string?> search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), search);

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(Field<string?> text, Field<string?> search) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            text, search);

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(string text, string search, string replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(search, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(Field<string> text, string search, string replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            text, ExpressionOperand.Capture(search, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(string text, Field<string> search, string replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), search, ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(Field<string> text, Field<string> search, string replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            text, search, ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(string text, string search, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(search, SqlTypes.Text), replacement);

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(Field<string> text, string search, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            text, ExpressionOperand.Capture(search, SqlTypes.Text), replacement);

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(string text, Field<string> search, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            ExpressionOperand.Capture(text, SqlTypes.Text), search, replacement);

    /// <summary>Constructs the SQL Replace operation.</summary>
    public static Field<string> Replace(Field<string> text, Field<string> search, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.Text,
            text, search, replacement);

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(string? text, string? search, string? replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(search, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(Field<string?> text, string? search, string? replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(search, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(string? text, Field<string?> search, string? replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), search, ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(Field<string?> text, Field<string?> search, string? replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            text, search, ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(string? text, string? search, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), ExpressionOperand.Capture(search, SqlTypes.NullableText), replacement);

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(Field<string?> text, string? search, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            text, ExpressionOperand.Capture(search, SqlTypes.NullableText), replacement);

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(string? text, Field<string?> search, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            ExpressionOperand.Capture(text, SqlTypes.NullableText), search, replacement);

    /// <summary>Constructs the SQL Replace operation for nullable operands.</summary>
    public static Field<string?> ReplaceNullable(Field<string?> text, Field<string?> search, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.Replace, SqlTypes.NullableText,
            text, search, replacement);

    /// <summary>Constructs the SQL Trim operation.</summary>
    public static Field<string> Trim(string value) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Trim operation.</summary>
    public static Field<string> Trim(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Trim operation for nullable operands.</summary>
    public static Field<string?> TrimNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Trim operation for nullable operands.</summary>
    public static Field<string?> TrimNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Ltrim operation.</summary>
    public static Field<string> Ltrim(string value) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Ltrim operation.</summary>
    public static Field<string> Ltrim(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Ltrim operation for nullable operands.</summary>
    public static Field<string?> LtrimNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Ltrim operation for nullable operands.</summary>
    public static Field<string?> LtrimNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Rtrim operation.</summary>
    public static Field<string> Rtrim(string value) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Rtrim operation.</summary>
    public static Field<string> Rtrim(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Rtrim operation for nullable operands.</summary>
    public static Field<string?> RtrimNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Rtrim operation for nullable operands.</summary>
    public static Field<string?> RtrimNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Reverse operation.</summary>
    public static Field<string> Reverse(string value) =>
        ScalarFunctions.Create(FunctionId.Reverse, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Reverse operation.</summary>
    public static Field<string> Reverse(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Reverse, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Reverse operation for nullable operands.</summary>
    public static Field<string?> ReverseNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Reverse, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Reverse operation for nullable operands.</summary>
    public static Field<string?> ReverseNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Reverse, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Ascii operation.</summary>
    public static Field<int> Ascii(string value) =>
        ScalarFunctions.Create(FunctionId.Ascii, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Ascii operation.</summary>
    public static Field<int> Ascii(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Ascii, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Ascii operation for nullable operands.</summary>
    public static Field<int?> AsciiNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Ascii, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Ascii operation for nullable operands.</summary>
    public static Field<int?> AsciiNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Ascii, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL BitLength operation.</summary>
    public static Field<int> BitLength(string value) =>
        ScalarFunctions.Create(FunctionId.BitLength, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL BitLength operation.</summary>
    public static Field<int> BitLength(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.BitLength, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL BitLength operation for nullable operands.</summary>
    public static Field<int?> BitLengthNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.BitLength, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL BitLength operation for nullable operands.</summary>
    public static Field<int?> BitLengthNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.BitLength, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Chr operation.</summary>
    public static Field<string?> Chr(int value) =>
        ScalarFunctions.Create(FunctionId.Chr, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.Int32));

    /// <summary>Constructs the SQL Chr operation.</summary>
    public static Field<string?> Chr(Field<int> value) =>
        ScalarFunctions.Create(FunctionId.Chr, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Chr operation for nullable operands.</summary>
    public static Field<string?> ChrNullable(int? value) =>
        ScalarFunctions.Create(FunctionId.Chr, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Chr operation for nullable operands.</summary>
    public static Field<string?> ChrNullable(Field<int?> value) =>
        ScalarFunctions.Create(FunctionId.Chr, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Space operation.</summary>
    public static Field<string?> Space(int value) =>
        ScalarFunctions.Create(FunctionId.Space, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.Int32));

    /// <summary>Constructs the SQL Space operation.</summary>
    public static Field<string?> Space(Field<int> value) =>
        ScalarFunctions.Create(FunctionId.Space, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Space operation for nullable operands.</summary>
    public static Field<string?> SpaceNullable(int? value) =>
        ScalarFunctions.Create(FunctionId.Space, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Space operation for nullable operands.</summary>
    public static Field<string?> SpaceNullable(Field<int?> value) =>
        ScalarFunctions.Create(FunctionId.Space, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Left operation.</summary>
    public static Field<string> Left(string value, int length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Left operation.</summary>
    public static Field<string> Left(Field<string> value, int length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.Text,
            value, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Left operation.</summary>
    public static Field<string> Left(string value, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), length);

    /// <summary>Constructs the SQL Left operation.</summary>
    public static Field<string> Left(Field<string> value, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.Text,
            value, length);

    /// <summary>Constructs the SQL Left operation for nullable operands.</summary>
    public static Field<string?> LeftNullable(string? value, int? length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Left operation for nullable operands.</summary>
    public static Field<string?> LeftNullable(Field<string?> value, int? length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.NullableText,
            value, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Left operation for nullable operands.</summary>
    public static Field<string?> LeftNullable(string? value, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), length);

    /// <summary>Constructs the SQL Left operation for nullable operands.</summary>
    public static Field<string?> LeftNullable(Field<string?> value, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Left, SqlTypes.NullableText,
            value, length);

    /// <summary>Constructs the SQL Right operation.</summary>
    public static Field<string> Right(string value, int length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Right operation.</summary>
    public static Field<string> Right(Field<string> value, int length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.Text,
            value, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Right operation.</summary>
    public static Field<string> Right(string value, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), length);

    /// <summary>Constructs the SQL Right operation.</summary>
    public static Field<string> Right(Field<string> value, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.Text,
            value, length);

    /// <summary>Constructs the SQL Right operation for nullable operands.</summary>
    public static Field<string?> RightNullable(string? value, int? length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Right operation for nullable operands.</summary>
    public static Field<string?> RightNullable(Field<string?> value, int? length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.NullableText,
            value, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Right operation for nullable operands.</summary>
    public static Field<string?> RightNullable(string? value, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), length);

    /// <summary>Constructs the SQL Right operation for nullable operands.</summary>
    public static Field<string?> RightNullable(Field<string?> value, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Right, SqlTypes.NullableText,
            value, length);

    /// <summary>Constructs the SQL Repeat operation.</summary>
    public static Field<string> Repeat(string value, int count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(count, SqlTypes.Int32));

    /// <summary>Constructs the SQL Repeat operation.</summary>
    public static Field<string> Repeat(Field<string> value, int count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.Text,
            value, ExpressionOperand.Capture(count, SqlTypes.Int32));

    /// <summary>Constructs the SQL Repeat operation.</summary>
    public static Field<string> Repeat(string value, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), count);

    /// <summary>Constructs the SQL Repeat operation.</summary>
    public static Field<string> Repeat(Field<string> value, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.Text,
            value, count);

    /// <summary>Constructs the SQL Repeat operation for nullable operands.</summary>
    public static Field<string?> RepeatNullable(string? value, int? count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(count, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Repeat operation for nullable operands.</summary>
    public static Field<string?> RepeatNullable(Field<string?> value, int? count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.NullableText,
            value, ExpressionOperand.Capture(count, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Repeat operation for nullable operands.</summary>
    public static Field<string?> RepeatNullable(string? value, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), count);

    /// <summary>Constructs the SQL Repeat operation for nullable operands.</summary>
    public static Field<string?> RepeatNullable(Field<string?> value, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.Repeat, SqlTypes.NullableText,
            value, count);

    /// <summary>Constructs the SQL Lower operation.</summary>
    public static Field<string> Lower(string value) =>
        ScalarFunctions.Create(FunctionId.Lower, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Lower operation.</summary>
    public static Field<string> Lower(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Lower, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Lower operation for nullable operands.</summary>
    public static Field<string?> LowerNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Lower, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Lower operation for nullable operands.</summary>
    public static Field<string?> LowerNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Lower, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Upper operation.</summary>
    public static Field<string> Upper(string value) =>
        ScalarFunctions.Create(FunctionId.Upper, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Upper operation.</summary>
    public static Field<string> Upper(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Upper, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Upper operation for nullable operands.</summary>
    public static Field<string?> UpperNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Upper, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Upper operation for nullable operands.</summary>
    public static Field<string?> UpperNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Upper, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Md5 operation.</summary>
    public static Field<string> Md5(string value) =>
        ScalarFunctions.Create(FunctionId.Md5, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Md5 operation.</summary>
    public static Field<string> Md5(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.Md5, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Md5 operation for nullable operands.</summary>
    public static Field<string?> Md5Nullable(string? value) =>
        ScalarFunctions.Create(FunctionId.Md5, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Md5 operation for nullable operands.</summary>
    public static Field<string?> Md5Nullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.Md5, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Concat operation.</summary>
    public static Field<string> Concat(string left, string right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.Text,
            ExpressionOperand.Capture(left, SqlTypes.Text), ExpressionOperand.Capture(right, SqlTypes.Text));

    /// <summary>Constructs the SQL Concat operation.</summary>
    public static Field<string> Concat(Field<string> left, string right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.Text,
            left, ExpressionOperand.Capture(right, SqlTypes.Text));

    /// <summary>Constructs the SQL Concat operation.</summary>
    public static Field<string> Concat(string left, Field<string> right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.Text,
            ExpressionOperand.Capture(left, SqlTypes.Text), right);

    /// <summary>Constructs the SQL Concat operation.</summary>
    public static Field<string> Concat(Field<string> left, Field<string> right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.Text,
            left, right);

    /// <summary>Constructs the SQL Concat operation for nullable operands.</summary>
    public static Field<string?> ConcatNullable(string? left, string? right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.NullableText,
            ExpressionOperand.Capture(left, SqlTypes.NullableText), ExpressionOperand.Capture(right, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Concat operation for nullable operands.</summary>
    public static Field<string?> ConcatNullable(Field<string?> left, string? right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.NullableText,
            left, ExpressionOperand.Capture(right, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Concat operation for nullable operands.</summary>
    public static Field<string?> ConcatNullable(string? left, Field<string?> right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.NullableText,
            ExpressionOperand.Capture(left, SqlTypes.NullableText), right);

    /// <summary>Constructs the SQL Concat operation for nullable operands.</summary>
    public static Field<string?> ConcatNullable(Field<string?> left, Field<string?> right) =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.NullableText,
            left, right);

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(string source, string delimiter, int part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(delimiter, SqlTypes.Text), ExpressionOperand.Capture(part, SqlTypes.Int32));

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(Field<string> source, string delimiter, int part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.Text), ExpressionOperand.Capture(part, SqlTypes.Int32));

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(string source, Field<string> delimiter, int part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), delimiter, ExpressionOperand.Capture(part, SqlTypes.Int32));

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(Field<string> source, Field<string> delimiter, int part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            source, delimiter, ExpressionOperand.Capture(part, SqlTypes.Int32));

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(string source, string delimiter, Field<int> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(delimiter, SqlTypes.Text), part);

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(Field<string> source, string delimiter, Field<int> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.Text), part);

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(string source, Field<string> delimiter, Field<int> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), delimiter, part);

    /// <summary>Constructs the SQL SplitPart operation.</summary>
    public static Field<string> SplitPart(Field<string> source, Field<string> delimiter, Field<int> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.Text,
            source, delimiter, part);

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(string? source, string? delimiter, int? part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), ExpressionOperand.Capture(part, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(Field<string?> source, string? delimiter, int? part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), ExpressionOperand.Capture(part, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(string? source, Field<string?> delimiter, int? part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), delimiter, ExpressionOperand.Capture(part, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(Field<string?> source, Field<string?> delimiter, int? part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            source, delimiter, ExpressionOperand.Capture(part, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(string? source, string? delimiter, Field<int?> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), part);

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(Field<string?> source, string? delimiter, Field<int?> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), part);

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(string? source, Field<string?> delimiter, Field<int?> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), delimiter, part);

    /// <summary>Constructs the SQL SplitPart operation for nullable operands.</summary>
    public static Field<string?> SplitPartNullable(Field<string?> source, Field<string?> delimiter, Field<int?> part) =>
        ScalarFunctions.Create(FunctionId.SplitPart, SqlTypes.NullableText,
            source, delimiter, part);

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(string source, string delimiter, int count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(delimiter, SqlTypes.Text), ExpressionOperand.Capture(count, SqlTypes.Int32));

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(Field<string> source, string delimiter, int count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.Text), ExpressionOperand.Capture(count, SqlTypes.Int32));

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(string source, Field<string> delimiter, int count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), delimiter, ExpressionOperand.Capture(count, SqlTypes.Int32));

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(Field<string> source, Field<string> delimiter, int count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            source, delimiter, ExpressionOperand.Capture(count, SqlTypes.Int32));

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(string source, string delimiter, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(delimiter, SqlTypes.Text), count);

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(Field<string> source, string delimiter, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.Text), count);

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(string source, Field<string> delimiter, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), delimiter, count);

    /// <summary>Constructs the SQL SubstringIndex operation.</summary>
    public static Field<string> SubstringIndex(Field<string> source, Field<string> delimiter, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.Text,
            source, delimiter, count);

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(string? source, string? delimiter, int? count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), ExpressionOperand.Capture(count, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(Field<string?> source, string? delimiter, int? count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), ExpressionOperand.Capture(count, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(string? source, Field<string?> delimiter, int? count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), delimiter, ExpressionOperand.Capture(count, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(Field<string?> source, Field<string?> delimiter, int? count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            source, delimiter, ExpressionOperand.Capture(count, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(string? source, string? delimiter, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), count);

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(Field<string?> source, string? delimiter, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(delimiter, SqlTypes.NullableText), count);

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(string? source, Field<string?> delimiter, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), delimiter, count);

    /// <summary>Constructs the SQL SubstringIndex operation for nullable operands.</summary>
    public static Field<string?> SubstringIndexNullable(Field<string?> source, Field<string?> delimiter, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.SubstringIndex, SqlTypes.NullableText,
            source, delimiter, count);

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(string source, string search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(search, SqlTypes.Text));

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(Field<string> source, string search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            source, ExpressionOperand.Capture(search, SqlTypes.Text));

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(string source, Field<string> search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Text), search);

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(Field<string> source, Field<string> search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            source, search);

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(string? source, string? search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(search, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(Field<string?> source, string? search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            source, ExpressionOperand.Capture(search, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(string? source, Field<string?> search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), search);

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(Field<string?> source, Field<string?> search) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            source, search);

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(string source, string search, int start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(search, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(Field<string> source, string search, int start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            source, ExpressionOperand.Capture(search, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(string source, Field<string> search, int start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Text), search, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(Field<string> source, Field<string> search, int start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            source, search, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(string source, string search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(search, SqlTypes.Text), start);

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(Field<string> source, string search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            source, ExpressionOperand.Capture(search, SqlTypes.Text), start);

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(string source, Field<string> search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Text), search, start);

    /// <summary>Constructs the SQL Position operation.</summary>
    public static Field<int> Position(Field<string> source, Field<string> search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.Int32,
            source, search, start);

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(string? source, string? search, int? start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(search, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(Field<string?> source, string? search, int? start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            source, ExpressionOperand.Capture(search, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(string? source, Field<string?> search, int? start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), search, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(Field<string?> source, Field<string?> search, int? start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            source, search, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(string? source, string? search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(search, SqlTypes.NullableText), start);

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(Field<string?> source, string? search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            source, ExpressionOperand.Capture(search, SqlTypes.NullableText), start);

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(string? source, Field<string?> search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), search, start);

    /// <summary>Constructs the SQL Position operation for nullable operands.</summary>
    public static Field<int?> PositionNullable(Field<string?> source, Field<string?> search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Position, SqlTypes.NullableInt32,
            source, search, start);

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(string source, string from, string to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(from, SqlTypes.Text), ExpressionOperand.Capture(to, SqlTypes.Text));

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(Field<string> source, string from, string to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            source, ExpressionOperand.Capture(from, SqlTypes.Text), ExpressionOperand.Capture(to, SqlTypes.Text));

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(string source, Field<string> from, string to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), from, ExpressionOperand.Capture(to, SqlTypes.Text));

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(Field<string> source, Field<string> from, string to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            source, from, ExpressionOperand.Capture(to, SqlTypes.Text));

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(string source, string from, Field<string> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(from, SqlTypes.Text), to);

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(Field<string> source, string from, Field<string> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            source, ExpressionOperand.Capture(from, SqlTypes.Text), to);

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(string source, Field<string> from, Field<string> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), from, to);

    /// <summary>Constructs the SQL Translate operation.</summary>
    public static Field<string> Translate(Field<string> source, Field<string> from, Field<string> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.Text,
            source, from, to);

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(string? source, string? from, string? to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(from, SqlTypes.NullableText), ExpressionOperand.Capture(to, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(Field<string?> source, string? from, string? to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(from, SqlTypes.NullableText), ExpressionOperand.Capture(to, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(string? source, Field<string?> from, string? to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), from, ExpressionOperand.Capture(to, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(Field<string?> source, Field<string?> from, string? to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            source, from, ExpressionOperand.Capture(to, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(string? source, string? from, Field<string?> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(from, SqlTypes.NullableText), to);

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(Field<string?> source, string? from, Field<string?> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(from, SqlTypes.NullableText), to);

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(string? source, Field<string?> from, Field<string?> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), from, to);

    /// <summary>Constructs the SQL Translate operation for nullable operands.</summary>
    public static Field<string?> TranslateNullable(Field<string?> source, Field<string?> from, Field<string?> to) =>
        ScalarFunctions.Create(FunctionId.Translate, SqlTypes.NullableText,
            source, from, to);

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(string source, int length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(Field<string> source, int length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            source, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(string source, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), length);

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(Field<string> source, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            source, length);

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(string? source, int? length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(Field<string?> source, int? length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(string? source, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), length);

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(Field<string?> source, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            source, length);

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(string source, int length, string padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32), ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(Field<string> source, int length, string padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            source, ExpressionOperand.Capture(length, SqlTypes.Int32), ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(string source, Field<int> length, string padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), length, ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(Field<string> source, Field<int> length, string padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            source, length, ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(string source, int length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32), padding);

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(Field<string> source, int length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            source, ExpressionOperand.Capture(length, SqlTypes.Int32), padding);

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(string source, Field<int> length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), length, padding);

    /// <summary>Constructs the SQL Lpad operation.</summary>
    public static Field<string> Lpad(Field<string> source, Field<int> length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.Text,
            source, length, padding);

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(string? source, int? length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32), ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(Field<string?> source, int? length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(length, SqlTypes.NullableInt32), ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(string? source, Field<int?> length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), length, ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(Field<string?> source, Field<int?> length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            source, length, ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(string? source, int? length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32), padding);

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(Field<string?> source, int? length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(length, SqlTypes.NullableInt32), padding);

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(string? source, Field<int?> length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), length, padding);

    /// <summary>Constructs the SQL Lpad operation for nullable operands.</summary>
    public static Field<string?> LpadNullable(Field<string?> source, Field<int?> length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Lpad, SqlTypes.NullableText,
            source, length, padding);

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(string source, int length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(Field<string> source, int length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            source, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(string source, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), length);

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(Field<string> source, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            source, length);

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(string? source, int? length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(Field<string?> source, int? length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(string? source, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), length);

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(Field<string?> source, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            source, length);

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(string source, int length, string padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32), ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(Field<string> source, int length, string padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            source, ExpressionOperand.Capture(length, SqlTypes.Int32), ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(string source, Field<int> length, string padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), length, ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(Field<string> source, Field<int> length, string padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            source, length, ExpressionOperand.Capture(padding, SqlTypes.Text));

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(string source, int length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(length, SqlTypes.Int32), padding);

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(Field<string> source, int length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            source, ExpressionOperand.Capture(length, SqlTypes.Int32), padding);

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(string source, Field<int> length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), length, padding);

    /// <summary>Constructs the SQL Rpad operation.</summary>
    public static Field<string> Rpad(Field<string> source, Field<int> length, Field<string> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.Text,
            source, length, padding);

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(string? source, int? length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32), ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(Field<string?> source, int? length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(length, SqlTypes.NullableInt32), ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(string? source, Field<int?> length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), length, ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(Field<string?> source, Field<int?> length, string? padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            source, length, ExpressionOperand.Capture(padding, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(string? source, int? length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(length, SqlTypes.NullableInt32), padding);

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(Field<string?> source, int? length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(length, SqlTypes.NullableInt32), padding);

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(string? source, Field<int?> length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), length, padding);

    /// <summary>Constructs the SQL Rpad operation for nullable operands.</summary>
    public static Field<string?> RpadNullable(Field<string?> source, Field<int?> length, Field<string?> padding) =>
        ScalarFunctions.Create(FunctionId.Rpad, SqlTypes.NullableText,
            source, length, padding);

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(string source, string pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(pattern, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(Field<string> source, string pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            source, ExpressionOperand.Capture(pattern, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(string source, Field<string> pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), pattern, ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(Field<string> source, Field<string> pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            source, pattern, ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(string source, string pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(pattern, SqlTypes.Text), replacement);

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(Field<string> source, string pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            source, ExpressionOperand.Capture(pattern, SqlTypes.Text), replacement);

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(string source, Field<string> pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), pattern, replacement);

    /// <summary>Constructs the SQL RegexpReplaceAll operation.</summary>
    public static Field<string> RegexpReplaceAll(Field<string> source, Field<string> pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.Text,
            source, pattern, replacement);

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(string? source, string? pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(pattern, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(Field<string?> source, string? pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(pattern, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(string? source, Field<string?> pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), pattern, ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(Field<string?> source, Field<string?> pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            source, pattern, ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(string? source, string? pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(pattern, SqlTypes.NullableText), replacement);

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(Field<string?> source, string? pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(pattern, SqlTypes.NullableText), replacement);

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(string? source, Field<string?> pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), pattern, replacement);

    /// <summary>Constructs the SQL RegexpReplaceAll operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceAllNullable(Field<string?> source, Field<string?> pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceAll, SqlTypes.NullableText,
            source, pattern, replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(string source, string pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(pattern, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(Field<string> source, string pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            source, ExpressionOperand.Capture(pattern, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(string source, Field<string> pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), pattern, ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(Field<string> source, Field<string> pattern, string replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            source, pattern, ExpressionOperand.Capture(replacement, SqlTypes.Text));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(string source, string pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(pattern, SqlTypes.Text), replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(Field<string> source, string pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            source, ExpressionOperand.Capture(pattern, SqlTypes.Text), replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(string source, Field<string> pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), pattern, replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation.</summary>
    public static Field<string> RegexpReplaceFirst(Field<string> source, Field<string> pattern, Field<string> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.Text,
            source, pattern, replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(string? source, string? pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(pattern, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(Field<string?> source, string? pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(pattern, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(string? source, Field<string?> pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), pattern, ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(Field<string?> source, Field<string?> pattern, string? replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            source, pattern, ExpressionOperand.Capture(replacement, SqlTypes.NullableText));

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(string? source, string? pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(pattern, SqlTypes.NullableText), replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(Field<string?> source, string? pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(pattern, SqlTypes.NullableText), replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(string? source, Field<string?> pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), pattern, replacement);

    /// <summary>Constructs the SQL RegexpReplaceFirst operation for nullable operands.</summary>
    public static Field<string?> RegexpReplaceFirstNullable(Field<string?> source, Field<string?> pattern, Field<string?> replacement) =>
        ScalarFunctions.Create(FunctionId.RegexpReplaceFirst, SqlTypes.NullableText,
            source, pattern, replacement);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, string replacement, int start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, string replacement, int start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, Field<string> replacement, int start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), replacement, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, Field<string> replacement, int start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, string replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text), start);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, string replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Text), start);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, Field<string> replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), replacement, start);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, Field<string> replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, replacement, start);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, string? replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, string? replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, Field<string?> replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, Field<string?> replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, string? replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText), start);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, string? replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableText), start);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, Field<string?> replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), replacement, start);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, Field<string?> replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, replacement, start);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, string replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, string replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, Field<string> replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, Field<string> replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, string replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text), start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, string replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Text), start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, Field<string> replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), replacement, start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, Field<string> replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, replacement, start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, string replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, string replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Text), ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, Field<string> replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, Field<string> replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, string replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), ExpressionOperand.Capture(replacement, SqlTypes.Text), start, length);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, string replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Text), start, length);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(string source, Field<string> replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            ExpressionOperand.Capture(source, SqlTypes.Text), replacement, start, length);

    /// <summary>Constructs the SQL Overlay operation.</summary>
    public static Field<string> Overlay(Field<string> source, Field<string> replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.Text,
            source, replacement, start, length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, string? replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, string? replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, Field<string?> replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, Field<string?> replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, string? replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText), start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, string? replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableText), start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, Field<string?> replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), replacement, start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, Field<string?> replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, replacement, start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, string? replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, string? replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableText), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, Field<string?> replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, Field<string?> replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, string? replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), ExpressionOperand.Capture(replacement, SqlTypes.NullableText), start, length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, string? replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableText), start, length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(string? source, Field<string?> replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            ExpressionOperand.Capture(source, SqlTypes.NullableText), replacement, start, length);

    /// <summary>Constructs the SQL Overlay operation for nullable operands.</summary>
    public static Field<string?> OverlayNullable(Field<string?> source, Field<string?> replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.Overlay, SqlTypes.NullableText,
            source, replacement, start, length);

    /// <summary>Constructs the SQL ToHex operation.</summary>
    public static Field<string> ToHex(int value) =>
        ScalarFunctions.Create(FunctionId.ToHex, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Int32));

    /// <summary>Constructs the SQL ToHex operation.</summary>
    public static Field<string> ToHex(Field<int> value) =>
        ScalarFunctions.Create(FunctionId.ToHex, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL ToHex operation for nullable operands.</summary>
    public static Field<string?> ToHexNullable(int? value) =>
        ScalarFunctions.Create(FunctionId.ToHex, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL ToHex operation for nullable operands.</summary>
    public static Field<string?> ToHexNullable(Field<int?> value) =>
        ScalarFunctions.Create(FunctionId.ToHex, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Trim operation.</summary>
    public static Field<string> Trim(string value, string characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(characters, SqlTypes.Text));

    /// <summary>Constructs the SQL Trim operation.</summary>
    public static Field<string> Trim(Field<string> value, string characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.Text,
            value, ExpressionOperand.Capture(characters, SqlTypes.Text));

    /// <summary>Constructs the SQL Trim operation.</summary>
    public static Field<string> Trim(string value, Field<string> characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), characters);

    /// <summary>Constructs the SQL Trim operation.</summary>
    public static Field<string> Trim(Field<string> value, Field<string> characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.Text,
            value, characters);

    /// <summary>Constructs the SQL Trim operation for nullable operands.</summary>
    public static Field<string?> TrimNullable(string? value, string? characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(characters, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Trim operation for nullable operands.</summary>
    public static Field<string?> TrimNullable(Field<string?> value, string? characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.NullableText,
            value, ExpressionOperand.Capture(characters, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Trim operation for nullable operands.</summary>
    public static Field<string?> TrimNullable(string? value, Field<string?> characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), characters);

    /// <summary>Constructs the SQL Trim operation for nullable operands.</summary>
    public static Field<string?> TrimNullable(Field<string?> value, Field<string?> characters) =>
        ScalarFunctions.Create(FunctionId.Trim, SqlTypes.NullableText,
            value, characters);

    /// <summary>Constructs the SQL Ltrim operation.</summary>
    public static Field<string> Ltrim(string value, string characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(characters, SqlTypes.Text));

    /// <summary>Constructs the SQL Ltrim operation.</summary>
    public static Field<string> Ltrim(Field<string> value, string characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.Text,
            value, ExpressionOperand.Capture(characters, SqlTypes.Text));

    /// <summary>Constructs the SQL Ltrim operation.</summary>
    public static Field<string> Ltrim(string value, Field<string> characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), characters);

    /// <summary>Constructs the SQL Ltrim operation.</summary>
    public static Field<string> Ltrim(Field<string> value, Field<string> characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.Text,
            value, characters);

    /// <summary>Constructs the SQL Ltrim operation for nullable operands.</summary>
    public static Field<string?> LtrimNullable(string? value, string? characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(characters, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Ltrim operation for nullable operands.</summary>
    public static Field<string?> LtrimNullable(Field<string?> value, string? characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.NullableText,
            value, ExpressionOperand.Capture(characters, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Ltrim operation for nullable operands.</summary>
    public static Field<string?> LtrimNullable(string? value, Field<string?> characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), characters);

    /// <summary>Constructs the SQL Ltrim operation for nullable operands.</summary>
    public static Field<string?> LtrimNullable(Field<string?> value, Field<string?> characters) =>
        ScalarFunctions.Create(FunctionId.Ltrim, SqlTypes.NullableText,
            value, characters);

    /// <summary>Constructs the SQL Rtrim operation.</summary>
    public static Field<string> Rtrim(string value, string characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(characters, SqlTypes.Text));

    /// <summary>Constructs the SQL Rtrim operation.</summary>
    public static Field<string> Rtrim(Field<string> value, string characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.Text,
            value, ExpressionOperand.Capture(characters, SqlTypes.Text));

    /// <summary>Constructs the SQL Rtrim operation.</summary>
    public static Field<string> Rtrim(string value, Field<string> characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Text), characters);

    /// <summary>Constructs the SQL Rtrim operation.</summary>
    public static Field<string> Rtrim(Field<string> value, Field<string> characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.Text,
            value, characters);

    /// <summary>Constructs the SQL Rtrim operation for nullable operands.</summary>
    public static Field<string?> RtrimNullable(string? value, string? characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(characters, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Rtrim operation for nullable operands.</summary>
    public static Field<string?> RtrimNullable(Field<string?> value, string? characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.NullableText,
            value, ExpressionOperand.Capture(characters, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Rtrim operation for nullable operands.</summary>
    public static Field<string?> RtrimNullable(string? value, Field<string?> characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), characters);

    /// <summary>Constructs the SQL Rtrim operation for nullable operands.</summary>
    public static Field<string?> RtrimNullable(Field<string?> value, Field<string?> characters) =>
        ScalarFunctions.Create(FunctionId.Rtrim, SqlTypes.NullableText,
            value, characters);

    /// <summary>Constructs the SQL Digits operation.</summary>
    public static Field<string> Digits(int value) =>
        ScalarFunctions.Create(FunctionId.Digits, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Int32));

    /// <summary>Constructs the SQL Digits operation.</summary>
    public static Field<string> Digits(Field<int> value) =>
        ScalarFunctions.Create(FunctionId.Digits, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL Digits operation for nullable operands.</summary>
    public static Field<string?> DigitsNullable(int? value) =>
        ScalarFunctions.Create(FunctionId.Digits, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Digits operation for nullable operands.</summary>
    public static Field<string?> DigitsNullable(Field<int?> value) =>
        ScalarFunctions.Create(FunctionId.Digits, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL Length operation.</summary>
    public static Field<int> Length(string value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Text));

    /// <summary>Constructs the SQL Length operation.</summary>
    public static Field<int> Length(Field<string> value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Length operation for nullable operands.</summary>
    public static Field<int?> LengthNullable(string? value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableText));

    /// <summary>Constructs the SQL Length operation for nullable operands.</summary>
    public static Field<int?> LengthNullable(Field<string?> value) =>
        ScalarFunctions.Create(FunctionId.CharLength, SqlTypes.NullableInt32,
            value);

    /// <summary>Creates the empty concatenation, which evaluates to SQL NULL.</summary>
    public static Field<string?> Concat() =>
        ScalarFunctions.Create(FunctionId.Concat, SqlTypes.NullableText);

    /// <summary>Concatenates the captured strings in source order, propagating SQL NULL.</summary>
    public static Field<string?> Concat(params string?[] values) =>
        ScalarFunctions.VariadicText(FunctionId.Concat, null, values);

    /// <summary>Concatenates the supplied SQL fields in order.</summary>
    public static Field<string?> Concat(params Field<string?>[] values) =>
        ScalarFunctions.VariadicText(FunctionId.Concat, null, values);

    /// <summary>Appends a frozen list of string values to the first SQL field.</summary>
    public static Field<string?> Concat(Field<string?> first, params string?[] values) =>
        ScalarFunctions.VariadicText(FunctionId.Concat, first ?? throw new ArgumentNullException(nameof(first)), values);

    /// <summary>Appends a frozen list of text fields to the first SQL field.</summary>
    public static Field<string?> Concat(Field<string?> first, params Field<string?>[] values) =>
        ScalarFunctions.VariadicText(FunctionId.Concat, first ?? throw new ArgumentNullException(nameof(first)), values);

    /// <summary>Captures the characters as one suffix, preserving UTF-16 surrogate pairs.</summary>
    public static Field<string> Concat(Field<string> first, params char[] characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        return Concat(first, new string(characters));
    }

    /// <summary>Joins non-null strings using the captured separator.</summary>
    public static Field<string?> ConcatWs(string? separator, params string?[] values) =>
        ScalarFunctions.VariadicText(FunctionId.ConcatWs, ExpressionOperand.Capture(separator, SqlTypes.NullableText), values);

    /// <summary>Joins non-null fields using the captured separator.</summary>
    public static Field<string?> ConcatWs(string? separator, params Field<string?>[] values) =>
        ScalarFunctions.VariadicText(FunctionId.ConcatWs, ExpressionOperand.Capture(separator, SqlTypes.NullableText), values);

    /// <summary>Freezes the ordered field collection for a separated concatenation.</summary>
    public static Field<string?> ConcatWs(string? separator, IReadOnlyCollection<Field<string?>> values) =>
        ScalarFunctions.VariadicText(FunctionId.ConcatWs, ExpressionOperand.Capture(separator, SqlTypes.NullableText), values);

    /// <summary>Joins non-null strings using a SQL separator expression.</summary>
    public static Field<string?> ConcatWs(Field<string?> separator, params string?[] values) =>
        ScalarFunctions.VariadicText(FunctionId.ConcatWs, separator ?? throw new ArgumentNullException(nameof(separator)), values);

    /// <summary>Joins text fields using a SQL separator expression.</summary>
    public static Field<string?> ConcatWs(Field<string?> separator, params Field<string?>[] values) =>
        ScalarFunctions.VariadicText(FunctionId.ConcatWs, separator ?? throw new ArgumentNullException(nameof(separator)), values);

    /// <summary>Freezes the ordered field collection and preserves the separator's captures.</summary>
    public static Field<string?> ConcatWs(Field<string?> separator, IReadOnlyCollection<Field<string?>> values) =>
        ScalarFunctions.VariadicText(FunctionId.ConcatWs, separator ?? throw new ArgumentNullException(nameof(separator)), values);
}
