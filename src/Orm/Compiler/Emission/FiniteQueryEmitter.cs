using System.Collections.Immutable;
using System.Globalization;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class FiniteQueryEmitter
{
    private const string Orm = "global::Korda.Orm.";

    internal static (IReadOnlyList<TextChange> First, ImmutableArray<(InvocationExpressionSyntax, ExpressionSyntax)> Remaining, string Helpers)
        Build(FiniteQueryPlan source, CompiledSitePlan plan, string owner)
    {
        var replay = new List<string>();
        var others = ImmutableArray.CreateBuilder<(InvocationExpressionSyntax, ExpressionSyntax)>();
        TextChange? first = null;
        for (int i = 0; i < source.Definitions.Length; i++)
        {
            var definition = source.Definitions[i];
            var field = definition.Field;
            var syntax = (InvocationExpressionSyntax)definition.Select.Syntax;
            string captured = "default";
            string replayField;
            if (field.CaptureOrdinal is { } id)
            {
                var slot = plan.Captures[id];
                var argument = field.Invocation.Arguments.Single(a => a.Parameter?.Ordinal == slot.ParameterOrdinal);
                if (slot.Descriptor != SqlTypes.Int32.Descriptor || !ReferenceEquals(argument.Value, slot.Expression) ||
                    field.Invocation.Syntax.Span != slot.Operation.SourceSpan) throw RewriteVerifier.Invalid("A selected source no longer matches its snapshot.");
                captured = $"{Orm}ParameterCapture.Capture({Orm}SqlTypes.Int32, {RuntimeValuePlanner.SourceExpression(argument)})";
                replayField = $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in Token)";
            }
            else replayField = Literal(field);
            string query = $"{Orm}Sql.Select({replayField})";
            if (definition.Filter is { } filter)
            {
                captured = $"{Orm}ParameterCapture.Capture({Orm}SqlTypes.Int32, {RuntimeValuePlanner.SourceExpression(filter.Input)})";
                string condition = $"{Orm}FieldOperations.Eq({Literal(filter.Left)}, {Orm}Compilation.CompiledSqlValues.FromCaptured(in Token))";
                query = $"{Orm}QueryOperations.Where({query}, {condition})";
            }
            replay.Add($"{i} => {query}");
            string path = definition.PreservePath ? $"{source.Region.Local.Use.Identifier.Text}.Path + {definition.PathIncrement}" :
                definition.PathIncrement.ToString(CultureInfo.InvariantCulture);
            string expression = $"new {owner}.Args({path}, {i}, {captured})";
            if (syntax == source.Region.Local.Initializer.Syntax) first = new(syntax.Span, expression);
            else others.Add((syntax, QueryExpressionRewriter.ReplaceWhole(syntax, expression)));
        }
        string alternatives = string.Join(", ", replay);
        string helpers = $$"""
            internal readonly struct Args(int path, int definition, {{Orm}}CapturedParameter<int> token)
            {
                internal readonly int Path = path;
                internal readonly int Definition = definition;
                internal readonly {{Orm}}CapturedParameter<int> Token = token;
                internal {{Orm}}Query<int> Replay() => Definition switch { {{alternatives}}, _ => throw new global::System.InvalidOperationException("Unknown finite query definition.") };
            }
            """;
        static string Literal(ScalarExpressionPlan field)
        {
            if (field.Binding.OperationId == "atom.a02.literal" && field.Invocation.Arguments[0].Value.ConstantValue.Value is int number)
                return $"{Orm}Sql.Literal({number.ToString(CultureInfo.InvariantCulture)})";
            if (field.Binding.OperationId is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two")
                return $"{Orm}Sql.{field.Invocation.TargetMethod.Name}()";
            throw RewriteVerifier.Invalid("A finite branch needs a known scalar value.");
        }

        return ([first ?? throw RewriteVerifier.Invalid("A finite query region lost its first definition.")], others.ToImmutable(), helpers);
    }
}
