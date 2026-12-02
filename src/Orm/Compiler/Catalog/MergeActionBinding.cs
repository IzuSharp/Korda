using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class MergeActionBinding
{
    private const string Owner = "Korda.Orm.MergeModelAction";

    internal static bool Requires(SignatureIdentity method) => method.DeclaringType == Owner &&
        method.MethodName is "GetWhere" or "WithWhere" or "GetDelete" or "WithDelete" or "GetUpdateSet" or "WithUpdateSet";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        string name = method.MethodName;
        bool replace = name.StartsWith("With", StringComparison.Ordinal);
        (string member, string type, string input) = name switch
        {
            "GetWhere" or "WithWhere" => ("where", "Korda.Orm.Condition", "Korda.Orm.Condition"),
            "GetDelete" or "WithDelete" => ("delete", "System.Boolean", "System.Boolean"),
            "GetUpdateSet" or "WithUpdateSet" => ("update-set", "System.Collections.Immutable.ImmutableArray`1<Korda.Orm.MutationAssignment>",
                "System.Collections.Generic.IEnumerable`1<Korda.Orm.MutationAssignment>"),
            _ => throw CatalogValidator.Invalid("Unknown MERGE action model member.")
        };
        string recipe = Owner + "." + name;
        string docArg = input.Replace("`1<", "{", StringComparison.Ordinal).Replace('>', '}');
        if (method.DocumentationId != "M:" + recipe + (replace ? "(" + docArg + ")" : "") ||
            method.Assembly != typeof(MergeModelAction).Assembly.FullName || method.GenericArity != 0 ||
            method.ReturnType != (replace ? Owner : type) || !method.ParameterTypes.SequenceEqual(replace ? [input] : Array.Empty<string>()) ||
            !method.RefKinds.SequenceEqual(replace ? ["none"] : Array.Empty<string>()) ||
            row.GetProperty("SemanticRecipeId").GetString() != recipe || row.GetProperty("ReplayRecipeId").GetString() != recipe ||
            row.GetProperty("ReceiverRole").GetString() != "Descriptor" || row.GetProperty("ResultRuleId").GetString() != "merge.action-model")
            throw CatalogValidator.Invalid("Invalid MERGE action model signature or recipe.");
        string[] kinds = member == "where" ? ["matched", "not-matched", "not-matched-by-source"] : ["matched", "not-matched-by-source"];
        return JsonAccessBinding.ReadRoutes(row, kinds, kind => "merge.model-merge-" + kind + (replace ? "-with-" : "-get-") + member);
    }
}
