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

    internal static string Profile(SqlProfile profile, bool providerOwned)
    {
        var settings = new StringBuilder("global::System.Collections.Immutable.ImmutableDictionary<string,string>.Empty");
        foreach (var (name, value) in profile.Settings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            settings.Append($".Add({Literal(name)}, {Literal(value)})");
        string minimum = $"new global::System.Version({Literal(profile.MinimumVersion.ToString())})";
        string maximum = $"new global::System.Version({Literal(profile.MaximumExclusive.ToString())})";
        string style = $"{Orm}PlaceholderStyle.{profile.Placeholders}";
        if (!providerOwned) return $"new({Orm}DatabaseFamily.{profile.Family}, {minimum}, {maximum}, {style}, {settings})";

        // All profiles of a provider use the same immutable rules. Copy the full settings and
        // version interval validated by the host onto a factory instance carrying those rules.
        string factoryArgument = "";
        if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            factoryArgument = profile.Settings.GetValueOrDefault("lower_case_table_names") is "0" or "1" or "2"
                ? profile.Settings["lower_case_table_names"] : throw RewriteVerifier.Invalid("Invalid provider casing setting.");
        return $"{Orm}{profile.Family}Profile.Create({factoryArgument}) with {{ MinimumVersion = {minimum}, " +
            $"MaximumExclusive = {maximum}, Placeholders = {style}, Settings = {settings} }}";
    }

    private static string Descriptor(SqlTypeDescriptor descriptor, string type)
    {
        if (ScalarValueType.Of(descriptor).Keyword != type)
            throw RewriteVerifier.Invalid("The scalar template requires a different CLR carrier.");
        var facets = descriptor.Facets;
        string element = facets.ElementType is { } elementType ? $"new {Orm}SqlTypeId({Literal(elementType.Value)})" : "null";
        return $"new {Orm}SqlTypeDescriptor(new {Orm}SqlTypeId({Literal(descriptor.Id.Value)}), typeof({type}), " +
            $"{Orm}SqlNullability.{descriptor.Nullability}, new {Orm}TypeFacets({Number(facets.Length)}, {Number(facets.Precision)}, " +
            $"{Number(facets.Scale)}, {element}, {Literal(facets.Domain)}))";
    }

    private static string Parameters(RenderedPlan template) => string.Join(", ", template.Parameters.Select(p => FormattableString.Invariant(
            $"new {Orm}ParameterOccurrence(new {Orm}SlotId({p.Slot.Value}L), {p.ElementIndex}, {p.Ordinal}, {Literal(p.Name)}, {Descriptor(p.Type, ScalarValueType.Of(p.Type).Keyword)}) {{ Constraint = {Orm}ParameterValueConstraint.{p.Constraint} }}")));

    internal static string Command(RenderedPlan template, string profileField)
    {
        if (template.Result is not null || !template.ListParameters.IsEmpty)
            throw RewriteVerifier.Invalid("The static command layout requires a scalar-parameter nonquery.");
        string rules = string.Join(", ", template.AppliedRuleIds.Select(Literal));
        string zeroRowsets = template.RequiresZeroRowsets ? "true" : "false";
        return $"{Orm}SqlTemplates.FromCompiledCommand(new {Orm}TemplateId({Literal(template.TemplateId.Value)}), {Literal(template.Sql)}, " +
            $"{profileField}, [{Parameters(template)}], [], \"0.4.0\", {Orm}StatementSessionRequirement.{template.SessionRequirement}, [{rules}], {zeroRowsets})";
    }

    internal static string Scalar(RenderedPlan template, string profileField, string resultType)
    {
        if (template.Result is not { Columns: [var column], Members: [var member] } ||
            member.Kind != ResultMemberKind.Scalar || member.Nested is not null ||
            column.Ordinal != 0 || member.FirstOrdinal != 0 || member.Width != 1 ||
            !template.ListParameters.IsEmpty ||
            template.TemplateId.Value is not { Length: 64 } id || id.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
            throw RewriteVerifier.Invalid("Inconsistent scalar template metadata.");

        string shape = $"new {Orm}ResultShape([new {Orm}ResultColumn(0, {Literal(column.Alias)}, {Descriptor(column.Type, ScalarValueType.Of(column.Type).Keyword)}, {Literal(column.ConversionId)})], " +
            $"[new {Orm}ResultMember({Literal(member.Name)}, 0, 1, {Orm}ResultMemberKind.Scalar, {Descriptor(member.LogicalType, ScalarValueType.Of(member.LogicalType).Keyword)})])";
        string rules = string.Join(", ", template.AppliedRuleIds.Select(Literal));
        return $"{Orm}SqlTemplates.FromCompiled<{resultType}>(new {Orm}TemplateId({Literal(id)}), {Literal(template.Sql)}, " +
            $"{profileField}, [{Parameters(template)}], [], {shape}, \"0.4.0\", [{rules}])";
    }
}
