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
}
