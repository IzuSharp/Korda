using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Catalog;

internal sealed class MethodBindingCatalog
{
    private static readonly string[] DirectKeys = ["Assembly", "DocumentationId", "DeclaringType", "MethodName", "GenericArity",
        "ParameterTypes", "RefKinds", "ReturnType", "OperationId", "ReceiverRole", "ParameterRoles", "SemanticRecipeId",
        "ResultRuleId", "EvaluationRecipeId", "ReplayRecipeId", "AvailabilityId"];
    private static readonly string[] SourceAliasKeys = [.. DirectKeys, "SourceAliases"];
    private static readonly string[] ReceiverKeys = [.. DirectKeys, "ReceiverOperations"];
    private readonly FrozenDictionary<(AssemblyIdentity, string), SignatureIdentity> identities;
    internal ImmutableArray<MethodBinding> Bindings { get; }
    internal static MethodBindingCatalog Core { get; } = Read(CatalogLoader.Resource("MethodBindings"));
    internal bool Matches(IMethodSymbol declaration, MethodBinding binding) =>
        identities.TryGetValue((binding.DeclaringAssembly, binding.DocumentationId), out var identity) &&
        identity.Matches(declaration);

    // Emission must repeat selection from the CLR declaration, including when one call
    // selected its primary operation and another occurrence selected a source alias.
    internal MethodBinding DeclarationForReplay(MethodBinding proof)
    {
        if (!proof.ReceiverOperations.IsEmpty) return proof with { OperationId = null, AvailabilityId = null };
        if (proof.OperationId is { } operation && proof.SourceAliases.Contains(operation) &&
            identities.TryGetValue((proof.DeclaringAssembly, proof.DocumentationId), out var signature) &&
            DirectSourceAliases.Find(signature) is { } source && operation == source.Alias)
            return proof with { OperationId = source.Operation, AvailabilityId = source.Operation };
        return proof;
    }

    private MethodBindingCatalog(IEnumerable<(MethodBinding Binding, SignatureIdentity Identity)> entries)
    {
        Bindings = [.. entries.Select(x => x.Binding)];
        identities = entries.ToFrozenDictionary(x => (x.Binding.DeclaringAssembly, x.Binding.DocumentationId), x => x.Identity);
    }

