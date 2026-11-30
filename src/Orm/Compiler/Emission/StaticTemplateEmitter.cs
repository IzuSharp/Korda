using System.Globalization;
using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.Compiler.Emission;

internal static class StaticTemplateEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private static string Literal(string? value) => value is null ? "null" : SymbolDisplay.FormatLiteral(value, quote: true);
    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "null";

    internal static string Profile(SqlProfile profile)
    {
        var settings = new StringBuilder("global::System.Collections.Immutable.ImmutableDictionary<string,string>.Empty");
        foreach (var (name, value) in profile.Settings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            settings.Append($".Add({Literal(name)}, {Literal(value)})");
        return $"new({Orm}DatabaseFamily.{profile.Family}, new global::System.Version({Literal(profile.MinimumVersion.ToString())}), " +
            $"new global::System.Version({Literal(profile.MaximumExclusive.ToString())}), {Orm}PlaceholderStyle.{profile.Placeholders}, {settings})";
    }

    private static string Descriptor(SqlTypeDescriptor descriptor, string type)
    {
        if (descriptor.ClrIdentity != ClrTypeIdentity.FromRuntime(type == "int" ? typeof(int) : typeof(long)))
            throw RewriteVerifier.Invalid("The scalar template requires a different CLR carrier.");
        var facets = descriptor.Facets;
        string element = facets.ElementType is { } elementType ? $"new {Orm}SqlTypeId({Literal(elementType.Value)})" : "null";
        return $"new {Orm}SqlTypeDescriptor(new {Orm}SqlTypeId({Literal(descriptor.Id.Value)}), typeof({type}), " +
            $"{Orm}SqlNullability.{descriptor.Nullability}, new {Orm}TypeFacets({Number(facets.Length)}, {Number(facets.Precision)}, " +
            $"{Number(facets.Scale)}, {element}, {Literal(facets.Domain)}))";
    }

    internal static string Scalar(RenderedPlan template, string profileField, string resultType)
    {
        if (template.Result is not { Columns: [var column], Members: [var member] } ||
            member.Kind != ResultMemberKind.Scalar || member.Nested is not null ||
            column.Ordinal != 0 || member.FirstOrdinal != 0 || member.Width != 1 ||
            !template.ListParameters.IsEmpty ||
            template.TemplateId.Value is not { Length: 64 } id || id.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
            throw RewriteVerifier.Invalid("Inconsistent scalar template metadata.");

        string shape = $"new {Orm}ResultShape([new {Orm}ResultColumn(0, {Literal(column.Alias)}, {Descriptor(column.Type, resultType)}, {Literal(column.ConversionId)})], " +
            $"[new {Orm}ResultMember({Literal(member.Name)}, 0, 1, {Orm}ResultMemberKind.Scalar, {Descriptor(member.LogicalType, resultType)})])";
        string parameters = string.Join(", ", template.Parameters.Select(p => FormattableString.Invariant(
            $"new {Orm}ParameterOccurrence(new {Orm}SlotId({p.Slot.Value}L), {p.ElementIndex}, {p.Ordinal}, {Literal(p.Name)}, {Descriptor(p.Type, "int")}) {{ Constraint = {Orm}ParameterValueConstraint.{p.Constraint} }}")));
        string rules = string.Join(", ", template.AppliedRuleIds.Select(Literal));
        return $"{Orm}SqlTemplates.FromCompiled<{resultType}>(new {Orm}TemplateId({Literal(id)}), {Literal(template.Sql)}, " +
            $"{profileField}, [{parameters}], [], {shape}, \"0.4.0\", [{rules}])";
    }
}
