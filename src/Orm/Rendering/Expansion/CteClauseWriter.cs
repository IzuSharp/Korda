// SQL semantics informed by jOOQ 3.21.10 CommonTableExpressionImpl and WithImpl (Apache-2.0).
using System.Collections.Immutable;

namespace Korda.Orm;

internal static class CteClauseWriter
{
    internal static void WriteSelect(SelectNode select, ISqlWriter writer, int parentPrecedence)
    {
        Write(select.Ctes, writer);
        writer.Visit(select with { Ctes = [] }, parentPrecedence);
    }

    internal static void Write(ImmutableArray<CteDefinitionNode> definitions, ISqlWriter writer)
    {
        if (definitions.IsEmpty) return;
        writer.Write(definitions.Any(d => d.UsesRecursiveKeyword) ? "WITH RECURSIVE " : "WITH ");
        Definitions(definitions, writer);
        writer.Write(" ");
    }

    internal static void Definitions(ImmutableArray<CteDefinitionNode> definitions, ISqlWriter writer)
    {
        for (int i = 0; i < definitions.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            var cte = definitions[i];
            bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            if (cte.Materialization != CteMaterialization.Default && (mysql || cte.Body is DmlNode) ||
                cte.Body is DmlNode && writer.Profile.Family != DatabaseFamily.PostgreSql)
                throw ExpansionSelect.Unsupported(writer.Profile, "cte." + (cte.Body is DmlNode ? "mutation" : "materialization"));
            writer.Write(writer.Quote(new SqlName([cte.Name])));
            writer.Write("(");
            for (int column = 0; column < cte.Columns.Columns.Length; column++)
            {
                if (column > 0) writer.Write(", ");
                writer.Write(writer.Quote(new SqlName([cte.Columns.Columns[column].Alias])));
            }
            writer.Write(cte.Materialization switch
            {
                CteMaterialization.Default => ") AS (",
                CteMaterialization.Materialized => ") AS MATERIALIZED (",
                CteMaterialization.NotMaterialized => ") AS NOT MATERIALIZED (",
                _ => throw new KordaOrmException("KORM-MODEL-001", "CTE", "Invalid materialization directive.")
            });
            writer.Visit(cte.Body, 0);
            writer.Write(")");
        }
    }
}