    internal static MethodBindingCatalog Read(byte[] bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = document.RootElement;
            CatalogValidator.Keys(root, "FormatVersion", "Bindings");
            if (root.GetProperty("FormatVersion").GetInt32() != 1)
                throw CatalogValidator.Invalid("Unknown binding format.");
            var entries = new List<(MethodBinding, SignatureIdentity)>();
            var keys = new HashSet<(AssemblyIdentity, string)>();
            foreach (var row in root.GetProperty("Bindings").EnumerateArray())
            {
                bool contextual = row.TryGetProperty("ReceiverOperations", out _);
                bool aliased = row.TryGetProperty("SourceAliases", out _);
                CatalogValidator.Keys(row, contextual ? ReceiverKeys : aliased ? SourceAliasKeys : DirectKeys);
                string Get(string key) => CatalogValidator.Text(row.GetProperty(key));
                string[] List(string key) => row.GetProperty(key).EnumerateArray().Select(CatalogValidator.Text).ToArray();
                var signature = new SignatureIdentity(Get("Assembly"), Get("DocumentationId"), Get("DeclaringType"),
                    Get("MethodName"), row.GetProperty("GenericArity").GetInt32(), List("ParameterTypes"), List("RefKinds"), Get("ReturnType"));
                var roles = row.GetProperty("ParameterRoles").EnumerateArray().Select(CatalogValidator.Role).ToImmutableArray();
                if (!AssemblyIdentity.TryParseDisplayName(signature.Assembly, out var assembly) ||
                    assembly.GetDisplayName() != signature.Assembly || signature.GenericArity < 0 ||
                    !signature.DocumentationId.StartsWith("M:", StringComparison.Ordinal) ||
                    !keys.Add((assembly, signature.DocumentationId)) || roles.Length != signature.ParameterTypes.Length ||
                    roles.Length != signature.RefKinds.Length || signature.RefKinds.Any(k => k is not ("none" or "out" or "in" or "ref" or "ref-readonly")))
                    throw CatalogValidator.Invalid($"Duplicate or invalid binding '{signature.DocumentationId}'.");
                var replay = row.GetProperty("ReplayRecipeId").ValueKind == JsonValueKind.Null ? null : Get("ReplayRecipeId");
                bool declaredValue = PostgresValueBinding.IsValue(signature);
                bool ddl = DdlReceiverBinding.NeedsReceivers(signature.DocumentationId);
                bool ddlModel = DdlModelBinding.Requires(signature.DocumentationId);
                bool indexInspection = IndexInspectionBinding.Requires(signature);
                bool mergeAction = MergeActionBinding.Requires(signature);
                bool constraintModel = ConstraintModelBinding.Requires(signature);
                bool constraintMetadata = ConstraintMetadataBinding.Requires(signature);
                bool domainChecks = DomainChecksBinding.Requires(signature);
                bool control = ControlNameBinding.NeedsReceivers(signature.DocumentationId);
                bool jsonAccess = JsonAccessBinding.NeedsReceivers(signature);
                bool wrapper = JsonWrapperBinding.NeedsReceivers(signature);
                bool jsonMetadata = JsonConstructorBinding.NeedsReceivers(signature);
                bool jsonOutcome = JsonOutcomeBinding.NeedsReceivers(signature);
                bool sharedData = SharedDataBinding.NeedsReceivers(signature);
                bool documentTable = DocumentTableBinding.Requires(signature);
                bool sequenceOptions = SequenceOptionsBinding.Requires(signature);
                bool mutationPrefix = signature.DocumentationId == "M:Korda.Orm.MutationModel.GetWith(Korda.Orm.Mutation)";
                bool fragmentField = signature.DocumentationId == DeclaredFragmentFieldBinding.Method;
                bool quantified = QuantifiedSubqueryBinding.Requires(signature);
                bool aggregateOperand = AggregateOperandBinding.Requires(signature);
                bool compositeQualifier = CompositeQualifierBinding.Requires(signature);
                bool documentTest = DocumentTestBinding.NeedsReceivers(signature);
                if (!contextual && (mutationPrefix || fragmentField || quantified || aggregateOperand || documentTable || sequenceOptions || compositeQualifier || sharedData || documentTest || declaredValue || ddl || ddlModel || indexInspection || mergeAction || constraintModel || constraintMetadata || domainChecks || control || jsonAccess || jsonMetadata || jsonOutcome || wrapper || ReturningModelBinding.Requires(signature) || ReturningBinding.IsFixed(signature)))
                    throw CatalogValidator.Invalid("The operation requires its receiver table.");
                var receivers = !contextual ? [] : mutationPrefix ? ReadMutationPrefix(row, signature) : fragmentField ? DeclaredFragmentFieldBinding.Read(row, signature) : quantified ? QuantifiedSubqueryBinding.Read(row, signature) : aggregateOperand ? AggregateOperandBinding.Read(row, signature) : declaredValue ? PostgresValueBinding.Read(row, signature) :
                    ddl ? DdlReceiverBinding.Read(row, signature) : ddlModel ? DdlModelBinding.Read(row, signature) : indexInspection ? IndexInspectionBinding.Read(row, signature) : mergeAction ? MergeActionBinding.Read(row, signature) : constraintModel ? ConstraintModelBinding.Read(row, signature) : constraintMetadata ? ConstraintMetadataBinding.Read(row, signature) : domainChecks ? DomainChecksBinding.Read(row, signature) : control ? ControlNameBinding.Read(row, signature) :
                    documentTable ? DocumentTableBinding.Read(row, signature) : wrapper ? JsonWrapperBinding.Read(row, signature) : sequenceOptions ? SequenceOptionsBinding.Read(row, signature) : compositeQualifier ? CompositeQualifierBinding.Read(row, signature) : sharedData ? SharedDataBinding.Read(row, signature) : documentTest ? DocumentTestBinding.Read(row, signature) : jsonAccess ? JsonAccessBinding.Read(row, signature) : jsonMetadata ? JsonConstructorBinding.Read(row, signature) :
                    jsonOutcome ? JsonOutcomeBinding.Read(row, signature) : ReturningModelBinding.Requires(signature) ? ReturningModelBinding.Read(row, signature) : ReturningBinding.Read(row, signature);
                var sourceAliases = ForeignKeyReferenceAliases.TargetKind(signature.DocumentationId) is { } targetKind
                    ? ForeignKeyReferenceAliases.Read(row, signature, aliased, targetKind)
                    : DirectSourceAliases.Find(signature) is { } directSource
                        ? DirectSourceAliases.Read(row, signature, aliased, directSource)
                    : RowModelSourceAliases.Find(signature.DocumentationId) is { } rowModel
                        ? RowModelSourceAliases.Read(row, signature, aliased, rowModel)
                    : QualifiedRecordOriginBinding.Read(row, signature, aliased);
                var primary = signature.DocumentationId == JsonOutcomeBinding.ReturningId ? receivers[0] : null;
                entries.Add((new(contextual ? primary?.OperationId : Get("OperationId"), signature.DocumentationId, assembly, signature.GenericArity,
                    CatalogValidator.EnumValue<ReceiverRole>(row.GetProperty("ReceiverRole")), roles, Get("SemanticRecipeId"),
                    Get("ResultRuleId"), Get("EvaluationRecipeId"), replay, contextual ? primary?.AvailabilityId : Get("AvailabilityId")) { ReceiverOperations = receivers, SourceAliases = sourceAliases }, signature));
            }
            return new(entries);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or OverflowException)
        {
            throw CatalogValidator.Invalid("Malformed method binding metadata: " + e.Message);
        }
    }

    private static ImmutableArray<ReceiverOperation> ReadMutationPrefix(JsonElement row, SignatureIdentity method)
    {
        const string recipe = "Korda.Orm.MutationModel.GetWith";
        if (method.Assembly != typeof(MutationModel).Assembly.FullName || method.DeclaringType != "Korda.Orm.MutationModel" ||
            method.MethodName != "GetWith" || method.GenericArity != 0 || method.ReturnType != "Korda.Orm.WithClause" ||
            !method.ParameterTypes.SequenceEqual(["Korda.Orm.Mutation"]) || !method.RefKinds.SequenceEqual(["none"]) ||
            row.GetProperty("SemanticRecipeId").GetString() != recipe || row.GetProperty("ReplayRecipeId").GetString() != recipe ||
            row.GetProperty("ResultRuleId").GetString() != "metadata.cte-mutation" || row.GetProperty("ReceiverRole").GetString() != "None")
            throw CatalogValidator.Invalid("Invalid mutation WITH inspection signature or recipe.");
        return JsonAccessBinding.ReadRoutes(row, ["delete", "insert", "merge", "update"], kind => $"{kind}.model-{kind}-get-with");
    }

}
