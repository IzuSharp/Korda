using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

internal static class FamilyRenderParity
{
    private static readonly Dictionary<string, string> FamilyByOperation = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, HashSet<DatabaseFamily>> ProfilesByFamily = new(StringComparer.Ordinal);
    private static readonly Lazy<ILookup<string, MethodBinding>> Bindings = new(() =>
        MethodBindingCatalog.Core.Bindings.ToLookup(binding => binding.DocumentationId, StringComparer.Ordinal));

    internal static void Begin(string suite)
    {
        if (suite is not ("all" or "semantics" or "ddl-model")) return;
        var directory = Environment.GetEnvironmentVariable("KORDA_TEST_OPERATION_CATALOG");
        for (var parent = new DirectoryInfo(AppContext.BaseDirectory); directory is null && parent is not null; parent = parent.Parent)
        {
            var candidate = Path.Combine(parent.FullName, "src/Orm/Language/Catalog/operations");
            if (Directory.Exists(candidate)) directory = candidate;
        }
        if (directory is null) throw new DirectoryNotFoundException("Cannot find the language operation catalogue for renderer parity.");
        foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
        {
            using var stream = File.OpenRead(path);
            using var doc = JsonDocument.Parse(stream);
            var family = doc.RootElement.GetProperty("FamilyId").GetString()!;
            var operations = doc.RootElement.GetProperty("Operations");
            if (operations.GetArrayLength() == 0)
            {
                if (family is not ("X02" or "X03" or "X04" or "X05"))
                    throw new InvalidDataException($"The catalogue has no executable operations or established boundary for {family}.");
                continue;
            }
            bool ddl = family.StartsWith('D');
            if (suite == "semantics" && ddl || suite == "ddl-model" && !ddl) continue;
            ProfilesByFamily.Add(family, []);
            foreach (var row in operations.EnumerateArray())
                FamilyByOperation.Add(row.GetProperty("OperationId").GetString()!, family);
        }
        if (ProfilesByFamily.Count == 0) throw new InvalidDataException($"The {suite} operation catalogue is empty.");
    }

    internal static void Check(CompiledSitePlan plan, RenderedPlan actual, TemplateId id, string sql,
        ResultShape? result, ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> lists)
    {
        var compiledSlots = new Dictionary<SlotId, int>();
        var ordinarySlots = new Dictionary<SlotId, int>();
        if (actual.TemplateId != id || actual.Sql != sql ||
            !actual.Parameters.Select(p => Canonical(compiledSlots, p))
                .SequenceEqual(parameters.Select(p => Canonical(ordinarySlots, p))) ||
            !actual.ListParameters.Select(p => p with { Slot = Canonical(compiledSlots, p.Slot) })
                .SequenceEqual(lists.Select(p => p with { Slot = Canonical(ordinarySlots, p.Slot) })) ||
            (actual.Result is null) != (result is null) || result is not null &&
            (!actual.Result!.Columns.SequenceEqual(result.Columns) || !Members(actual.Result.Members, result.Members)))
            throw new InvalidDataException($"Compiled and ordinary rendering differ on {actual.Profile.Family} for {plan.Site.Root.Syntax}.");

        if (ProfilesByFamily.Count == 0) return;
        var receivers = plan.StructuralQuery?.ReceiverOperations ?? plan.StructuralInputQuery?.ReceiverOperations ??
            plan.Ddl?.ReceiverOperations ?? plan.ClosedMutationCommand?.ReceiverOperations;
        foreach (var operation in plan.Site.Root.DescendantsAndSelf())
        {
            if (receivers?.TryGetValue(operation.Syntax.Span, out var selected) == true)
            {
                Record(selected);
                continue;
            }
            var symbol = operation switch
            {
                IInvocationOperation call => call.TargetMethod,
                IPropertyReferenceOperation property => property.Property.GetMethod,
                _ => null
            };
            if (symbol is null) continue;
            var method = KnownMethodMatcher.Definition(symbol);
            if (method.GetDocumentationCommentId() is not { } documentationId) continue;
            foreach (var binding in Bindings.Value[documentationId])
                if (binding.ReceiverOperations.IsEmpty && binding.SourceAliases.IsEmpty && binding.OperationId is { } idFromMethod &&
                    MethodBindingCatalog.Core.Matches(method, binding))
                    Record(idFromMethod);
        }
        if (plan.ScalarExpression is { } scalar)
            foreach (var operation in scalar.SelectedMetadataOperations()) Record(operation);

        void Record(string operation)
        {
            if (FamilyByOperation.TryGetValue(operation, out var family)) ProfilesByFamily[family].Add(actual.Profile.Family);
        }
    }

    // The two renders allocate their own slot IDs. Keep repeated-use relationships across both physical and list layouts.
    private static SlotId Canonical(Dictionary<SlotId, int> slots, SlotId slot)
    {
        if (!slots.TryGetValue(slot, out int ordinal)) slots.Add(slot, ordinal = slots.Count);
        return new SlotId(ordinal + 1);
    }

    private static ParameterOccurrence Canonical(Dictionary<SlotId, int> slots, ParameterOccurrence occurrence)
    {
        var slot = Canonical(slots, occurrence.Slot);
        var member = occurrence.JsonTemporalMember;
        if (member?.PathSlot is { } path) member = member with { PathSlot = Canonical(slots, path) };
        return occurrence with { Slot = slot, JsonTemporalMember = member };
    }

    private static bool Members(ImmutableArray<ResultMember> compiled, ImmutableArray<ResultMember> ordinary) =>
        compiled.Length == ordinary.Length && compiled.Zip(ordinary).All(pair =>
            pair.First with { Nested = null } == pair.Second with { Nested = null } && Nested(pair.First.Nested, pair.Second.Nested));

    private static bool Nested(NestedShapeDescriptor? actual, NestedShapeDescriptor? expected) =>
        actual is null || expected is null ? actual == expected :
        actual.Id == expected.Id && actual.MappingId == expected.MappingId && actual.Presence == expected.Presence &&
        actual.Budget == expected.Budget && actual.RowColumns.SequenceEqual(expected.RowColumns) &&
        Members(actual.RowMembers, expected.RowMembers) && actual.JsonMembers.Length == expected.JsonMembers.Length &&
        actual.JsonMembers.Zip(expected.JsonMembers).All(pair =>
            pair.First with { Nested = null } == pair.Second with { Nested = null } && Nested(pair.First.Nested, pair.Second.Nested));

    internal static void Verify()
    {
        if (ProfilesByFamily.Count == 0) return;
        var missing = ProfilesByFamily.Where(pair => pair.Value.Count == 0).Select(pair => pair.Key).Order().ToArray();
        if (missing.Length > 0)
            throw new InvalidDataException("No ordinary/compiled render comparison for " + string.Join(", ", missing));
        var profileCounts = ProfilesByFamily.Values.SelectMany(profiles => profiles).GroupBy(profile => profile)
            .OrderBy(group => group.Key).Select(group => $"{group.Key}={group.Count()}");
        Console.WriteLine($"Verified SQL, parameter layouts, result shapes and template IDs for {ProfilesByFamily.Count} families ({string.Join(", ", profileCounts)}).");
    }
}
