namespace Korda.Orm;

/// <summary>The key of an SQL/JSON member, awaiting its typed value.</summary>
public sealed class SqlJsonKey
{
    private readonly Field<string> key;

    internal SqlJsonKey(Field<string> key) => this.key = key;

    /// <summary>Completes the member with a typed SQL expression.</summary>
    public SqlJsonEntry<T> Value<T>(Field<T> value) => Sql.JsonEntry(key, value);

    /// <summary>Completes the member by capturing a value at its source call.</summary>
    public SqlJsonEntry<T> Value<T>(T value, SqlType<T> type) => Sql.JsonEntry(key, value, type);

    /// <summary>Completes the member with a nullable scalar subquery of the declared result type.</summary>
    public SqlJsonEntry<TResult> Value<T,TResult>(Query<T> value, SqlType<TResult> result) => Sql.JsonEntry(key, value, result);
}

public static partial class Sql
{
    /// <summary>Starts an SQL/JSON member with a typed text expression.</summary>
    public static SqlJsonKey Key(Field<string> key) => new(key);

    /// <summary>Starts an SQL/JSON member by capturing its key.</summary>
    public static SqlJsonKey Key(string key) => Key(ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Uses a scalar subquery as a JSON member value, preserving SQL NULL for a missing row.</summary>
    public static SqlJsonEntry<TResult> JsonEntry<T,TResult>(Field<string> key, Query<T> value, SqlType<TResult> result)
    {
        var source = ScalarField(value);
        if (result.Descriptor.Nullability != SqlNullability.Nullable) throw SqlSemanticBuilder.TypeMismatch("JsonEntry.Subquery");
        SqlSemanticBuilder.RequireMatch(source.TypeDescriptor, result.Descriptor, "JsonEntry.Subquery", allowNullablePair: true);
        return JsonEntry(key, MakeScalar(value, result));
    }

    /// <summary>Captures a key and uses a typed scalar subquery as its value.</summary>
    public static SqlJsonEntry<TResult> JsonEntry<T,TResult>(string key, Query<T> value, SqlType<TResult> result) =>
        JsonEntry(ExpressionOperand.Capture(key, SqlTypes.Text), value, result);
}
