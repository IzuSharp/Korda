using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class ConstraintModelBinding
{
    private const string Owner = "Korda.Orm.DdlModel", Constraint = "Korda.Orm.SqlConstraint", Name = "Korda.Orm.SqlName";
    internal static bool Requires(SignatureIdentity signature) => signature.DeclaringType == Owner &&
        signature.ParameterTypes.FirstOrDefault() == Constraint && signature.MethodName is
            "GetName" or "WithName" or "GetFields" or "WithFields" or "GetEnforced" or "WithEnforced";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity signature)
    {
        string method = signature.MethodName;
        (string[] Parameters, string Result) expected = method switch
        {
            "GetName" => ([Constraint], Name),
            "WithName" => ([Constraint, Name], Constraint),
            "GetFields" => ([Constraint], "System.Collections.Immutable.ImmutableArray`1<Korda.Orm.SqlKeyColumn>"),
            "WithFields" => ([Constraint, "System.Collections.Generic.IEnumerable`1<Korda.Orm.SqlKeyColumn>"], Constraint),
            "GetEnforced" => ([Constraint], "System.Boolean"),
            "WithEnforced" => ([Constraint, "System.Boolean"], Constraint),
            _ => throw CatalogValidator.Invalid("Unknown constraint model operation.")
        };
        string recipe = Owner + "." + method;
        var expectedRole = method is "WithName" or "WithEnforced" ? "Descriptor" : "None";
        if (signature.Assembly != typeof(DdlModel).Assembly.FullName || signature.ReturnType != expected.Result || signature.GenericArity != 0 ||
            !signature.ParameterTypes.SequenceEqual(expected.Parameters) || signature.RefKinds.Any(k => k != "none") ||
            row.GetProperty("ReceiverRole").GetString() != expectedRole || row.GetProperty("ResultRuleId").GetString() != "ddl.constraint-model" ||
            row.GetProperty("ReplayRecipeId").GetString() != recipe || row.GetProperty("SemanticRecipeId").GetString() != recipe)
            throw CatalogValidator.Invalid("Invalid constraint model method or operand.");
        string[] kinds = method.EndsWith("Fields", StringComparison.Ordinal)
            ? ["foreignkey", "primarykey", "uniquekey"] : ["check", "foreignkey", "primarykey", "uniquekey"];
        return JsonAccessBinding.ReadRoutes(row, kinds, kind => "model.d07." + kind + "." + method);
    }
}
