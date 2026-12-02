namespace Korda.Orm;

/// <summary>Constructs character and binary patterns with typed operands and SQL NULL semantics.</summary>
public static class PatternPredicates
{
    /// <summary>Applies the SQL Like predicate under the database's comparison rules.</summary>
    public static Condition Like(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.Like);

    /// <summary>Applies the SQL Like predicate under the database's comparison rules.</summary>
    public static Condition Like(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.Like);

    /// <summary>Applies the SQL Like predicate under the database's comparison rules.</summary>
    public static Condition Like(this Field<string> value, QuantifiedQuery<string> query) =>
        Quantified(value, query, PredicateOperation.Like);

    /// <summary>Applies the SQL NotLike predicate under the database's comparison rules.</summary>
    public static Condition NotLike(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.NotLike);

    /// <summary>Applies the SQL NotLike predicate under the database's comparison rules.</summary>
    public static Condition NotLike(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.NotLike);

    /// <summary>Applies the SQL NotLike predicate under the database's comparison rules.</summary>
    public static Condition NotLike(this Field<string> value, QuantifiedQuery<string> query) =>
        Quantified(value, query, PredicateOperation.NotLike);

    /// <summary>Applies the SQL LikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition LikeIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.LikeIgnoreCase);

    /// <summary>Applies the SQL LikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition LikeIgnoreCase(this Field<string> value, string pattern, char escape) =>
        LikeIgnoreCase(value, pattern).Escape(escape);

    /// <summary>Applies the SQL LikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition LikeIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.LikeIgnoreCase);

    /// <summary>Applies the SQL LikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition LikeIgnoreCase(this Field<string> value, Field<string> pattern, char escape) =>
        LikeIgnoreCase(value, pattern).Escape(escape);

    /// <summary>Applies the SQL NotLikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotLikeIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.LikeIgnoreCase).Not();

    /// <summary>Applies the SQL NotLikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotLikeIgnoreCase(this Field<string> value, string pattern, char escape) =>
        NotLikeIgnoreCase(value, pattern).Escape(escape);

    /// <summary>Applies the SQL NotLikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotLikeIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.LikeIgnoreCase).Not();

    /// <summary>Applies the SQL NotLikeIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotLikeIgnoreCase(this Field<string> value, Field<string> pattern, char escape) =>
        NotLikeIgnoreCase(value, pattern).Escape(escape);

    /// <summary>Applies the SQL BinaryLike predicate under the database's comparison rules.</summary>
    public static Condition BinaryLike(this Field<byte[]> value, byte[] pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.BinaryLike);

    /// <summary>Applies the SQL BinaryLike predicate under the database's comparison rules.</summary>
    public static Condition BinaryLike(this Field<byte[]> value, Field<byte[]> pattern) =>
        Pattern(value, pattern, PredicateOperation.BinaryLike);

    /// <summary>Applies the SQL BinaryLike predicate under the database's comparison rules.</summary>
    public static Condition BinaryLike(this Field<byte[]> value, QuantifiedQuery<byte[]> query) =>
        Quantified(value, query, PredicateOperation.BinaryLike);

    /// <summary>Applies the SQL NotBinaryLike predicate under the database's comparison rules.</summary>
    public static Condition NotBinaryLike(this Field<byte[]> value, byte[] pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.BinaryNotLike);

    /// <summary>Applies the SQL NotBinaryLike predicate under the database's comparison rules.</summary>
    public static Condition NotBinaryLike(this Field<byte[]> value, Field<byte[]> pattern) =>
        Pattern(value, pattern, PredicateOperation.BinaryNotLike);

    /// <summary>Applies the SQL NotBinaryLike predicate under the database's comparison rules.</summary>
    public static Condition NotBinaryLike(this Field<byte[]> value, QuantifiedQuery<byte[]> query) =>
        Quantified(value, query, PredicateOperation.BinaryNotLike);

    /// <summary>Applies the SQL SimilarTo predicate under the database's comparison rules.</summary>
    public static Condition SimilarTo(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.Similar);

    /// <summary>Applies the SQL SimilarTo predicate under the database's comparison rules.</summary>
    public static Condition SimilarTo(this Field<string> value, string pattern, char escape) =>
        SimilarTo(value, pattern).Escape(escape);

