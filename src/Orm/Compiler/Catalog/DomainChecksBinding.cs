using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class DomainChecksBinding
{
    private const string Owner = "Korda.Orm.SqlDomain`1";
    private const string Method = Owner + ".WithChecks";

    internal static bool Requires(SignatureIdentity signature) => signature.DocumentationId == "M:" + Method + "(Korda.Orm.SqlConstraint[])";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity signature)
    {
        if (signature.Assembly != typeof(SqlDomain<>).Assembly.FullName || signature.DeclaringType != Owner ||
            signature.MethodName != "WithChecks" || signature.GenericArity != 0 || !signature.RefKinds.SequenceEqual(["none"]) ||
            !signature.ParameterTypes.SequenceEqual(["Korda.Orm.SqlConstraint[]"]) || signature.ReturnType != Owner + "<!0>" ||
            row.GetProperty("ReceiverRole").GetString() != "Descriptor" || row.GetProperty("ResultRuleId").GetString() != "domain.closed-checks" ||
            row.GetProperty("SemanticRecipeId").GetString() != Method || row.GetProperty("ReplayRecipeId").GetString() != Method)
            throw CatalogValidator.Invalid("Invalid typed domain check replacement.");
        return JsonAccessBinding.ReadRoutes(row, ["ddl", "metadata"], use =>
            use == "ddl" ? "public.d03.domain.checks" : "metadata.domain.replace-checks");
    }
}
