using System.Globalization;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.Compiler.Emission;

internal static class FixedCteEmitter
{
    private const string Orm = "global::Korda.Orm.";

    internal static string Helpers(FixedCteProjection proof)
    {
        string definition = Definition(proof.Cte.Node);
        return $$"""
                internal readonly struct Args { }
                private static {{Orm}}Query<int> Replay()
                {
                    var body = {{definition}};
                    var table = {{Orm}}RelationalOperations.As(body, {{Quote(proof.Alias)}});
                    var output = {{Orm}}Sql.Select(table.Column({{Quote(proof.Column)}}, {{Orm}}SqlTypes.Int32));
                    return {{Orm}}RelationalOperations.With({{Orm}}QueryOperations.From(output, table), body);
                }
            """;
    }

    private static string Definition(CteDefinitionNode cte)
    {
        if (cte.Body is not SelectNode query) throw RewriteVerifier.Invalid("Expected the proved CTE query.");
        var fields = query.Projection.Select(item => item.Expression is LiteralNode { Value: TypedLiteral.IntegerValue n }
            ? Orm + "Sql.Literal(" + checked((int)n.Value).ToString(CultureInfo.InvariantCulture) + ")"
            : throw RewriteVerifier.Invalid("Expected the proved CTE literal."));
        string prefix = Orm + "Sql";
        if (!query.Ctes.IsEmpty)
        {
            string header = query.Ctes[0].ExplicitRecursiveKeyword ? "WithRecursive" : "With";
            prefix += "." + header + "(new " + Orm + "Cte[] { " + string.Join(", ", query.Ctes.Select(Definition)) + " })";
        }
        string choice = query.Distinct.Kind == SelectDistinctKind.Distinct ? "SelectDistinct" : "Select";
        string body = prefix + "." + choice + "(" + string.Join(", ", fields) + ")";
        string name = Orm + "Sql.Name(" + Quote(cte.Name) + ")";
        string method = cte.Materialization switch
        {
            CteMaterialization.Materialized => "AsMaterialized",
            CteMaterialization.NotMaterialized => "AsNotMaterialized",
            _ => "As"
        };
        if (!cte.HasDeclaredColumnNames)
            return Orm + "NameOperations." + method + "(" + name + ", " + body + ")";
        var aliases = cte.Columns.Columns.Select(column => Quote(column.Alias));
        return Orm + "NameOperations.Fields(" + name + ", new string[] { " + string.Join(", ", aliases) + " })." + method + "(" + body + ")";
    }

    private static string Quote(string text) => SymbolDisplay.FormatLiteral(text, quote: true);
}
