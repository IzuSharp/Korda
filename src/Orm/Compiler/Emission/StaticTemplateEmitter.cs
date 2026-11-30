using System.Globalization;
using System.Text;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.Compiler.Emission;

internal static class StaticTemplateEmitter
{
    internal static string Literal(string? value) => value is null ? "null" : SymbolDisplay.FormatLiteral(value, quote: true);
    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "null";

    internal static string Profile(SqlProfile profile)
    {
        var settings = new StringBuilder("global::System.Collections.Immutable.ImmutableDictionary<string,string>.Empty");
        foreach (var (name, value) in profile.Settings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            settings.Append($".Add({Literal(name)}, {Literal(value)})");
        return $"new(DatabaseFamily.{profile.Family}, new global::System.Version({Literal(profile.MinimumVersion.ToString())}), " +
            $"new global::System.Version({Literal(profile.MaximumExclusive.ToString())}), PlaceholderStyle.{profile.Placeholders}, {settings})";
    }

    internal static string ScalarInt32(RenderedPlan template, string profileField)
    {
        if (template.Result is not { Columns: [var column], Members: [var member] } ||
            member.Kind != ResultMemberKind.Scalar || member.Nested is not null ||
            column.Ordinal != 0 || member.FirstOrdinal != 0 || member.Width != 1 ||
            !template.Parameters.IsEmpty || !template.ListParameters.IsEmpty ||
            template.TemplateId.Value.Length != 64 || template.TemplateId.Value.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
            throw new InvalidOperationException("ORMPC017: Inconsistent scalar template metadata.");
        string Descriptor(SqlTypeDescriptor descriptor)
        {
            if (descriptor.ClrIdentity != ClrTypeIdentity.FromRuntime(typeof(int)))
                throw new InvalidOperationException("ORMPC017: The scalar template requires a different CLR carrier.");
            var facets = descriptor.Facets;
            string element = facets.ElementType is { } type ? $"new SqlTypeId({Literal(type.Value)})" : "null";
            return $"new SqlTypeDescriptor(new SqlTypeId({Literal(descriptor.Id.Value)}), typeof(int), " +
                $"SqlNullability.{descriptor.Nullability}, new TypeFacets({Number(facets.Length)}, {Number(facets.Precision)}, " +
                $"{Number(facets.Scale)}, {element}, {Literal(facets.Domain)}))";
        }

        string shape = $"new ResultShape([new ResultColumn(0, {Literal(column.Alias)}, {Descriptor(column.Type)}, {Literal(column.ConversionId)})], " +
            $"[new ResultMember({Literal(member.Name)}, 0, 1, ResultMemberKind.Scalar, {Descriptor(member.LogicalType)})])";
        return $"SqlTemplates.FromCompiled<int>(new TemplateId({Literal(template.TemplateId.Value)}), {Literal(template.Sql)}, " +
            $"{profileField}, [], [], {shape}, \"0.4.0\")";
    }
}
