using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonScalarScope
{
    internal static string Prefix(JsonConstructionNode node, ISqlWriter writer, Func<KordaOrmException> unsupported)
    {
        string? Qualifier(DocumentOutcome outcome)
        {
            if (outcome.DefaultValue is not ColumnNode column) return null;
            if (column.ConversionId is not null || writer is not RenderContext context ||
                context.Scope.UnqualifiedTarget == column.Relation)
                throw unsupported();
            return context.Scope.Relation(column.Relation).Segments[0];
        }

        string? empty = Qualifier(node.OnEmpty), error = Qualifier(node.OnError);
        string prefix = "";
        for (int i = 0; Shadows(empty) || Shadows(error); i++)
            prefix = "q" + i.ToString(CultureInfo.InvariantCulture);
        return prefix;

        bool Shadows(string? name) => name is not null &&
            (name.Equals(prefix + "j", StringComparison.OrdinalIgnoreCase) ||
             name.Equals(prefix + "f", StringComparison.OrdinalIgnoreCase) ||
             name.Equals(prefix + "s", StringComparison.OrdinalIgnoreCase) ||
             name.Equals(prefix + "k", StringComparison.OrdinalIgnoreCase));
    }
}
