namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    internal static KordaOrmException TypeMismatch(string path) =>
        new("KORM-TYPE-003", "Expression", "Operands require matching SQL types and representations.") { ExpressionPath = path };

    internal static KordaOrmException UnsupportedType(string path) =>
        new("KORM-TYPE-004", "Expression", "The SQL type has no registered implementation for this operation.") { ExpressionPath = path };

    internal static void RequireMatch(SqlTypeDescriptor left, SqlTypeDescriptor right, string path,
        bool allowNullablePair = false)
    {
        if (left == right) return;
        if (allowNullablePair && left.Id == right.Id && left.Facets == right.Facets &&
            left.Nullability != SqlNullability.Unknown && right.Nullability != SqlNullability.Unknown &&
            (left.ClrIdentity == right.ClrIdentity ||
             NullableOf(left.ClrIdentity, right.ClrIdentity) || NullableOf(right.ClrIdentity, left.ClrIdentity)))
            return;
        throw TypeMismatch(path);
    }

    // ClrTypeIdentity serializes closed generic arguments without a second 'clr1;' prefix.
    private static readonly string NullablePrefix = ClrTypeIdentity.FromRuntime(typeof(int?)).CanonicalName[
        ..^(ClrTypeIdentity.FromRuntime(typeof(int)).CanonicalName.Length - "clr1;".Length)];

    private static bool NullableOf(ClrTypeIdentity wrapper, ClrTypeIdentity item) =>
        wrapper.CanonicalName.StartsWith(NullablePrefix, StringComparison.Ordinal) &&
        wrapper.CanonicalName.AsSpan(NullablePrefix.Length).SequenceEqual(item.CanonicalName.AsSpan("clr1;".Length));

    internal static void RequireOrderable(SqlTypeDescriptor type)
    {
        if (type.Facets.Domain is not null || type.Id.Value is not (
            "int16" or "int32" or "int64" or "uint64" or "decimal" or "float32" or "float64" or
            "text" or "binary" or "uuid" or "date" or "time" or "timestamp" or "timestamptz" or "boolean"))
            throw UnsupportedType("Order");
    }

    internal static SqlNode CheckedCompare(ComparisonKind kind, SqlNode left, SqlTypeDescriptor leftType,
        SqlNode right, SqlTypeDescriptor rightType)
    {
        RequireMatch(leftType, rightType, "Compare.Right");
        if (kind is ComparisonKind.Lt or ComparisonKind.Le or ComparisonKind.Gt or ComparisonKind.Ge)
            RequireOrderable(leftType);
        return Compare(kind, left, right);
    }

    internal static BetweenNode CheckedBetween(SqlNode value, SqlTypeDescriptor type, SqlNode lower,
        SqlTypeDescriptor lowerType, SqlNode upper, SqlTypeDescriptor upperType, bool negated)
    {
        RequireMatch(type, lowerType, "Between.Lower");
        RequireMatch(type, upperType, "Between.Upper");
        RequireOrderable(type);
        return Between(value, lower, upper, negated);
    }

    internal static SqlNode CombineTruth(BooleanKind kind, SqlNode left, SqlNode right)
    {
        if (left is NoConditionNode) return right;
        if (right is NoConditionNode) return left;
        if (left is TruthNode a && right is TruthNode b)
            return Truth(kind == BooleanKind.And ? a.Value & b.Value : a.Value | b.Value);
        // Junctions are binary in the shared model. Keep a left-associated sequence in SQL order.
        if (right is JunctionNode junction && junction.Operation == kind)
            return CombineTruth(kind, CombineTruth(kind, left, junction.Left), junction.Right);
        return Junction(kind, left, right);
    }

    internal static SqlNode NegateTruth(SqlNode value) =>
        value is TruthNode literal ? Truth(!literal.Value) : Not(value);

    internal static CastNode ExplicitCast(SqlNode value, SqlTypeDescriptor source, SqlTypeDescriptor target)
    {
        if (source.Nullability != SqlNullability.NonNull && target.Nullability == SqlNullability.NonNull)
            throw TypeMismatch("Cast.Nullability");
        if (source.Id != target.Id)
        {
            bool numericCast = NumericCastOperand(source.Id.Value) && NumericCastOperand(target.Id.Value);
            bool numericToText = (target == SqlTypes.Text.Descriptor || target == SqlTypes.NullableText.Descriptor)
                && IsNumericType(source.Id.Value) && source.Facets.ElementType is null;
            if ((!numericCast && !numericToText) || source.Facets.Domain is not null || target.Facets.Domain is not null)
                throw UnsupportedType("Cast.Type");
        }
        if (target.Id.Value == "decimal" && target.Facets.Precision is null)
            throw UnsupportedType("Cast.Precision");
        return Cast(value, target, CheckedIntegerConversion(target));
    }

    internal static string? CheckedIntegerConversion(SqlTypeDescriptor target) => target.Id.Value switch
    {
        "int16" => "cast.int16.checked",
        "int32" => "cast.int32.checked",
        _ => null
    };

    internal static bool IsNumericType(string id) =>
        NumericCastOperand(id) || id is "int8" or "uint8" or "uint16" or "uint32" or "decimal-integer";

    private static bool NumericCastOperand(string id) => id is "int16" or "int32" or "int64" or "uint64" or
        "decimal" or "float32" or "float64";

    internal static void RequireFlat(ResultShape shape, int degree)
    {
        if (shape.Columns.Length != degree || shape.Members.Length != degree ||
            shape.Members.Any(member => member.Kind != ResultMemberKind.Scalar || member.Width != 1))
            throw new KordaOrmException("KORM-QUERY-002", "Membership", "The subquery requires a matching flat scalar projection.");
    }
}
