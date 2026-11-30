using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;

namespace Korda.Orm.Schema;

internal static class SchemaNormalizer
{
    internal static SchemaReadResult Result(SchemaSnapshot snapshot, UnresolvedTypePolicy policy)
    {
        var diagnostics = SchemaSnapshotValidator.Validate(snapshot, policy);
        if (diagnostics.Any(d => d.Severity == SchemaDiagnosticSeverity.Error)) return new(null, diagnostics);
        var profile = snapshot.Profile with
        {
            Settings = snapshot.Profile.Settings.OrderBy(x => x.Name, StringComparer.Ordinal).ToImmutableArray()
        };
        var relations = snapshot.Relations.OrderBy(r => r.Id.Value, StringComparer.Ordinal).Select(r => r with
        {
            Columns = r.Columns.OrderBy(c => c.Ordinal).ToImmutableArray(),
            Keys = r.Keys.OrderBy(k => k.Id.Value, StringComparer.Ordinal).ToImmutableArray(),
            ForeignKeys = r.ForeignKeys.OrderBy(k => k.Id.Value, StringComparer.Ordinal).ToImmutableArray()
        }).ToImmutableArray();
        return new(snapshot with
        {
            Profile = profile, Relations = relations,
            Types = snapshot.Types.OrderBy(t => t.Id.Value, StringComparer.Ordinal).ToImmutableArray(),
            Overrides = snapshot.Overrides.OrderBy(o => o.Target.Value, StringComparer.Ordinal).ToImmutableArray()
        }, diagnostics);
    }
}

/// <summary>Selects relations and transitive physical types before resolving authoritative overrides.</summary>
public static class SchemaSnapshotTransform
{
    /// <summary>Filters one coherent input and preserves the metadata of excluded foreign-key targets.</summary>
    public static SchemaReadResult Apply(SchemaSnapshot snapshot, ImmutableArray<SchemaNameFilter> includes,
        ImmutableArray<SchemaNameFilter> excludes, ImmutableArray<SchemaOverride> overrides, UnresolvedTypePolicy unresolvedTypes)
    {
        var input = SchemaSnapshotValidator.Validate(snapshot);
        if (input.Any(d => d.Severity == SchemaDiagnosticSeverity.Error)) return new(null, input);
        if (includes.IsDefault || excludes.IsDefault || overrides.IsDefault)
            return Invalid("Uninitialized filter or override list.");
        if (includes.Concat(excludes).Any(f => f is null || f.NamePattern is null ||
            !ValidPattern(f.CatalogPattern) || !ValidPattern(f.SchemaPattern) || !ValidPattern(f.NamePattern)))
            return Invalid("Invalid qualified filter pattern.");

        var selected = snapshot.Relations.Where(r =>
            (includes.Length == 0 || includes.Any(f => Matches(f, r.Name))) && !excludes.Any(f => Matches(f, r.Name)))
            .ToImmutableArray();
        var ids = new HashSet<SchemaId>(selected.Select(r => r.Id));
        var kept = selected.Select(r => r with
        {
            ForeignKeys = r.ForeignKeys.Select(fk => fk with { ExternalTarget = !ids.Contains(fk.TargetRelationId) }).ToImmutableArray()
        }).ToImmutableArray();
        var types = snapshot.Types.ToDictionary(t => t.Id);
        var needed = new HashSet<SchemaId>();
        var pending = new Stack<SchemaId>(kept.SelectMany(r => r.Columns.Select(c => c.TypeId)
            .Concat(r.ForeignKeys.SelectMany(f => f.TargetColumns.Select(c => c.TypeId)))));
        while (pending.Count != 0)
        {
            var id = pending.Pop();
            if (!needed.Add(id)) continue;
            var type = types[id];
            if ((type.BaseTypeId ?? type.ElementTypeId ?? type.RangeSubtypeId) is { } next) pending.Push(next);
        }
        return SchemaNormalizer.Result(snapshot with
        {
            Relations = kept, Types = snapshot.Types.Where(t => needed.Contains(t.Id)).ToImmutableArray(), Overrides = overrides
        }, unresolvedTypes);
    }

    private static SchemaReadResult Invalid(string message) => new(null, ImmutableArray.Create(
        new SchemaDiagnostic("ORMSCHEMA006", SchemaDiagnosticSeverity.Error, message, "")));

    private static bool ValidPattern(string? pattern)
    {
        if (pattern is null) return true;
        try { SchemaIdentity.Utf8.GetByteCount(pattern); }
        catch (EncoderFallbackException) { return false; }
        for (int i = 0; i < pattern.Length; i++)
            if (pattern[i] == '\\' && (++i >= pattern.Length || pattern[i] is not ('*' or '\\'))) return false;
        return true;
    }

    private static bool Matches(SchemaNameFilter filter, SchemaQualifiedName name) =>
        Match(name.Catalog, filter.CatalogPattern) && Match(name.Schema, filter.SchemaPattern) && Match(name.Name, filter.NamePattern);

    private static bool Match(string? input, string? pattern)
    {
        if (input == null || pattern == null) return input == pattern;
        int i = 0, p = 0, star = -1, retry = 0;
        while (i < input.Length)
        {
            if (p < pattern.Length && pattern[p] == '*') { star = ++p; retry = i; continue; }
            if (p < pattern.Length)
            {
                int literal = pattern[p] == '\\' ? p + 1 : p;
                int width = char.IsSurrogatePair(pattern, literal) ? 2 : 1;
                if (i + width <= input.Length && string.CompareOrdinal(input, i, pattern, literal, width) == 0)
                { i += width; p = literal + width; continue; }
            }
            if (star < 0 || retry == input.Length) return false;
            retry += char.IsSurrogatePair(input, retry) ? 2 : 1;
            i = retry;
            p = star;
        }
        while (p < pattern.Length && pattern[p] == '*') p++;
        return p == pattern.Length;
    }
}
