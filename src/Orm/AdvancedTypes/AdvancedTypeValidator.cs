namespace Korda.Orm;

internal static class AdvancedTypeValidator
{
    internal static KordaOrmException Invalid(string type, string path) => new("KORM-TYPE-001", "AdvancedType",
        $"Type '{type}' has an invalid facet or uninitialized value at '{path}'.") { ExpressionPath = path };

    internal static KordaOrmException Outside(string operation) => new("KORM-TYPE-006", operation,
        $"Advanced operation '{operation}' is outside the declared type/path/rank subset.");

    internal static void Qualified(SqlName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Segments.Length < 2) throw Invalid("qualified name", "name");
    }

    internal static void Element(SqlTypeDescriptor declared, SqlTypeDescriptor operand)
    {
        if (declared.Id != operand.Id) throw Outside("Arrays.ElementType");
        SqlSemanticBuilder.RequireMatch(declared, operand, "Arrays.ElementType", allowNullablePair: true);
    }

    internal static void Exact<T>(SqlType<T> type, T value, string path)
    {
        try { ParameterCapture.ValidateValue(type.Descriptor, value); }
        catch (KordaOrmException error) when (error.Code is "KORM-BIND-004" or "KORM-BIND-005")
        {
            throw new KordaOrmException("KORM-TYPE-003", "Validate",
                $"Value at '{path}' cannot be represented exactly as '{type.Descriptor.Id.Value}'.", error)
                { ExpressionPath = path };
        }
    }
}
