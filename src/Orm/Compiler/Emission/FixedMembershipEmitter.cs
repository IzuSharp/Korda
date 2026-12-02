using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal static class FixedMembershipEmitter
{
    private const string Orm = "global::Korda.Orm.";

    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery source, CompiledSitePlan site, string owner, string row)
    {
        var query = (ExpressionSyntax)source.Root.Syntax;
        bool records = source.Method.ResultRuleId == "comparison.fixed-records";
        var list = source.MembershipList;
        if (!records && (list is null || source.Slots.Length != list.Count) || source.Call.Syntax is not InvocationExpressionSyntax operation ||
            source.Call.TargetMethod.TypeArguments is not [var type]) throw RewriteVerifier.Invalid("The fixed membership layout is inconsistent.");
        string carrier = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        var names = query.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string state = "__kordaList";
        while (names.Contains(state)) state += "_";
        var arguments = new List<string>();
        foreach (var argument in source.Arguments)
        {
            string name = argument.Parameter!.Ordinal == 0 ? "subject" : "items";
            string expression = argument is { ArgumentKind: ArgumentKind.ParamCollection, Value: ICollectionExpressionOperation expanded }
                ? "[" + string.Join(", ", expanded.Elements.Select(element => RuntimeValuePlanner.ExpandedExpression(argument, element))) + "]"
                : RuntimeValuePlanner.SourceExpression(argument).ToString();
            arguments.Add(name + ": " + expression);
        }
        string extraArgument = records ? (source.Call.TargetMethod.Name == nameof(FieldOperations.NotIn) ? ", true" : ", false") : "";
        string replay = "global::" + source.Method.ReplayRecipeId + $"({state}.Subject, {state}.Items{extraArgument})";
        var body = query.ReplaceNode(operation, SyntaxFactory.ParseExpression(replay));
        arguments.Add($"replay: static {state} => {body}");
        string token = Orm + $"CapturedParameter<{carrier}>";
        string items = $"global::System.Collections.Immutable.ImmutableArray<{token}>";
        bool frozen = source.Method.ResultRuleId == "comparison.fixed-tokens";
        string input = records ? "global::System.Collections.Generic.IEnumerable<global::Korda.Orm.DynamicRecord>" : frozen ? items : $"global::System.Collections.Generic.IEnumerable<{carrier}>";
        string capture = records ? Orm + "Compilation.CompiledSqlReplay.CaptureMembershipRecords(subject, items)" :
            Orm + "ParameterCapture." + (frozen ? "FreezeList" : "CaptureList") + "(subject.Type, items)";
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        var fields = new List<string>();
        var assignments = new List<string>();
        foreach (var slot in source.Slots)
        {
            if (slot.ElementIndex != slot.Ordinal || !records && slot.Descriptor != list!.ElementType || site.Captures[slot.Ordinal].Descriptor != slot.Descriptor)
                throw RewriteVerifier.Invalid("The list element does not match its captured token.");
            fields.Add($"internal readonly {token} C{slot.Ordinal};");
            assignments.Add($"C{slot.Ordinal} = Items[{slot.Ordinal}];");
        }
        string helper = $$"""
            internal readonly struct Args
            {
                internal readonly {{Orm}}Field<{{carrier}}> Subject;
                internal readonly {{items}} Items;
                private readonly {{callback}} replay;
                {{string.Join("\n", fields)}}
                internal Args({{Orm}}Field<{{carrier}}> subject, {{input}} items, {{callback}} replay)
                {
                    Subject = subject;
                    Items = {{capture}};
                    {{string.Join("\n", assignments)}}
                    this.replay = replay;
                }
                internal {{Orm}}Query<{{row}}> Replay() => replay(this);
            }
            """;
        return ([new(query.Span, $"new {owner}.Args({string.Join(", ", arguments)})")], helper, "field.Replay()");
    }
}