    /// <summary>Applies the SQL SimilarTo predicate under the database's comparison rules.</summary>
    public static Condition SimilarTo(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.Similar);

    /// <summary>Applies the SQL SimilarTo predicate under the database's comparison rules.</summary>
    public static Condition SimilarTo(this Field<string> value, Field<string> pattern, char escape) =>
        SimilarTo(value, pattern).Escape(escape);

    /// <summary>Applies the SQL SimilarTo predicate under the database's comparison rules.</summary>
    public static Condition SimilarTo(this Field<string> value, QuantifiedQuery<string> query) =>
        Quantified(value, query, PredicateOperation.Similar);

    /// <summary>Applies the SQL NotSimilarTo predicate under the database's comparison rules.</summary>
    public static Condition NotSimilarTo(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.Similar).Not();

    /// <summary>Applies the SQL NotSimilarTo predicate under the database's comparison rules.</summary>
    public static Condition NotSimilarTo(this Field<string> value, string pattern, char escape) =>
        NotSimilarTo(value, pattern).Escape(escape);

    /// <summary>Applies the SQL NotSimilarTo predicate under the database's comparison rules.</summary>
    public static Condition NotSimilarTo(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.Similar).Not();

    /// <summary>Applies the SQL NotSimilarTo predicate under the database's comparison rules.</summary>
    public static Condition NotSimilarTo(this Field<string> value, Field<string> pattern, char escape) =>
        NotSimilarTo(value, pattern).Escape(escape);

    /// <summary>Applies the SQL NotSimilarTo predicate under the database's comparison rules.</summary>
    public static Condition NotSimilarTo(this Field<string> value, QuantifiedQuery<string> query) =>
        Quantified(value, query, PredicateOperation.NotSimilar);

    /// <summary>Applies the SQL LikeRegex predicate under the database's comparison rules.</summary>
    public static Condition LikeRegex(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.Regex);

    /// <summary>Applies the SQL LikeRegex predicate under the database's comparison rules.</summary>
    public static Condition LikeRegex(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.Regex);

    /// <summary>Applies the SQL NotLikeRegex predicate under the database's comparison rules.</summary>
    public static Condition NotLikeRegex(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.Regex).Not();

    /// <summary>Applies the SQL NotLikeRegex predicate under the database's comparison rules.</summary>
    public static Condition NotLikeRegex(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.Regex).Not();

    /// <summary>Applies the SQL StartsWith predicate under the database's comparison rules.</summary>
    public static Condition StartsWith(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.StartsWith);

    /// <summary>Applies the SQL StartsWith predicate under the database's comparison rules.</summary>
    public static Condition StartsWith(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.StartsWith);

    /// <summary>Applies the SQL StartsWithIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition StartsWithIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.StartsWithIgnoreCase);

    /// <summary>Applies the SQL StartsWithIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition StartsWithIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.StartsWithIgnoreCase);

    /// <summary>Applies the SQL EndsWith predicate under the database's comparison rules.</summary>
    public static Condition EndsWith(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.EndsWith);

    /// <summary>Applies the SQL EndsWith predicate under the database's comparison rules.</summary>
    public static Condition EndsWith(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.EndsWith);

    /// <summary>Applies the SQL EndsWithIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition EndsWithIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.EndsWithIgnoreCase);

    /// <summary>Applies the SQL EndsWithIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition EndsWithIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.EndsWithIgnoreCase);

    /// <summary>Applies the SQL Contains predicate under the database's comparison rules.</summary>
    public static Condition Contains(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.Contains);

    /// <summary>Applies the SQL Contains predicate under the database's comparison rules.</summary>
    public static Condition Contains(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.Contains);

    /// <summary>Applies the SQL NotContains predicate under the database's comparison rules.</summary>
    public static Condition NotContains(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.Contains).Not();

    /// <summary>Applies the SQL NotContains predicate under the database's comparison rules.</summary>
    public static Condition NotContains(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.Contains).Not();

    /// <summary>Applies the SQL ContainsIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition ContainsIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.ContainsIgnoreCase);

    /// <summary>Applies the SQL ContainsIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition ContainsIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.ContainsIgnoreCase);

    /// <summary>Applies the SQL NotContainsIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotContainsIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.ContainsIgnoreCase).Not();

