using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class ConstraintMetadataBinding
{
    private const string Owner = "Korda.Orm.SqlConstraintMetadata";

    internal static bool Requires(SignatureIdentity signature) => signature.DeclaringType == Owner &&
        signature.MethodName is "get_Constraint" or "Enforced" or "GetTable" &&
        signature.DocumentationId == $"M:{Owner}.{signature.MethodName}";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity signature)
    {
        var (member, result) = signature.MethodName switch
        {
            "get_Constraint" => ("constraint", "Korda.Orm.SqlConstraint"),
            "Enforced" => ("enforced", "System.Boolean"),
            "GetTable" => ("gettable", "Korda.Orm.Table"),
            _ => throw CatalogValidator.Invalid("Unknown CHECK or key inspection.")
        };
        var recipe = Owner + "." + signature.MethodName;
        if (signature.Assembly != typeof(SqlConstraintMetadata).Assembly.FullName || signature.ReturnType != result ||
            signature.GenericArity != 0 || signature.ParameterTypes.Length != 0 || signature.RefKinds.Length != 0 ||
            row.GetProperty("SemanticRecipeId").GetString() != recipe || row.GetProperty("ReplayRecipeId").GetString() != recipe ||
            row.GetProperty("ReceiverRole").GetString() != "Descriptor" || row.GetProperty("ResultRuleId").GetString() != "metadata.table-shape")
            throw CatalogValidator.Invalid("Invalid CHECK or key inspection signature.");
        return JsonAccessBinding.ReadRoutes(row, ["check", "key"], kind => $"metadata.{kind}.{member}");
    }
}
