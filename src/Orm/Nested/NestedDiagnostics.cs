namespace Korda.Orm;

internal static class NestedDiagnostics
{
    internal static KordaOrmException Payload(NestedReadContext context, Exception? cause = null) =>
        new("KORM-NESTED-003", "Nested.Decode",
            $"Nested payload at '{context.Path}' does not match shape '{context.Shape.Id}'.", cause)
            { ExpressionPath = context.Path };

    internal static KordaOrmException Budget(NestedReadContext context) =>
        new("KORM-NESTED-005", "Nested.Decode",
            $"Nested payload at '{context.Path}' exceeds its declared item/byte/depth budget.")
            { ExpressionPath = context.Path };

    internal static KordaOrmException Presence(string path) =>
        new("KORM-NESTED-002", "Nested.Presence", $"Nested presence at '{path}' must be 0 or 1.")
            { ExpressionPath = path };
}
