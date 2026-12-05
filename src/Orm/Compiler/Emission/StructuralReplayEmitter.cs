using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class StructuralReplayEmitter
{
    private const string Capture = "global::Korda.Orm.Execution.CompiledRelationCapture";

    internal static (IReadOnlyList<TextChange> Edits, string Helpers) Build(int relationCount, ImmutableArray<ILocalReferenceOperation> tableReads,
        ExpressionSyntax query, string qualified, string resultType, ImmutableArray<IInvocationOperation> inlineParameters = default, StructuralInputQuery? recordInputs = null)
    {
        // The static factory lives in the source scope, including its aliases and constants.
        // A hit reserves ordinary relation identities without constructing any SQL nodes.
        if (!tableReads.IsEmpty || !inlineParameters.IsDefaultOrEmpty)
            return WithCaptures(relationCount, tableReads, inlineParameters.IsDefault ? [] : inlineParameters, query, qualified, resultType, recordInputs);
        var source = ClosedSource(relationCount, query, qualified, resultType, "Args");
        return ([new(query.Span, source.Expression)], source.Helpers);
    }

    internal static (string Expression, string Helpers) ClosedSource(int relationCount, ExpressionSyntax query,
        string qualified, string resultType, string typeName)
    {
        string replay = $"static () => {query}";
        bool reserve = relationCount != 0;
        string argument = reserve ? $"new {Capture}({relationCount}), {replay}" : replay;
        string ids = reserve ? $"{Capture} ids, " : "";
        string invoke = reserve ? "ids.Replay(source, static f => f())" : "source()";
        string helpers = $"    internal readonly struct {typeName}({ids}global::System.Func<{resultType}> source) {{ internal {resultType} Replay() => {invoke}; }}";
        return ($"new {qualified}.{typeName}({argument})", helpers);
    }

    private static (IReadOnlyList<TextChange> Edits, string Helpers) WithCaptures(int relationCount, ImmutableArray<ILocalReferenceOperation> locals,
        ImmutableArray<IInvocationOperation> inlineParameters, ExpressionSyntax query, string qualified, string resultType, StructuralInputQuery? recordInputs)
    {
        // Read a retained local once. Two textually identical inline factories still allocate
        // distinct handles and must run once each in the original C# argument order.
        var groups = locals.GroupBy(read => read.Local, SymbolEqualityComparer.Default).Select(group => group.Cast<IOperation>().ToArray())
            .Concat(inlineParameters.GroupBy(call => call.Syntax.Span).Select(group => group.Cast<IOperation>().ToArray()))
            .OrderBy(group => group[0].Syntax.SpanStart).ToArray();
        var names = groups.Select(group => group.First().Syntax.ToString()).ToArray();
        var members = groups.Select((_, i) => "Table" + i).ToArray();
        var format = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
        var types = groups.Select(group => group.First().Type!.ToDisplayString(format)).ToArray();
        string stateType = groups.Length == 1 ? types[0] : "(" + string.Join(", ", types.Zip(members, (type, member) => type + " " + member)) + ")";
        string state = groups.Length == 1 ? names[0] : "(" + string.Join(", ", names) + ")";
        string parameter = "__kordaTables";
        var identifiers = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken))
            .Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        while (identifiers.Contains(parameter)) parameter += "_";
        var substitutions = groups.SelectMany((group, i) => group.Select(read =>
            (read.Syntax.Span, Value: groups.Length == 1 ? parameter : parameter + "." + members[i])))
            .ToDictionary(p => p.Span, p => p.Value);
        var reads = query.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Where(node => substitutions.ContainsKey(node.Span));
        var body = query.ReplaceNodes(reads, (node, _) => SyntaxFactory.ParseExpression(substitutions[node.Span]).WithTriviaFrom(node));
        string factory = $"static {parameter} => {body}";
        string callback = $"global::System.Func<{stateType}, {resultType}>";
        bool reserve = relationCount != 0;
        string declaration = reserve ? $"{Capture} ids, " : "";
        string argument = reserve ? $"new {Capture}({relationCount}), " : "";
        string invoke = reserve ? "ids.Replay(state, factory)" : "factory(state)";
        var captures = new List<string>();
        if (recordInputs is { RetainedValuesTable: { } values } retained)
        {
            int slot = Array.FindIndex(groups, group => group[0] is ILocalReferenceOperation read && SymbolEqualityComparer.Default.Equals(read.Local, values.Local));
            if (slot < 0 || retained.Slots.Length != retained.RetainedValueOrdinals.Length)
                throw new InvalidOperationException("The retained VALUES source lost its frozen input layout.");
            string source = groups.Length == 1 ? "state" : "state." + members[slot];
            foreach (var item in retained.Slots)
            {
                string carrier = item.Carrier.ToDisplayString(format);
                int ordinal = retained.RetainedValueOrdinals[item.Ordinal];
                captures.Add($"internal readonly global::Korda.Orm.CapturedParameter<{carrier}> C{item.Ordinal} = global::Korda.Orm.Compilation.CompiledSqlReplay.ReadRetainedValuesInput<{carrier}>({source}, {ordinal});");
            }
        }
        else if (recordInputs is { } input)
        {
            for (int i = 0; i < input.NavigationCells.Length; ++i)
            {
                var cell = input.NavigationCells[i];
                int slot = Array.FindIndex(groups, group => group[0] is ILocalReferenceOperation local && SymbolEqualityComparer.Default.Equals(local.Local, cell.Record.Local));
                if (slot < 0) throw new InvalidOperationException("Navigation lost a retained record source.");
                string source = groups.Length == 1 ? "state" : "state." + members[slot];
                string carrier = input.Slots[i].Carrier.ToDisplayString(format);
                string row = ((INamedTypeSymbol)cell.Record.Local.Type).TypeArguments[0].ToDisplayString(format);
                captures.Add($"internal readonly global::Korda.Orm.CapturedParameter<{carrier}> C{i} = global::Korda.Orm.Compilation.CompiledSqlValues.RecordParameter<{row}, {carrier}>({source}, {cell.Column}, global::Korda.Orm.SqlTypes.{cell.TypeMember});");
            }
        }
        string helpers = $"    internal readonly struct Args({declaration}{stateType} state, {callback} factory) {{ {string.Join("\n", captures)} internal {resultType} Replay() => {invoke}; }}";
        return ([new(query.Span, $"new {qualified}.Args({argument}{state}, {factory})")], helpers);
    }
}
