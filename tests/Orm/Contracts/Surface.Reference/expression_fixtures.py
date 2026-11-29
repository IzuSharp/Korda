"""Compile-only expression declarations from the fixed Language surface and ORM-EXPRESSIONS."""


def operands(carrier):
    return carrier, f"Param<{carrier}>", f"Field<{carrier}>"


def declaration(result, name, arguments, constraint=""):
    tail = f" where {constraint}" if constraint else ""
    return f"    public static {result} {name}({arguments}){tail} => throw null!;"


def fields():
    for name in ("Between", "NotBetween"):
        for lower in operands("T"):
            for upper in operands("T"):
                yield declaration("Condition", name + "<T>", f"this Field<T> value, {lower} lower, {upper} upper")
    yield declaration("Field<TTarget>", "Cast<TSource,TTarget>", "this Field<TSource> value, SqlType<TTarget> target")
    yield declaration("Field<T?>", "Nullable<T>", "this Field<T> value", "T : struct")
    yield declaration("Field<T?>", "NullableReference<T>", "this Field<T> value", "T : class")
    for name, constraint in (("Coalesce", "struct"), ("CoalesceReference", "class")):
        for rhs in operands("T"):
            yield declaration("Field<T>", name + "<T>", f"this Field<T?> value, {rhs} fallback", "T : " + constraint)
    for carrier, name, constraint in (("T", "NullIf", "struct"), ("T?", "NullIf", "struct"), ("T", "NullIfReference", "class?")):
        for rhs in operands(carrier):
            yield declaration("Field<T?>", name + "<T>", f"this Field<{carrier}> value, {rhs} other", "T : " + constraint)


PROMOTIONS = (("short", "long"), ("int", "long"), ("long", "long"),
              ("float", "double"), ("double", "double"), ("decimal", "decimal"))


def numeric():
    for carrier, promoted in PROMOTIONS:
        division = ("IntegerDivide", "Modulo") if promoted == "long" else ("Divide",)
        for left in ("", "?"):
            for name in ("Negate", "Abs"):
                yield declaration(f"Field<{promoted}{left}>", name, f"this Field<{carrier}{left}> value")
            for right in ("", "?"):
                for rhs in operands(carrier + right):
                    for name in ("Add", "Subtract", "Multiply", *division):
                        nullable = "?" if left or right or name in division else ""
                        yield declaration(f"Field<{promoted}{nullable}>", name,
                                          f"this Field<{carrier}{left}> left, {rhs} right")


def text():
    for nullable, suffix in (("", ""), ("?", "Nullable")):
        carrier = "string" + nullable
        receiver = f"this Field<{carrier}>"
        for rhs in operands(carrier):
            for name in ("Like", "NotLike"):
                yield declaration("Condition", name + suffix, f"{receiver} value, {rhs} pattern, char escape")
            yield declaration(f"Field<{carrier}>", "Concat" + suffix, f"{receiver} left, {rhs} right")
        for name in ("Lower", "Upper", "Length"):
            result = "long" + nullable if name == "Length" else carrier
            yield declaration(f"Field<{result}>", name + suffix, f"{receiver} value")


def sql():
    yield declaration("Field<T>", "Coalesce<T>", "params Field<T>[] values")
    yield declaration("Field<long>", "Count", "")
    for name in ("Count", "CountDistinct"):
        yield declaration("Field<long>", name + "<T>", "Field<T> value")
    for name in ("Min", "Max"):
        for carrier in ("T", "T?"):
            yield declaration("Field<T?>", name + "<T>", f"Field<{carrier}> value", "T : struct")
        yield declaration("Field<T?>", name + "Reference<T>", "Field<T> value", "T : class?")
    for carrier, promoted in PROMOTIONS:
        result = "double?" if promoted == "double" else "decimal?"
        for nullable in ("", "?"):
            for name in ("Sum", "Avg"):
                yield declaration(f"Field<{result}>", name, f"Field<{carrier}{nullable}> value")
    yield declaration("CaseBuilder<T>", "Case<T>", "SqlType<T> resultType")
    yield declaration("SimpleCaseBuilder<TValue,TResult>", "Case<TValue,TResult>",
                      "Field<TValue> value, SqlType<TResult> resultType")


def cases():
    for rhs in operands("T"):
        yield declaration("CaseBuilder<T>", "When<T>", f"this CaseBuilder<T> c, Condition condition, {rhs} result")
        yield declaration("Field<T>", "Else<T>", f"this CaseBuilder<T> c, {rhs} result")
    simple = "SimpleCaseBuilder<TValue,TResult>"
    for rhs in operands("TResult"):
        yield declaration("Field<TResult>", "Else<TValue,TResult>", f"this {simple} c, {rhs} result")
        for match in operands("TValue"):
            yield declaration(simple, "When<TValue,TResult>", f"this {simple} c, {match} match, {rhs} result")
    for builder, generic, result in (("CaseBuilder<T>", "<T>", "T"),
                                     (simple, "<TValue,TResult>", "TResult")):
        for symbol, name, constraint in ((result, "End", "struct"), (result+"?", "End", "struct"),
                                        (result, "EndReference", "class?")):
            instance = builder.replace(result + ">", symbol + ">")
            yield declaration(f"Field<{result}?>", name + generic, f"this {instance} c", result + " : " + constraint)


def write_expressions(directory, role):
    if role == "language":
        lines = ["namespace Korda.Orm;", ""]
        for owner, methods in (("FieldOperations", fields), ("NumericFields", numeric),
                               ("TextFields", text), ("Sql", sql), ("CaseOperations", cases)):
            lines.extend((f"public static partial class {owner}", "{", *methods(), "}", ""))
        (directory / "Expressions.cs").write_text("\n".join(lines))
    else:
        # These consumers fix independently chosen result types and boundary signatures.
        (directory / "ExpressionConsumer.cs").write_text(CONSUMER)


CONSUMER = """using Korda.Orm;

namespace PublicConsumer;

internal static class ExpressionConsumer
{
    internal static void Check(Field<short> small, Field<int?> n, Field<long> wide,
        Field<decimal> price, Field<float> ratio, Field<string> label, Field<string?> maybe,
        Param<decimal?> increment, Param<long> lower, SqlType<long> integer, SqlType<string> text)
    {
        Field<long> sum = small.Add((short)1);
        Field<long?> nullableSum = n.Multiply(2);
        Field<long?> quotient = small.IntegerDivide((short)2);
        Field<double> magnitude = ratio.Abs();
        Field<double?> approximate = ratio.Divide(2f);
        Field<decimal?> adjusted = price.Add(increment);
        Field<decimal?> exactAggregate = Sql.Sum(wide);
        Field<double?> approxAggregate = Sql.Avg(ratio);
        Field<long?> minimum = Sql.Min(wide);
        Condition range = wide.NotBetween(lower, wide);
        Condition escaped = maybe.NotLikeNullable("%", '!');
        Field<string> fallback = maybe.CoalesceReference(label);
        Field<long?> missing = wide.NullIf(lower);
        Field<long> joinedLength = label.Concat(label).Length();
        Field<string?> upper = maybe.UpperNullable();
        Field<string> searched = Sql.Case(text).When(range, label).Else(label);
        Field<long?> simple = Sql.Case(wide, integer).When(lower, wide).End();
        _ = wide.Cast(integer).Nullable();
        _ = Sql.CountDistinct(wide);
    }
}
"""
