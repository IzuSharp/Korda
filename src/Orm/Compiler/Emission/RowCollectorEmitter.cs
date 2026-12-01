using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitCollector(ScalarExpressionPlan node, FiniteRowCollector collector,
        InvocationExpressionSyntax syntax, string function, string type)
    {
        var method = node.Invocation.TargetMethod;
        int degree = collector.Selectors.Length;
        bool variable = method.Arity == 1;
        if (method.Parameters.Length != (variable ? 2 : degree + 1) || node.RawOperands.Length != collector.Count * degree)
            throw RewriteVerifier.Invalid("The collector's source count and selector captures disagree.");
        edits.Add(new(syntax.Expression.Span, owner + "." + function));
        string item = method.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string source = "@" + method.Parameters[0].Name;
        var parameters = new List<string> { $"global::System.Collections.Generic.IEnumerable<{item}> {source}" };
        var captures = new SortedDictionary<int, string>();
        var rows = new List<string>();
        var delegateTypes = new List<string>();
        string vector = function + "_Selectors";
        for (int column = 0; column < degree; column++)
        {
            var selector = collector.Selectors[column];
            var value = selector.Value;
            if (value.Syntax is not InvocationExpressionSyntax captureCall || selector.Binding.OperationId != "atom.a02.value")
                throw RewriteVerifier.Invalid("The selector lost its typed SQL capture.");
            string capture = function + "_Capture" + column;
            edits.Add(new(captureCall.Expression.Span, owner + "." + capture));
            string carrier = selector.Carrier.Keyword;
            string token = Orm + "CapturedParameter<" + carrier + ">";
            string selectorType = $"global::System.Func<{item}, {token}>";
            delegateTypes.Add(selectorType);
            if (!variable) parameters.Add(selectorType + " @" + method.Parameters[column + 1].Name);
            bool declared = value.TargetMethod.Parameters.Length == 2;
            string arguments = carrier + " @" + value.TargetMethod.Parameters[0].Name +
                (declared ? ", " + Orm + "SqlType<" + carrier + "> @" + value.TargetMethod.Parameters[1].Name : "");
            string declaration = declared ? "@" + value.TargetMethod.Parameters[1].Name : RowRecordType(selector.Descriptor);
            helpers.AppendLine($"    internal static {token} {capture}({arguments}) => {Orm}ParameterCapture.Capture({declaration}, @{value.TargetMethod.Parameters[0].Name});");
            recipes.Add(selector.Binding.ReplayRecipeId!);
        }
        if (variable)
        {
            var argument = node.Invocation.Arguments.Single(arg => arg.Parameter!.Ordinal == 1);
            var selectorExpressions = FixedRowComparison.SequenceElements(argument.Value) ??
                throw RewriteVerifier.Invalid("The variable collector selectors lost their finite source.");
            string construction = string.Join(", ", delegateTypes.Select((entry, i) => entry + " s" + i));
            string fields = string.Join(" ", delegateTypes.Select((entry, i) => $"internal readonly {entry} S{i} = s{i};"));
            helpers.AppendLine($"    internal readonly struct {vector}({construction}) {{ {fields} }}");
            helpers.AppendLine($"    internal static {vector} Make{vector}({construction}) => new({string.Join(", ", delegateTypes.Select((_, i) => "s" + i))});");
            RewriteRowList(argument, selectorExpressions, owner + ".Make" + vector);
            parameters.Add(vector + " @" + method.Parameters[1].Name);
        }
        for (int row = 0; row < collector.Count; row++)
        {
            var fields = new List<string>();
            for (int column = 0; column < degree; column++)
            {
                var slot = site.Captures[node.RawOperands[row * degree + column].CaptureOrdinal];
                if (slot.ParameterOrdinal != (variable ? 1 : column + 1) || slot.Descriptor != collector.Selectors[column].Descriptor ||
                    slot.CaptureGuard != "row.selector" || slot.ResultOrdinal != row * degree + column)
                    throw RewriteVerifier.Invalid("The finite collector changed its row or selector order.");
                string select = variable ? "@" + method.Parameters[1].Name + ".S" + column : "@" + method.Parameters[column + 1].Name;
                captures.Add(slot.Ordinal, $"{select}((({item}[]){source})[{row}])");
                fields.Add($"global::{Frozen}(in field.C{slot.Ordinal})");
            }
            rows.Add(Orm + "Sql.Row(" + (variable ? "new " + Orm + "IField[] { " + string.Join(", ", fields) + " }" :
                string.Join(", ", fields)) + ")");
        }
        recipes.Add(node.Binding.ReplayRecipeId!);
        var ordinals = captures.Keys.ToImmutableArray();
        AppendGroup(type, function, ordinals, parameters, captures.Values);
        string fieldsType = string.Join(", ", method.TypeArguments.Skip(1).Select(argument =>
            argument.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
        string rowType = variable ? Orm + "RowExpressionN" : Orm + "RowExpression<" + fieldsType + ">";
        return new(type, ordinals, "new " + rowType + "[] { " + string.Join(", ", rows) + " }");
    }
}
