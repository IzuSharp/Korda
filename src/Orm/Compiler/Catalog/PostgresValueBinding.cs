using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class PostgresValueBinding
{
    internal static bool IsValue(SignatureIdentity signature) =>
        signature.Assembly == "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" &&
        signature.DeclaringType == "Korda.Orm.PostgresTypeDeclaration`1" && signature.MethodName == "Value" &&
        signature.GenericArity == 0 && signature.ParameterTypes is ["!0" or "Korda.Orm.Param`1<!0>"] &&
        signature.RefKinds is ["none"] && signature.ReturnType == "Korda.Orm.Field`1<!0>";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity signature)
    {
        bool handle = signature.ParameterTypes[0] != "!0";
        string parameter = handle ? "Korda.Orm.Param{`0}" : "`0";
        if (!IsValue(signature) || signature.DocumentationId != $"M:Korda.Orm.PostgresTypeDeclaration`1.Value({parameter})" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Descriptor" ||
            row.GetProperty("SemanticRecipeId").GetString() != "Korda.Orm.PostgresTypeDeclaration.Value" ||
            row.GetProperty("ResultRuleId").GetString() != "declaration.descriptor" ||
            row.GetProperty("EvaluationRecipeId").GetString() != (handle ? "postgres.declaration.reference" : "postgres.declaration.capture") ||
            row.GetProperty("ReplayRecipeId").GetString() != (handle ? "Korda.Orm.PostgresTypeDeclaration.Value" : "Korda.Orm.Execution.CompiledParameterReplay.FromCaptured") ||
            row.GetProperty("ParameterRoles")[0].GetProperty("Role").GetString() != (handle ? "SqlChild" : "RuntimeValue"))
            throw CatalogValidator.Invalid("A declared PostgreSQL value requires its exact instance overload and receiver table.");
        var actual = row.GetProperty("ReceiverOperations").EnumerateArray().Select(entry =>
        {
            CatalogValidator.Keys(entry, "ReceiverKind", "OperationId", "AvailabilityId");
            return new ReceiverOperation(CatalogValidator.Text(entry.GetProperty("ReceiverKind")),
                CatalogValidator.Text(entry.GetProperty("OperationId")), CatalogValidator.Text(entry.GetProperty("AvailabilityId")));
        }).ToImmutableArray();
        var expected = PostgresDeclarationRecipe.Closed.Select(recipe => new ReceiverOperation(recipe.Member, recipe.OperationId, recipe.AvailabilityId))
            .Append(PostgresDeclarationRecipe.RegisteredDomain).Append(PostgresDeclarationRecipe.RegisteredEnum)
            .Concat(PostgresDeclarationRecipe.QualifiedExtensions).Concat(PostgresDriverRange.All.Select(range => range.Route))
            .Append(PostgresDeclarationRecipe.ReferenceDomain).Append(PostgresDeclarationRecipe.TextEnum).Append(PostgresDriverRange.Registered)
            .Concat(PostgresDeclarationRecipe.RegisteredNetworks);
        if (!actual.SequenceEqual(expected)) throw CatalogValidator.Invalid("Invalid declared PostgreSQL receiver table.");
        return actual;
    }
}
