using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class IndexInspectionBinding
{
    private const string Owner = "Korda.Orm.DdlModel";
    private const string Receiver = "Korda.Orm.DdlBuilder`2<Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index>";
    private const string XmlReceiver = "Korda.Orm.DdlBuilder{Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index}";

    internal static bool Requires(SignatureIdentity method) =>
        method.DeclaringType == Owner && method.MethodName is "GetOn" or "GetTable" or "GetUnique" or "GetWhere" &&
        method.DocumentationId == $"M:{Owner}.{method.MethodName}({XmlReceiver})";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        var (result, inspection) = method.MethodName switch
        {
            "GetOn" => ("System.Collections.Immutable.ImmutableArray`1<Korda.Orm.SqlIndexKey>", "metadata.index.getfields"),
            "GetTable" => ("Korda.Orm.Table", "metadata.index.gettable"),
            "GetUnique" => ("System.Boolean", "metadata.index.getunique"),
            "GetWhere" => ("Korda.Orm.Condition", "metadata.index.getwhere"),
            _ => throw CatalogValidator.Invalid("Unknown index inspection.")
        };
        string recipe = Owner + "." + method.MethodName;
        if (method.Assembly != typeof(DdlModel).Assembly.FullName || method.GenericArity != 0 || method.ReturnType != result ||
            !method.ParameterTypes.SequenceEqual([Receiver]) || !method.RefKinds.SequenceEqual(["none"]) ||
            row.GetProperty("SemanticRecipeId").GetString() != recipe || row.GetProperty("ReplayRecipeId").GetString() != recipe ||
            row.GetProperty("ReceiverRole").GetString() != "DdlBuilder" || row.GetProperty("ResultRuleId").GetString() != "ddl.index-inspection")
            throw CatalogValidator.Invalid("Incorrect create-index model signature or recipe.");
        string[] uses = method.MethodName == "GetTable" ? ["ddl", "metadata", "model"] : ["ddl", "metadata"];
        return JsonAccessBinding.ReadRoutes(row, uses, use => use switch {
            "ddl" => "model.d04.createindex." + method.MethodName, "metadata" => inspection, _ => "metadata.index.model-table" });
    }
}
