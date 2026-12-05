using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;

namespace Korda.Orm.Compiler.Emission;

internal static class ParameterFactoryEmitter
{
    internal static string IdentityGuard(int index, RenderedPlan template, BoundaryLayout layout)
    {
        if (template.TemplateId != layout.TemplateId)
            throw new ProtocolException("ORMPC022", "The physical parameter factory and the dispatched template have different identities.");
        string expected = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(layout.TemplateId.Value, quote: true);
        return $"Template{index}.Id.Value != {expected} ? throw new global::Korda.Orm.KordaOrmException(\"ORMPC022\", \"CompiledDispatch\", \"The template does not match its compiled factory.\") : ";
    }

    internal static string Write(int index, RenderedPlan plan, BoundaryLayout layout, System.Collections.Immutable.ImmutableArray<CaptureSlot> captures,
        System.Collections.Immutable.ImmutableArray<ExplicitParameterInput> explicitInputs = default, bool sharedBranchToken = false)
    {
        string exec = "global::Korda.Orm.Execution.";
        string name = "Factory" + index;
        var fields = new StringBuilder();
        var pure = new StringBuilder();
        var validate = new StringBuilder();
        var add = new StringBuilder();
        if (layout.OccurrenceTokenMap.Length != plan.Parameters.Length || layout.ListShapeInputIds.Any(id =>
                explicitInputs.IsDefault || (uint)id >= (uint)explicitInputs.Length || explicitInputs[id].SourceKind != ExplicitInputKind.ListShape))
            throw new ProtocolException("ORMPC022", "The generated factory has an inconsistent capture layout.");
        // An explicit empty binding still has a shape obligation even though it has no writer tokens.
        if (!layout.ListShapeInputIds.IsEmpty && plan.Parameters.IsEmpty)
            pure.AppendLine("        args.ValidateBinding();");
        foreach (var occurrence in plan.Parameters)
        {
            var token = layout.OccurrenceTokenMap[occurrence.Ordinal];
            (SqlTypeDescriptor? descriptor, int? resultOrdinal) = token.SourceKind switch
            {
                TokenSourceKind.CaptureSlot when (uint)token.SourceId < (uint)captures.Length =>
                    (captures[token.SourceId].Descriptor, captures[token.SourceId].ResultOrdinal),
                TokenSourceKind.ExplicitParameterInput when !explicitInputs.IsDefault && (uint)token.SourceId < (uint)explicitInputs.Length =>
                    (explicitInputs[token.SourceId].Descriptor, explicitInputs[token.SourceId].ResultTokenOrdinal),
                _ => (null, null)
            };
            int logical = token.SourceKind == TokenSourceKind.ExplicitParameterInput && !explicitInputs.IsDefault && (uint)token.SourceId < (uint)explicitInputs.Length ?
                explicitInputs[token.SourceId].LogicalSlot : token.SourceId;
            bool listElement = occurrence.ElementIndex >= 0 && plan.ListParameters.Any(list => list.Slot == occurrence.Slot &&
                list.ElementType == occurrence.Type && occurrence.ElementIndex < list.Count);
            if (listElement && token.SourceKind == TokenSourceKind.CaptureSlot) logical = checked((int)(occurrence.Slot.Value - 1));
            if (descriptor != occurrence.Type || token.LogicalSlot != logical ||
                occurrence.Slot.Value != token.LogicalSlot + 1L || token.ResultTokenOrdinal != resultOrdinal || token.ElementIndex != occurrence.ElementIndex || occurrence.ElementIndex != -1 && !listElement)
                throw new ProtocolException("ORMPC022", "The physical parameter does not identify the factory's typed capture.");
            string keyword = token.SourceKind == TokenSourceKind.CaptureSlot
                ? ScalarValueType.CaptureKeyword(captures[token.SourceId]) : ScalarValueType.IsNamedCarrier(explicitInputs[token.SourceId].ValueType, occurrence.Type)
                    ? explicitInputs[token.SourceId].ValueType.ToDisplayString(Microsoft.CodeAnalysis.SymbolDisplayFormat.FullyQualifiedFormat)
                    : ArrayCaptureCarrier.Keyword(occurrence.Type) ?? ScalarValueType.Of(occurrence.Type).SourceKeyword(explicitInputs[token.SourceId].ValueType);
            int i = occurrence.Ordinal;
            string parameter = $"Template{index}.Parameters[{i}]";
            fields.AppendLine($"        private readonly {exec}PreparedParameterWriter<{keyword}> Writer{i} = services.PrepareWriter(global::Korda.Orm.SqlTypes.Define<{keyword}>({parameter}.Type));");
            string sourceMember = Member(token);
            if (occurrence.JsonTemporalMember?.PathSlot is { } selector)
            {
                var path = plan.Parameters.First(p => p.Slot == selector && p.Constraint is
                    ParameterValueConstraint.SqliteJsonMemberIndexPath or ParameterValueConstraint.SqliteJsonTemporalPath or ParameterValueConstraint.MySqlJsonMemberIndexPath);
                string pathMember = Member(layout.OccurrenceTokenMap[path.Ordinal]);
                parameter = $"global::Korda.Orm.ParameterCapture.ResolveTemporalPath(in args.{pathMember}, {parameter})";
            }
            pure.AppendLine($"        global::Korda.Orm.ParameterCapture.Validate(in args.{sourceMember}, {parameter});");
            validate.AppendLine($"            Writer{i}.Validate(in args.{sourceMember}, {parameter});");
            add.AppendLine($"            Writer{i}.Add(in target, in args.{sourceMember}, {parameter});");
        }
        string Member(OccurrenceTokenBinding token)
        {
            if (sharedBranchToken) return "Token";
            int field = token.SourceKind == TokenSourceKind.CaptureSlot ? token.SourceId :
                explicitInputs[token.SourceId].SourceKind == ExplicitInputKind.ListElement ? token.ResultTokenOrdinal : token.LogicalSlot;
            return "C" + field;
        }
        return $$"""
                private sealed class {{name}}({{exec}}ProviderServices services) : {{exec}}CompiledArgumentFactory<Args>(services)
                {
            {{fields}}
                    public override void Validate(in Args args)
                    {
            {{validate}}
                    }
                    protected override void Add(in {{exec}}ParameterTarget target, in Args args)
                    {
            {{add}}
                    }
                }
                private static void Validate{{index}}(in Args args)
                {
            {{pure}}
                }
            """;
    }
}
