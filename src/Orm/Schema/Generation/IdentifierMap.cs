using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Korda.Orm.Schema;

/// <summary>Allocates deterministic C# symbols within their generated declaration scopes.</summary>
public static class SchemaIdentifierMap
{
    private static readonly HashSet<string> Keywords = new((
        "abstract as base bool break byte case catch char checked class const continue decimal default " +
        "delegate do double else enum event explicit extern false finally fixed float for foreach goto if " +
        "implicit in int interface internal is lock long namespace new null object operator out override " +
        "params private protected public readonly ref return sbyte sealed short sizeof stackalloc static " +
        "string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void " +
        "volatile while __arglist __makeref __reftype __refvalue").Split(' '), StringComparer.Ordinal);
    private static readonly string[] ReservedColumns = ("Table As Metadata Clone EqualityContract PrintMembers " +
        "Deconstruct ToString GetHashCode Equals GetType MemberwiseClone Finalize").Split(' ');

    /// <summary>Maps the original relation, type, enum-label and column identities to C# identifiers.</summary>
    public static IReadOnlyDictionary<SchemaId, string> Create(SchemaSnapshot snapshot)
    {
        var diagnostics = SchemaSnapshotValidator.Validate(snapshot);
        if (diagnostics.Any(d => d.Severity == SchemaDiagnosticSeverity.Error))
            throw new SchemaValidationException(diagnostics);
        return Allocate(snapshot);
    }

    internal static ImmutableDictionary<SchemaId, string> Allocate(SchemaSnapshot snapshot)
    {
        var overrides = snapshot.Overrides.ToDictionary(o => o.Target, o => o.ClrName);
        var map = ImmutableDictionary.CreateBuilder<SchemaId, string>();
        Claim Make(SchemaId id, string name, string? clrName = null)
        {
            if (overrides.TryGetValue(id, out var replacement) && replacement != null) clrName = replacement;
            return new(id, clrName ?? Escape(name), clrName != null);
        }

        Group(snapshot.Relations.Select(r => Make(r.Id, r.Name.Name)), ReservedColumns.Concat(new[] { "Tables" }), map);
        Group(snapshot.Types.Select(t => Make(t.Id, t.StoreName.Name)), Array.Empty<string>(), map);
        foreach (var relation in snapshot.Relations)
            Group(relation.Columns.Select(c => Make(c.Id, c.Name, c.ClrName)),
                ReservedColumns.Concat(new[] { Symbol(map[relation.Id]) }), map);
        foreach (var type in snapshot.Types)
            Group(type.EnumLabels.Select(label => Make(SchemaIdentity.EnumLabel(type.Id, label), label)),
                new[] { "value__", Symbol(map[type.Id]) }, map);
        return map.ToImmutable();
    }

    private sealed record Claim(SchemaId Id, string Name, bool Explicit);

    private static void Group(IEnumerable<Claim> claims, IEnumerable<string> reserved,
        ImmutableDictionary<SchemaId, string>.Builder output)
    {
        var taken = new HashSet<string>(reserved, StringComparer.Ordinal);
        var renamed = new List<Claim>();
        foreach (var group in claims.GroupBy(c => Symbol(c.Name), StringComparer.Ordinal))
        {
            var first = group.First();
            if (group.Count() == 1 && taken.Add(group.Key)) output.Add(first.Id, first.Name);
            else
            {
                foreach (var claim in group)
                {
                    if (claim.Explicit) throw Conflict(claim.Id);
                    renamed.Add(claim);
                }
            }
        }
        var hashed = renamed.Select(c => (Claim: c, Hash: SchemaSnapshotCodec.Digest(SchemaIdentity.Utf8.GetBytes(c.Id.Value))))
            .GroupBy(x => Symbol(x.Claim.Name) + "__" + x.Hash.Substring(0, 12), StringComparer.Ordinal).ToArray();
        var full = new List<(Claim Claim, string Hash)>();
        foreach (var group in hashed)
        {
            var first = group.First();
            if (group.Count() == 1 && taken.Add(group.Key)) output.Add(first.Claim.Id, first.Claim.Name + "__" + first.Hash.Substring(0, 12));
            else full.AddRange(group);
        }
        foreach (var entry in full)
        {
            string name = entry.Claim.Name + "__" + entry.Hash;
            if (!taken.Add(Symbol(name))) throw Conflict(entry.Claim.Id);
            output.Add(entry.Claim.Id, name);
        }
    }

    private static SchemaValidationException Conflict(SchemaId id) => new(ImmutableArray.Create(
        new SchemaDiagnostic("ORMSCHEMA006", SchemaDiagnosticSeverity.Error, "Conflicting generated name.", "/overrides", id)));

    internal static string Escape(string name)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < name.Length;)
        {
            int width = char.IsSurrogatePair(name, i) ? 2 : 1;
            var category = CharUnicodeInfo.GetUnicodeCategory(name, i);
            // The supported C# compiler rejects supplementary letters in identifiers.
            if (width == 1 && Part(name[i], category))
            {
                if (i == 0 && !Start(name[i], category)) builder.Append('_');
                builder.Append(name, i, width);
            }
            else builder.Append("_u").Append(char.ConvertToUtf32(name, i).ToString(width == 1 ? "X4" : "X6", CultureInfo.InvariantCulture)).Append('_');
            i += width;
        }
        var result = builder.Length == 0 ? "_" : builder.ToString();
        return Keywords.Contains(result) ? "@" + result : result;
    }

    internal static bool Valid(string value)
    {
        int i = value.StartsWith("@", StringComparison.Ordinal) ? 1 : 0;
        if (i == value.Length || (i == 0 && Keywords.Contains(value))) return false;
        if (!Start(value[i], CharUnicodeInfo.GetUnicodeCategory(value, i))) return false;
        for (; i < value.Length; i += char.IsSurrogatePair(value, i) ? 2 : 1)
            if (char.IsSurrogate(value[i]) || !Part(value[i], CharUnicodeInfo.GetUnicodeCategory(value, i))) return false;
        return true;
    }

    // C# ignores the verbatim marker and formatting characters when comparing identifiers.
    private static string Symbol(string name)
    {
        var result = new StringBuilder();
        for (int i = name.StartsWith("@", StringComparison.Ordinal) ? 1 : 0; i < name.Length;)
        {
            int width = char.IsSurrogatePair(name, i) ? 2 : 1;
            if (CharUnicodeInfo.GetUnicodeCategory(name, i) != UnicodeCategory.Format) result.Append(name, i, width);
            i += width;
        }
        return result.ToString();
    }

    private static bool Start(char c, UnicodeCategory category) => c == '_' || category is
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or
        UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.LetterNumber;
    private static bool Part(char c, UnicodeCategory category) => Start(c, category) || category is
        UnicodeCategory.DecimalDigitNumber or UnicodeCategory.ConnectorPunctuation or UnicodeCategory.NonSpacingMark or
        UnicodeCategory.SpacingCombiningMark or UnicodeCategory.Format;
}
