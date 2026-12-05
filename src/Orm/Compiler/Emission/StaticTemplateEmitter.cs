using System.Globalization;
using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.Compiler.Emission;

internal static partial class StaticTemplateEmitter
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

    internal static string DeclarationReference(PostgresDeclarationRecipe declaration)
    {
        if (declaration.DriverRange is { } range)
        {
            var element = range.ElementMember;
            var value = declaration.ValueType;
            var qualified = declaration.RangeName!;
            return $"{Orm}Sql.PostgresRange({Orm}Sql.Name({Literal(qualified.Segments[0])}, {Literal(qualified.Segments[1])}), {Orm}SqlTypes.{element}, " +
                $"{Literal(declaration.CodecId)}, static ({value.Keyword} input) => input, {Orm}SqlNullability.{value.Descriptor.Nullability})";
        }
        var name = declaration.DomainName ?? declaration.EnumName ?? declaration.ExtensionName ?? declaration.NetworkName;
        if (name is null) return Orm + "AdvancedTypeCatalog." + declaration.Member;
        var type = declaration.ValueType;
        var descriptor = type.Descriptor;
        string carrier = type.Keyword;
        if (descriptor.Nullability == SqlNullability.Nullable && (descriptor.ClrIdentity == SqlTypes.Text.Descriptor.ClrIdentity ||
            descriptor.ClrIdentity == SqlTypes.Binary.Descriptor.ClrIdentity || declaration.ExtensionName is not null || declaration.IsReferenceDomain)) carrier += "?";
        string family = declaration.ExtensionName is not null || declaration.NetworkName is not null ? declaration.Member : declaration.DomainName is not null ? "Domain" : "Enum";
        string identifier = $"{Orm}Sql.Name({Literal(name.Segments[0])}, {Literal(name.Segments[1])})";
        return $"{Orm}Sql.PostgresType<{carrier}>({Orm}PostgresTypeFamily.{family}, {identifier}, {Literal(declaration.CodecId)}, " +
            $"static value => value, {Orm}SqlNullability.{descriptor.Nullability}, {WriteFacets(descriptor.Facets)})";
    }

    private static readonly Dictionary<ClrTypeIdentity, string> NullableColumnTypes = new()
    {
        [SqlTypes.NullableInt32.Descriptor.ClrIdentity] = "int?",
        [SqlTypes.NullableInt64.Descriptor.ClrIdentity] = "long?",
        [SqlTypes.NullableBoolean.Descriptor.ClrIdentity] = "bool?",
        [SqlTypes.NullableFloat64.Descriptor.ClrIdentity] = "double?",
        [SqlTypes.NullableDecimal.Descriptor.ClrIdentity] = "decimal?"
    };

    private static string RuntimeType(SqlTypeDescriptor descriptor) =>
        NullableColumnTypes.TryGetValue(descriptor.ClrIdentity, out var name) ? name : PostgresDriverRange.Keyword(descriptor) ?? ArrayCaptureCarrier.ResultKeyword(descriptor) ?? ScalarValueType.Of(descriptor).Keyword;

    internal static string FieldType(SqlTypeDescriptor descriptor) =>
        descriptor.ClrIdentity == SqlTypes.Text.Descriptor.ClrIdentity && descriptor.Nullability == SqlNullability.Nullable
            ? "string?" : descriptor.Id.Value == "xml" && descriptor.Nullability == SqlNullability.Nullable
                ? RuntimeType(descriptor) + "?" : RuntimeType(descriptor);

    internal static string Descriptor(SqlTypeDescriptor descriptor, string? type, PostgresDeclarationRecipe? portable = null)
    {
        string expected = portable?.ValueType.Descriptor == descriptor ? portable.ValueType.Keyword : RuntimeType(descriptor);
        if (type is not null && expected != type)
            throw RewriteVerifier.Invalid("The scalar template requires a different CLR carrier.");
        return WriteDescriptor(descriptor, expected);
    }

    private static string WriteDescriptor(SqlTypeDescriptor descriptor, string type) =>
        $"new {Orm}SqlTypeDescriptor(new {Orm}SqlTypeId({Literal(descriptor.Id.Value)}), typeof({type}), " +
        $"{Orm}SqlNullability.{descriptor.Nullability}, {WriteFacets(descriptor.Facets)})";

    private static string WriteFacets(TypeFacets facets)
    {
        string element = facets.ElementType is { } elementType ? $"new {Orm}SqlTypeId({Literal(elementType.Value)})" : "null";
        return $"new {Orm}TypeFacets({Number(facets.Length)}, {Number(facets.Precision)}, " +
            $"{Number(facets.Scale)}, {element}, {Literal(facets.Domain)})";
    }

    private static string Parameters(RenderedPlan template, PostgresDeclarationRecipe? portable = null) =>
        string.Join(", ", template.Parameters.Select(p =>
        {
            string member = string.Empty;
            if (p.JsonTemporalMember is { } selected)
            {
                List<string> options = [];
                if (selected.PathSlot is { } pathSlot)
                    options.Add(FormattableString.Invariant($"PathSlot = new {Orm}SlotId({pathSlot.Value}L)"));
                if (selected.LiteralPath is { } literalPath) options.Add($"LiteralPath = {Literal(literalPath)}");
                if (selected.UnwrappedQuery) options.Add("UnwrappedQuery = true");
                string initializer = options.Count == 0 ? "" : " { " + string.Join(", ", options) + " }";
                member = $", JsonTemporalMember = new {Orm}JsonTemporalMemberConstraint({Literal(selected.Name)}, {Descriptor(selected.ResultType, null, portable)}, {(selected.IsQuery ? "true" : "false")}){initializer}";
            }
            return FormattableString.Invariant(
                $"new {Orm}ParameterOccurrence(new {Orm}SlotId({p.Slot.Value}L), {p.ElementIndex}, {p.Ordinal}, {Literal(p.Name)}, {Descriptor(p.Type, null, portable)}) {{ Constraint = {Orm}ParameterValueConstraint.{p.Constraint}{member} }}");
        }));

    internal static string Command(RenderedPlan template, string profileField)
    {
        if (template.Result is not null || !template.ListParameters.IsEmpty)
            throw RewriteVerifier.Invalid("The static command layout requires a scalar-parameter nonquery.");
        string rules = string.Join(", ", template.AppliedRuleIds.Select(Literal));
        string zeroRowsets = template.RequiresZeroRowsets ? "true" : "false";
        return $"{Orm}SqlTemplates.FromCompiledCommand(new {Orm}TemplateId({Literal(template.TemplateId.Value)}), {Literal(template.Sql)}, " +
            $"{profileField}, [{Parameters(template)}], [], \"0.4.0\", {Orm}StatementSessionRequirement.{template.SessionRequirement}, [{rules}], {zeroRowsets})";
    }

    internal static string Flat(RenderedPlan template, string profileField, string resultType, string? singleColumnType,
        PostgresDeclarationRecipe? portable = null, PostgresDeclarationRecipe? projected = null)
    {
        if (template.Result is not { } result || result.Columns.IsEmpty || result.Columns.Length != result.Members.Length ||
            singleColumnType is not null && result.Columns.Length != 1 ||
            template.TemplateId.Value is not { Length: 64 } id || id.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
            throw RewriteVerifier.Invalid("Inconsistent flat template metadata.");

        if (singleColumnType?.EndsWith('?') == true && (portable?.IsReferenceDomain == true || result.Columns[0].Type.RuntimeClrType is { IsValueType: false }))
            singleColumnType = singleColumnType[..^1];
        if (portable is not null && (!portable.UsesPortableCarrier || result.Columns is not [var only] ||
            only.Type != portable.ValueType.Descriptor || only.ConversionId != portable.CodecId || singleColumnType != portable.ValueType.Keyword ||
            template.Parameters.Any(p => p.Type != portable.ValueType.Descriptor))) throw RewriteVerifier.Invalid("Invalid declared PostgreSQL scalar projection.");
        if (projected is not null && (portable is not null || projected.EnumName is null ||
            result.Columns is not [var output] || output.Type != projected.ValueType.Descriptor ||
            output.ConversionId is not null || singleColumnType != projected.ValueType.Keyword))
            throw RewriteVerifier.Invalid("Invalid declared PostgreSQL SQL/JSON result.");
        var columns = new List<string>();
        var members = new List<string>();
        for (int i = 0; i < result.Columns.Length; i++)
        {
            var column = result.Columns[i];
            var member = result.Members[i];
            if (member.Kind != ResultMemberKind.Scalar || member.Nested is not null || member.FirstOrdinal != i ||
                member.Width != 1 || column.Ordinal != i)
                throw RewriteVerifier.Invalid("The SQL result does not have contiguous scalar columns.");
            var type = singleColumnType ?? RuntimeType(column.Type);
            columns.Add($"new {Orm}ResultColumn({i}, {Literal(column.Alias)}, {Descriptor(column.Type, type, projected ?? portable)}, {Literal(column.ConversionId)})");
            members.Add($"new {Orm}ResultMember({Literal(member.Name)}, {i}, 1, {Orm}ResultMemberKind.Scalar, {Descriptor(member.LogicalType, type, projected ?? portable)})");
        }
        string shape = $"new {Orm}ResultShape([{string.Join(", ", columns)}], [{string.Join(", ", members)}])";
        return QueryTemplate(template, profileField, resultType, shape, portable);
    }

    private static string QueryTemplate(RenderedPlan template, string profileField, string resultType, string shape, PostgresDeclarationRecipe? portable = null)
    {
        string rules = string.Join(", ", template.AppliedRuleIds.Select(Literal));
        string lists = string.Join(", ", template.ListParameters.Select(s => FormattableString.Invariant(
            $"new {Orm}ListParameterShape(new {Orm}SlotId({s.Slot.Value}L), {Descriptor(s.ElementType, null, portable)}, {s.Count})")));
        return $"{Orm}SqlTemplates.FromCompiled<{resultType}>(new {Orm}TemplateId({Literal(template.TemplateId.Value)}), {Literal(template.Sql)}, " +
            $"{profileField}, [{Parameters(template, portable)}], [{lists}], {shape}, \"0.4.0\", [{rules}])";
    }
}
