using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class SubqueryRecordEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private static readonly SymbolDisplayFormat TypeName = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
        SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, CompiledSitePlan site, string owner, string row)
    {
        if (input.Call.Syntax is not InvocationExpressionSyntax original || input.Root.Syntax is not ExpressionSyntax root ||
            site.Captures.Length != input.Slots.Length) throw RewriteVerifier.Invalid("Expected one fixed scalar record comparison.");
        var method = input.Call.TargetMethod;
        var carrier = (method.IsExtensionMethod ? method.TypeArguments[0] : method.ContainingType.TypeArguments[0]).ToDisplayString(TypeName);
        if (input.RecordLower is { } first)
            return StagedRecords(input, first, site, original, root, carrier, owner, row);
        bool stage = input.Call.Instance is not null;
        string subject = Orm + (stage ? "SelectBetweenStep" : "Query") + "<" + carrier + ">";
        var names = root.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string state = "__kordaRecords";
        while (names.Contains(state)) state += "_";
        var declarations = new List<string> { subject + " subject" };
        var arguments = new List<string>();
        var members = new List<string> { "internal readonly " + subject + " Subject;" };
        var assignments = new List<string> { "Subject = subject;" };
        var operands = new SortedDictionary<int, string>();
        if (input.Call.Instance is { } receiver) arguments.Add("subject: " + receiver.Syntax);
        foreach (var arg in input.Arguments)
        {
            int ordinal = arg.Parameter!.Ordinal;
            string source = RuntimeValuePlanner.SourceExpression(arg).ToString();
            if (!stage && ordinal == 0)
            {
                arguments.Add("subject: " + source);
                continue;
            }
            string local = "operand" + ordinal;
            var role = input.Method.ParameterRoles[ordinal].Role;
            declarations.Add(arg.Parameter.Type.ToDisplayString(TypeName) + " " + local);
            if (arg.ArgumentKind == ArgumentKind.ParamArray && arg.Value is IArrayCreationOperation { Initializer: { } values })
                source = "new " + Orm + "DynamicRecord[] { " + string.Join(", ", values.ElementValues.Select(v => v.Syntax.ToString())) + " }";
            arguments.Add(local + ": " + source);
            if (role == ArgumentRole.StructuralConstant)
            {
                members.Add("internal readonly " + Orm + "ComparisonKind Operator;");
                assignments.Add("Operator = " + local + ";");
                operands[ordinal] = state + ".Operator";
            }
        }
        foreach (var slot in input.Slots)
        {
            var capture = site.Captures[slot.Ordinal];
            if (capture.Descriptor != slot.Descriptor || capture.ParameterOrdinal != slot.Argument.Parameter!.Ordinal)
                throw RewriteVerifier.Invalid("The materialized record no longer matches its proved scalar projection.");
            int arg = slot.Argument.Parameter.Ordinal;
            string record = "operand" + arg + (slot.ElementIndex is int i ? $"[{i}]" : "");
            members.Add($"internal readonly {Orm}CapturedParameter<{carrier}> C{slot.Ordinal};");
            assignments.Add($"C{slot.Ordinal} = {Orm}Compilation.CompiledSqlReplay.CaptureSubqueryRecord(subject, {record});");
            if (slot.ElementIndex is null)
                operands[arg] = $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.C{slot.Ordinal})";
        }

        string replay;
        if (method.Name is nameof(ExtendedRelationalOperations.In) or nameof(ExtendedRelationalOperations.NotIn))
        {
            string tokens = string.Join(", ", input.Slots.Select(slot => state + ".C" + slot.Ordinal));
            string negate = method.Name == nameof(ExtendedRelationalOperations.NotIn) ? "true" : "false";
            replay = $"{Orm}Compilation.CompiledSqlReplay.SubqueryMembershipRecords({state}.Subject, [{tokens}], {negate})";
        }
        else if (stage)
            replay = state + ".Subject.And(" + operands[0] + ")";
        else
        {
            var args = new List<string> { state + ".Subject" };
            string name = method.Name;
            if (name is nameof(ExtendedRelationalOperations.IsDistinctFrom) or nameof(ExtendedRelationalOperations.IsNotDistinctFrom))
            {
                args.Add(Orm + "ComparisonKind." + name);
                name = nameof(ExtendedRelationalOperations.Compare);
            }
            args.AddRange(operands.Values);
            replay = Orm + "ExtendedRelationalOperations." + name + "(" + string.Join(", ", args) + ")";
        }
        var body = root.ReplaceNode(original, SyntaxFactory.ParseExpression(replay));
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        members.Add("private readonly " + callback + " replay;");
        declarations.Add(callback + " replay");
        assignments.Add("this.replay = replay;");
        arguments.Add($"replay: static {state} => {body}");
        string helper = $$"""
            internal readonly struct Args
            {
                {{string.Join("\n", members)}}
                internal Args({{string.Join(", ", declarations)}})
                {
                    {{string.Join("\n", assignments)}}
                }
                internal {{Orm}}Query<{{row}}> Replay() => replay(this);
            }
            """;
        return ([new(root.Span, $"new {owner}.Args({string.Join(", ", arguments)})")], helper, "field.Replay()");
    }
    private static (IReadOnlyList<TextChange>, string, string) StagedRecords(StructuralInputQuery input, SubqueryRecordLower first,
        CompiledSitePlan site, InvocationExpressionSyntax original, ExpressionSyntax root, string carrier, string owner, string row)
    {
        if (input.Slots is not [var low, var high] || low.Ordinal != 0 || high.Ordinal != 1 ||
            site.Captures[0].Operation.SourceSpan != first.Call.Syntax.Span || site.Captures[1].Operation.SourceSpan != input.Call.Syntax.Span)
            throw RewriteVerifier.Invalid("The ordered SELECT record endpoints no longer match their capture sites.");
        string state = "__kordaRange";
        while (root.DescendantTokens().Any(token => token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText == state)) state += "_";
        var firstArguments = first.Call.Arguments.Select(argument =>
            (argument.Parameter!.Ordinal == 0 ? "subject: " : "record: ") + RuntimeValuePlanner.SourceExpression(argument));
        string begin = $"new {owner}.Lower({string.Join(", ", firstArguments)})";
        string last = RuntimeValuePlanner.SourceExpression(high.Argument).ToString();
        string From(int ordinal) => $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.C{ordinal})";
        var replacement = SyntaxFactory.ParseExpression($"{state}.Subject.{first.Call.TargetMethod.Name}({From(0)}).And({From(1)})");
        var replay = root.ReplaceNode(original, replacement);
        string query = $"{Orm}Query<{carrier}>";
        string token = $"{Orm}CapturedParameter<{carrier}>";
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        string helper = $$"""
            internal readonly struct Lower
            {
                internal readonly {{query}} Subject;
                internal readonly {{token}} Value;
                internal Lower({{query}} subject, {{Orm}}DynamicRecord record)
                {
                    Subject = subject;
                    Value = {{Orm}}Compilation.CompiledSqlReplay.CaptureSubqueryRecord(subject, record);
                }
            }
            internal readonly struct Args
            {
                internal readonly {{query}} Subject;
                internal readonly {{token}} C0;
                internal readonly {{token}} C1;
                private readonly {{callback}} replay;
                internal Args(Lower lower, {{Orm}}DynamicRecord upper, {{callback}} replay)
                {
                    Subject = lower.Subject;
                    C0 = lower.Value;
                    C1 = {{Orm}}Compilation.CompiledSqlReplay.CaptureSubqueryRecord(Subject, upper);
                    this.replay = replay;
                }
                internal {{Orm}}Query<{{row}}> Replay() => replay(this);
            }
            """;
        return ([new(root.Span, $"new {owner}.Args({begin}, {last}, static {state} => {replay})")], helper, "field.Replay()");
    }
}
