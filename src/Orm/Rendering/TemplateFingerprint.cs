using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace Korda.Orm;

// The v2 envelope carries portable SQL and CLR metadata, never runtime Type, process-local
// identity counters or bound values. BinaryWriter writes fixed-width integers little-endian.
internal sealed class TemplateFingerprint(BinaryWriter output)
{
    private readonly Dictionary<SlotId, int> slots = [];
    private readonly Dictionary<NestedShapeDescriptor, byte[]> nestedHashes = new(ReferenceEqualityComparer.Instance);
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static TemplateId Declared(string sql, SqlProfile profile, TemplateLayout layout, ResultShape? result)
    {
        if (result is not null) ValidateResult(result);
        using var bytes = new MemoryStream();
        using var output = new BinaryWriter(bytes, Utf8, leaveOpen: true);
        var shape = new TemplateFingerprint(output);
        shape.Text("declared-sql-v2");
        shape.Text(sql);
        shape.Profile(profile);
        shape.Layout(layout);
        output.Write(result is not null);
        if (result is not null) shape.Result(result.Columns, result.Members);
        return new(Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length)))));
    }

    private void Text(string text)
    {
        var bytes = Utf8.GetBytes(text);
        output.Write((uint)bytes.Length);
        output.Write(bytes);
    }

    private void Optional(string? text)
    {
        output.Write(text is not null);
        if (text is not null) Text(text);
    }

    private void Optional(int? number)
    {
        output.Write(number.HasValue);
        if (number is { } value) output.Write(value);
    }

    private void Type(SqlTypeDescriptor type)
    {
        Text(type.Id.Value);
        Text(type.ClrIdentity.CanonicalName);
        output.Write((int)type.Nullability);
        Optional(type.Facets.Length);
        Optional(type.Facets.Precision);
        Optional(type.Facets.Scale);
        Optional(type.Facets.ElementType?.Value);
        Optional(type.Facets.Domain);
    }

    private void Profile(SqlProfile profile)
    {
        output.Write((int)profile.Family);
        Version(profile.MinimumVersion);
        Version(profile.MaximumExclusive);
        output.Write((int)profile.Placeholders);
        output.Write(profile.Settings.Count);
        foreach (var (name, value) in profile.Settings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            Text(name);
            Text(value);
        }
    }

    private void Version(Version version)
    {
        output.Write(version.Major);
        output.Write(version.Minor);
        output.Write(version.Build);
        output.Write(version.Revision);
    }

    private int Slot(SlotId slot)
    {
        if (!slots.TryGetValue(slot, out var ordinal))
            slots.Add(slot, ordinal = slots.Count);
        return ordinal;
    }

    private void Layout(TemplateLayout layout)
    {
        output.Write(layout.Parameters.Length);
        foreach (var occurrence in layout.Parameters)
        {
            output.Write(Slot(occurrence.Slot));
            output.Write(occurrence.ElementIndex);
            output.Write(occurrence.Ordinal);
            Text(occurrence.Name);
            Type(occurrence.Type);
            output.Write((int)occurrence.Constraint);
        }
        output.Write(layout.ListParameters.Length);
        foreach (var list in layout.ListParameters)
        {
            output.Write(Slot(list.Slot));
            Type(list.ElementType);
            output.Write(list.Count);
        }
    }

    private void Result(ImmutableArray<ResultColumn> columns, ImmutableArray<ResultMember> members)
    {
        output.Write(columns.Length);
        foreach (var column in columns)
        {
            output.Write(column.Ordinal);
            Text(column.Alias);
            Type(column.Type);
            Optional(column.ConversionId);
        }
        output.Write(members.Length);
        foreach (var member in members)
        {
            Text(member.Name);
            output.Write(member.FirstOrdinal);
            output.Write(member.Width);
            output.Write((int)member.Kind);
            Type(member.LogicalType);
            Nested(member.Nested);
        }
    }

    private void Nested(NestedShapeDescriptor? nested)
    {
        output.Write(nested is not null);
        if (nested is null) return;
        if (!nestedHashes.TryGetValue(nested, out var digest))
        {
            // Row and JSON layouts can reference the very same child. Hashing a complete
            // child once keeps work linear in distinct descriptors and independent of sharing.
            using var bytes = new MemoryStream();
            using var childOutput = new BinaryWriter(bytes, Utf8, leaveOpen: true);
            var child = new TemplateFingerprint(childOutput, nestedHashes);
            child.Text(nested.Id);
            child.Text(nested.MappingId);
            childOutput.Write((int)nested.Presence);
            childOutput.Write(nested.Budget.MaxBytes);
            childOutput.Write(nested.Budget.MaxItems);
            childOutput.Write(nested.Budget.MaxDepth);
            child.Result(nested.RowColumns, nested.RowMembers);
            childOutput.Write(nested.JsonMembers.Length);
            foreach (var cell in nested.JsonMembers)
            {
                childOutput.Write(cell.CellIndex);
                child.Text(cell.Name);
                childOutput.Write((int)cell.Kind);
                child.Type(cell.LogicalType);
                child.Optional(cell.ConversionId);
                child.Nested(cell.Nested);
            }
            digest = SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length)));
            nestedHashes.Add(nested, digest);
        }
        output.Write(digest);
    }

    private TemplateFingerprint(BinaryWriter output, Dictionary<NestedShapeDescriptor, byte[]> known) : this(output) =>
        nestedHashes = known;

    internal static void ValidateResult(ResultShape result)
    {
        var visited = new HashSet<NestedShapeDescriptor>(ReferenceEqualityComparer.Instance);
        foreach (var member in result.Members) Validate(member.Kind, member.Nested, member.Width);

        void Validate(ResultMemberKind kind, NestedShapeDescriptor? nested, int? width)
        {
            if (!Enum.IsDefined(kind) || (kind == ResultMemberKind.Scalar) != (nested is null))
                throw Diagnostics.Conflict();
            if (nested is null) return;
            if ((kind is ResultMemberKind.RequiredRow or ResultMemberKind.OptionalRow && width.HasValue &&
                    nested.RowColumns.Length != width) ||
                (kind == ResultMemberKind.RequiredRow && nested.Presence != NestedPresencePolicy.Required) ||
                (kind == ResultMemberKind.OptionalRow && nested.Presence == NestedPresencePolicy.Required))
                throw Diagnostics.Conflict();
            if (!visited.Add(nested)) return;
            var end = nested.RowMembers.IsEmpty ? (nested.Presence == NestedPresencePolicy.Required ? 0 : 1)
                : (long)nested.RowMembers[^1].FirstOrdinal + nested.RowMembers[^1].Width;
            if (end != nested.RowColumns.Length || nested.Budget is null || string.IsNullOrWhiteSpace(nested.Id) ||
                string.IsNullOrWhiteSpace(nested.MappingId))
                throw Diagnostics.Conflict();
            foreach (var member in nested.RowMembers) Validate(member.Kind, member.Nested, member.Width);
            foreach (var cell in nested.JsonMembers)
            {
                if (string.IsNullOrEmpty(cell.Name) || cell.LogicalType is null) throw Diagnostics.Conflict();
                Validate(cell.Kind, cell.Nested, null);
            }
        }
    }
}
