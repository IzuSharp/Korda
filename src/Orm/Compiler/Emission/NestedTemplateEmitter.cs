using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Generation.Model;

namespace Korda.Orm.Compiler.Emission;

internal static partial class StaticTemplateEmitter
{
    internal static string Nested(RenderedPlan template, string profileField, string resultType, DtoProjection dto)
    {
        if (template.Result is not { } shape || shape.Members.Length != dto.OutputFields.Length || !template.ListParameters.IsEmpty ||
            template.TemplateId.Value is not { Length: 64 } id || id.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
            throw RewriteVerifier.Invalid("The statically mapped nested result does not match the rendered projection.");

        var types = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ClrTypeIdentity.FromRuntime(typeof(ReadOnlyMemory<byte>)).CanonicalName] = "global::System.ReadOnlyMemory<byte>"
        };
        foreach (var output in dto.OutputFields) Register(output.Member);

        string DescriptorOf(SqlTypeDescriptor descriptor) =>
            WriteDescriptor(descriptor, types.TryGetValue(descriptor.ClrIdentity.CanonicalName, out var name)
                ? name : ScalarValueType.Of(descriptor).Keyword);

        void Register(MemberPlan member)
        {
            types[member.ClrIdentity] = member.TypeOfName;
            if (member.Nested is not { } nested) return;
            types[nested.ElementIdentity] = nested.ElementTypeOf;
            if (nested.Row is { } row)
                foreach (var child in row.Members) Register(child);
        }

        string Column(ResultColumn column) =>
            $"new {Orm}ResultColumn({Number(column.Ordinal)}, {Literal(column.Alias)}, {DescriptorOf(column.Type)}, {Literal(column.ConversionId)})";
        string Member(ResultMember member) =>
            $"new {Orm}ResultMember({Literal(member.Name)}, {Number(member.FirstOrdinal)}, {Number(member.Width)}, " +
            $"{Orm}ResultMemberKind.{member.Kind}, {DescriptorOf(member.LogicalType)}, {Layout(member.Nested)})";
        string Json(NestedJsonMember cell) =>
            $"new {Orm}NestedJsonMember({Number(cell.CellIndex)}, {Literal(cell.Name)}, {Orm}ResultMemberKind.{cell.Kind}, " +
            $"{DescriptorOf(cell.LogicalType)}, {Layout(cell.Nested)}, {Literal(cell.ConversionId)})";
        string Layout(NestedShapeDescriptor? nested)
        {
            if (nested is null) return "null";
            var budget = nested.Budget;
            return $"new {Orm}NestedShapeDescriptor({Literal(nested.Id)}, [{string.Join(", ", nested.RowColumns.Select(Column))}], " +
                $"[{string.Join(", ", nested.RowMembers.Select(Member))}], [{string.Join(", ", nested.JsonMembers.Select(Json))}], " +
                $"{Orm}NestedPresencePolicy.{nested.Presence}, new {Orm}NestedBudget({Number(budget.MaxBytes)}, " +
                $"{Number(budget.MaxItems)}, {Number(budget.MaxDepth)}), {Literal(nested.MappingId)})";
        }

        string result = $"new {Orm}ResultShape([{string.Join(", ", shape.Columns.Select(Column))}], [{string.Join(", ", shape.Members.Select(Member))}])";
        return QueryTemplate(template, profileField, resultType, result);
    }
}
