using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private string EmitDynamicRows(ScalarExpressionPlan node, IParameterSymbol parameter, string name,
        string function, SortedDictionary<int, string> sources)
    {
        bool list = FixedRowComparison.DynamicRecordSequence(parameter.Type);
        int degree = node.RecordConversions.Length;
        int count = list ? FixedRowComparison.RecordSequenceLength(
            node.Invocation.Arguments.Single(a => a.Parameter?.Ordinal == parameter.Ordinal).Value)
            ?? throw RewriteVerifier.Invalid("The record list has no finite shape.") : 1;
        var cells = node.RawOperands.Where(raw => raw.ParameterOrdinal == parameter.Ordinal).ToArray();
        if (degree == 0 || cells.Length != count * degree)
            throw RewriteVerifier.Invalid("The record cells do not match the declared physical degree.");
        string array = parameter.Type is IArrayTypeSymbol ? name : "((" + Orm + "DynamicRecord[])" + name + ")";
        var rows = new List<string>();
        string layout = function + "_Record" + parameter.Ordinal;
        if (count != 0)
        {
            var descriptors = cells.Take(degree).Select(cell => RowRecordType(site.Captures[cell.CaptureOrdinal].Descriptor) + ".Descriptor");
            var conversions = node.RecordConversions.Select(conversion => conversion is null ? "null" :
                Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(conversion, quote: true));
            helpers.AppendLine($"    private static readonly {Orm}SqlTypeDescriptor[] {layout}Types = [{string.Join(", ", descriptors)}];");
            helpers.AppendLine($"    private static readonly string?[] {layout}Conversions = [{string.Join(", ", conversions)}];");
        }
        for (int rowIndex = 0; rowIndex < count; rowIndex++)
        {
            string record = list ? array + "[" + rowIndex + "]" : name;
            var fields = new List<string>();
            for (int column = 0; column < degree; column++)
            {
                int ordinal = cells[rowIndex * degree + column].CaptureOrdinal;
                var slot = site.Captures[ordinal];
                if (slot.ParameterOrdinal != parameter.Ordinal || slot.Operation.SourceSpan != node.Invocation.Syntax.Span ||
                    slot.Descriptor != site.Captures[cells[column].CaptureOrdinal].Descriptor)
                    throw RewriteVerifier.Invalid("A record cell changed its source or declared SQL type.");
                string type = RowRecordType(slot.Descriptor);
                string validated = column == 0
                    ? $"{Orm}Compilation.CompiledSqlReplay.RequireRowRecord({record}, {layout}Types, {layout}Conversions)" : record;
                sources.Add(ordinal, $"{Orm}ParameterCapture.Capture({type}, {validated}.Get({column}, {type}))");
                fields.Add($"global::{Frozen}(in field.C{ordinal})");
            }
            var selected = node.ConstantValue is RetainedRecordSource { KeyPositions.IsDefault: false } key ?
                key.KeyPositions.Select(index => fields[index]) : fields;
            rows.Add(Orm + "Sql.Row(new " + Orm + "IField[] { " + string.Join(", ", selected) + " })");
        }
        return list ? "new " + Orm + "RowExpressionN[] { " + string.Join(", ", rows) + " }" : rows.Single();
    }

    private static string RowRecordType(SqlTypeDescriptor descriptor) => descriptor == SqlTypes.NullableText.Descriptor
        ? Orm + "Sql.GetDataType<string>()" : Orm + "SqlTypes." + ScalarValueType.Of(descriptor).Member;
}
