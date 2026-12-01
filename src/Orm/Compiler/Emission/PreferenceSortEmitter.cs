using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitPreference(ScalarExpressionPlan node, ConstantPreference preference, string type, string function)
    {
        var key = Emit(node.Operands.Single(), root: false);
        var method = node.Invocation.TargetMethod;
        if (node.RawOperands.Length != preference.Entries.Length * 2)
            throw RewriteVerifier.Invalid("The ordered preference entries do not match their snapshot inventory.");
        var parameters = new List<string> { key.Type + " @" + method.Parameters[0].Name };
        var format = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
        parameters.AddRange(method.Parameters.Skip(1).Select(parameter =>
            (parameter.IsParams ? "params " : "") + parameter.Type.ToDisplayString(format) + " @" + parameter.Name));
        var captures = new SortedDictionary<int, string>();
        foreach (int ordinal in key.Ordinals) captures.Add(ordinal, "@" + method.Parameters[0].Name + ".C" + ordinal);
        string rank = Orm + "SqlTypes." + preference.Rank.Member;
        string replay = Orm + "Sql.Case(" + key.Replay + ", " + rank + ")";
        for (int index = 0; index < preference.Entries.Length; index++)
        {
            var entry = preference.Entries[index];
            int match = node.RawOperands[2 * index].CaptureOrdinal;
            int result = node.RawOperands[2 * index + 1].CaptureOrdinal;
            if (site.Captures[match].Descriptor != SqlTypes.Int32.Descriptor || site.Captures[result].Descriptor != preference.Rank.Descriptor)
                throw RewriteVerifier.Invalid("The preference snapshots changed their key or result type.");
            captures.Add(match, Orm + "ParameterCapture.Capture(" + Orm + "SqlTypes.Int32, " + LiteralOperand(entry.Key) + ")");
            string value = entry.Value is null ? "null" : LiteralOperand(entry.Value);
            captures.Add(result, Orm + "ParameterCapture.Capture(" + rank + ", (" + preference.Rank.Keyword + ")" + value + ")");
            replay = $"{Orm}CaseOperations.When({replay}, global::{Frozen}(in field.C{match}), global::{Frozen}(in field.C{result}))";
        }
        var ordinals = captures.Keys.ToImmutableArray();
        AppendGroup(type, function, ordinals, parameters, captures.Values);
        if (preference.Entries.IsEmpty) replay = Orm + "PreferenceSort.SortAsc(" + key.Replay + ", global::System.Array.Empty<int>())";
        else
        {
            string end = preference.Rank.Member == nameof(SqlTypes.Text) ? "EndReference" : "End";
            replay = Orm + "FieldOperations.Asc(" + Orm + "CaseOperations." + end + "(" + replay + "))";
        }
        recipes.Add(node.Binding.ReplayRecipeId!);
        return new(type, ordinals, replay);
    }
}
