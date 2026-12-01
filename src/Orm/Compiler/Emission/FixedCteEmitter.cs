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
        var cte = proof.Cte;
        var fields = cte.BodyProjection.Fields.Select(field => QueryProjection.Payload(field).Node is LiteralNode { Value: TypedLiteral.IntegerValue n }
            ? Orm + "Sql.Literal(" + checked((int)n.Value).ToString(CultureInfo.InvariantCulture) + ")"
            : throw RewriteVerifier.Invalid("Expected the proved CTE field."));
        var aliases = cte.Node.Columns.Columns.Select(c => Quote(c.Alias));
        string method = cte.Node.Materialization switch
        {
            CteMaterialization.Materialized => "AsMaterialized",
            CteMaterialization.NotMaterialized => "AsNotMaterialized",
            _ => "As"
        };
        string select = Orm + "Sql.Select(" + string.Join(", ", fields) + ")";
        string name = Orm + "Sql.Name(" + Quote(cte.Node.Name) + ")";
        string definition = cte.Node.HasDeclaredColumnNames
            ? Orm + "NameOperations.Fields(" + name + ", new string[] { " + string.Join(", ", aliases) + " })." + method + "(" + select + ")"
            : Orm + "NameOperations." + method + "(" + name + ", " + select + ")";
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

    private static string Quote(string text) => SymbolDisplay.FormatLiteral(text, quote: true);
}