    /// <summary>Applies the SQL NotContainsIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotContainsIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.ContainsIgnoreCase).Not();

    /// <summary>Applies the SQL EqualIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition EqualIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.EqualIgnoreCase);

    /// <summary>Applies the SQL EqualIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition EqualIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.EqualIgnoreCase);

    /// <summary>Applies the SQL NotEqualIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotEqualIgnoreCase(this Field<string> value, string pattern) =>
        Pattern(value, ExpressionOperand.Capture(pattern, value.Type), PredicateOperation.EqualIgnoreCase).Not();

    /// <summary>Applies the SQL NotEqualIgnoreCase predicate under the database's comparison rules.</summary>
    public static Condition NotEqualIgnoreCase(this Field<string> value, Field<string> pattern) =>
        Pattern(value, pattern, PredicateOperation.EqualIgnoreCase).Not();

    /// <summary>Sets the structural escape character on a LIKE or SIMILAR predicate.</summary>
    public static Condition Escape(this Condition condition, char escape)
    {
        AtomSemantics.ValidateEscape(escape);
        var node = condition.Node;
        var pattern = (node is NotNode negated ? negated.Expression : node) as PredicateNode;
        if (pattern is null || pattern.Operation is not (PredicateOperation.Like or PredicateOperation.NotLike
            or PredicateOperation.LikeIgnoreCase or PredicateOperation.Similar or PredicateOperation.NotSimilar))
            throw new KordaOrmException("KORM-QUERY-002", "Escape", "An escape clause requires a character pattern predicate.");
        var escaped = pattern with { Escape = escape };
        return new(node is NotNode ? SqlSemanticBuilder.Not(escaped) : escaped, condition.Captured);
    }

    internal static Condition Pattern<T>(Field<T> left, Field<T> right, PredicateOperation op)
    {
        var node = SqlSemanticBuilder.ScalarPattern(left.Node, left.TypeDescriptor, right.Node, right.TypeDescriptor, op);
        return new(node, ParameterValues.MergeCaptured(left.Captured, right.Captured));
    }

    internal static Condition Quantified<T>(Field<T> left, QuantifiedQuery<T> right, PredicateOperation op)
    {
        var node = SqlSemanticBuilder.QuantifiedPattern(left.Node, left.TypeDescriptor, right.Query.Node,
            right.Query.Projection.Shape, right.Quantifier, op);
        return new(node, ParameterValues.MergeCaptured(left.Captured, right.Query.Captured));
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static PredicateNode QuantifiedPattern(SqlNode left, SqlTypeDescriptor type, QueryNode right,
        ResultShape shape, Quantifier quantifier, PredicateOperation operation)
    {
        AtomSemantics.RequirePatternType(type, operation);
        RequireFlat(shape, 1);
        var column = shape.Columns[0];
        RequireMatch(type, column.Type, "Pattern.Query", allowNullablePair: true);
        if (EffectiveConversion(left) != column.ConversionId) throw TypeMismatch("Pattern.Query.ConversionId");
        return new(operation, [left, right], quantifier == Quantifier.Any ? PatternQuantifier.Any : PatternQuantifier.All, null);
    }

    internal static PredicateNode ScalarPattern(SqlNode left, SqlTypeDescriptor leftType, SqlNode right,
        SqlTypeDescriptor rightType, PredicateOperation operation)
    {
        RequireMatch(leftType, rightType, "Pattern.Right", allowNullablePair: true);
        AtomSemantics.RequirePatternType(leftType, operation);
        return new(operation, [left, right], PatternQuantifier.One, null);
    }
}

internal static class AtomSemantics
{
    internal static void ValidateEscape(char value)
    {
        if (value == '\0' || char.IsSurrogate(value))
            throw Diagnostics.Argument("KORM-QUERY-002", "Escape", "Expected a single non-NUL Unicode scalar.");
    }

    internal static void RequirePatternType(SqlTypeDescriptor type, PredicateOperation operation)
    {
        var expected = operation is PredicateOperation.BinaryLike or PredicateOperation.BinaryNotLike ? "binary" : "text";
        if (type.Id.Value != expected || type.Facets.Domain is not null)
            throw SqlSemanticBuilder.UnsupportedType("Pattern.Type");
    }
}
