using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;

namespace Korda.Orm.Schema;

/// <summary>Validates offline schema identity, references, type usage and generation inputs.</summary>
public static class SchemaSnapshotValidator
{
    /// <summary>Returns stable diagnostics without connecting to a database or loading a provider.</summary>
    public static ImmutableArray<SchemaDiagnostic> Validate(SchemaSnapshot snapshot,
        UnresolvedTypePolicy unresolvedTypes = UnresolvedTypePolicy.Record)
    {
        try { SchemaStructure.Check(snapshot, ""); }
        catch (WireError error)
        {
            return ImmutableArray.Create(new SchemaDiagnostic("ORMSCHEMA001", SchemaDiagnosticSeverity.Error,
                "Invalid schema field.", error.Pointer));
        }
        var check = new Validation(snapshot);
        return check.Run(unresolvedTypes);
    }

    private sealed class Validation(SchemaSnapshot snapshot)
    {
        private readonly List<SchemaDiagnostic> errors = new();
        private readonly Dictionary<SchemaId, SchemaType> types = new();
        private readonly Dictionary<SchemaId, SchemaRelation> relations = new();
        private readonly Dictionary<SchemaId, SchemaColumn> columns = new();
        private readonly Dictionary<SchemaId, SchemaKey> keys = new();
        private readonly Dictionary<SchemaId, SchemaOverride> overrides = new();
        private readonly HashSet<SchemaId> all = new();
        private readonly HashSet<SchemaId> columnOverrideTypes = new();
        private readonly HashSet<SchemaId> needsTypeBinding = new();
        private bool Sqlite => snapshot.Profile.Family == "Sqlite";

        private bool RequiresCodec(SchemaType type) => type.Kind == SchemaTypeKind.Unresolved ||
            type.Kind == SchemaTypeKind.Enum && snapshot.Profile.Family is ("MySql" or "MariaDb");

        internal ImmutableArray<SchemaDiagnostic> Run(UnresolvedTypePolicy policy)
        {
            Header();
            for (int i = 0; i < snapshot.Types.Length; i++)
            {
                var type = snapshot.Types[i];
                Register(types, type.Id, type, At("/types", i) + "/id");
            }
            var names = new HashSet<SchemaQualifiedName>();
            for (int i = 0; i < snapshot.Relations.Length; i++)
            {
                var relation = snapshot.Relations[i];
                string path = At("/relations", i);
                Register(relations, relation.Id, relation, path + "/id");
                if (!names.Add(relation.Name)) Error(3, path + "/name", relation.Id);
                for (int j = 0; j < relation.Columns.Length; j++)
                {
                    var column = relation.Columns[j];
                    Register(columns, column.Id, column, At(path + "/columns", j) + "/id");
                }
                for (int j = 0; j < relation.Keys.Length; j++)
                {
                    var key = relation.Keys[j];
                    Register(keys, key.Id, key, At(path + "/keys", j) + "/id");
                }
                for (int j = 0; j < relation.ForeignKeys.Length; j++)
                {
                    var fk = relation.ForeignKeys[j];
                    if (!all.Add(fk.Id)) Error(3, At(path + "/foreignKeys", j) + "/id", fk.Id);
                }
            }
            foreach (var entry in snapshot.Overrides)
            {
                if (overrides.ContainsKey(entry.Target)) Error(6, "/overrides", entry.Target);
                else overrides.Add(entry.Target, entry);
                if (!(types.ContainsKey(entry.Target) || columns.ContainsKey(entry.Target) || relations.ContainsKey(entry.Target)) ||
                    entry.ClrName is null && entry.TypeBinding is null ||
                    entry.ClrName is not null && !SchemaIdentifierMap.Valid(entry.ClrName) ||
                    entry.TypeBinding is not null && (relations.ContainsKey(entry.Target) || !BindingSyntax.Valid(entry.TypeBinding)))
                    Error(6, "/overrides", entry.Target);
            }
            // Determine outstanding uses once, including external FK columns and transitive type dependencies.
            foreach (var column in columns.Values)
            {
                if (overrides.TryGetValue(column.Id, out var entry) && entry.TypeBinding is { } binding)
                {
                    columnOverrideTypes.Add(column.TypeId);
                    if (binding.CodecId == null && types.TryGetValue(column.TypeId, out var type) && RequiresCodec(type))
                        Error(7, "/overrides", column.Id, policy == UnresolvedTypePolicy.Record ? SchemaDiagnosticSeverity.Warning : SchemaDiagnosticSeverity.Error);
                }
                else needsTypeBinding.Add(column.TypeId);
            }
            foreach (var type in types.Values)
                if (Dependency(type) is { } dependency) needsTypeBinding.Add(dependency);
            foreach (var relation in relations.Values)
                foreach (var fk in relation.ForeignKeys)
                    if (fk.ExternalTarget)
                        foreach (var column in fk.TargetColumns) needsTypeBinding.Add(column.TypeId);
            for (int i = 0; i < snapshot.Types.Length; i++) Type(snapshot.Types[i], At("/types", i), policy);
            Cycles();
            for (int i = 0; i < snapshot.Relations.Length; i++) Relation(snapshot.Relations[i], At("/relations", i));
            if (!errors.Any(d => d.Severity == SchemaDiagnosticSeverity.Error))
            {
                try { SchemaIdentifierMap.Allocate(snapshot); }
                catch (SchemaValidationException ex) { errors.AddRange(ex.Diagnostics); }
            }
            return errors.OrderBy(d => d.JsonPointer, StringComparer.Ordinal).ThenBy(d => d.Code, StringComparer.Ordinal)
                .ThenBy(d => d.ObjectId?.Value, StringComparer.Ordinal).ToImmutableArray();
        }

        private static string At(string path, int i) => path + "/" + i.ToString(CultureInfo.InvariantCulture);
        private void Header()
        {
            if (snapshot.FormatVersion != 1) Error(2, "/formatVersion");
            string? profileId = snapshot.Profile.Family switch
            {
                "PostgreSql" => "postgres-18", "Sqlite" => "sqlite-3.45",
                "MySql" => "mysql-8.4", "MariaDb" => "mariadb-11.8", _ => null
            };
            if (profileId == null || profileId != snapshot.Profile.Id || string.IsNullOrWhiteSpace(snapshot.Profile.ServerVersion))
                Error(2, "/profile");
            var settings = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < snapshot.Profile.Settings.Length; i++)
            {
                string setting = snapshot.Profile.Settings[i].Name;
                if (string.IsNullOrWhiteSpace(setting) || !settings.Add(setting)) Error(3, At("/profile/settings", i));
            }
            if (!snapshot.Generation.Namespace.Split('.').All(SchemaIdentifierMap.Valid) ||
                snapshot.Generation.GenerateMappings && !snapshot.Generation.GenerateRows) Error(6, "/generation");
        }

        private void Register<T>(Dictionary<SchemaId,T> map, SchemaId id, T value, string path)
        {
            if (!all.Add(id)) Error(3, path, id);
            else map.Add(id, value);
        }

        private void Type(SchemaType t, string path, UnresolvedTypePolicy policy)
        {
            if (t.StoreName.Name.Length == 0 || t.Id != SchemaIdentity.Type(t.StoreName)) Error(4, path + "/id", t.Id);
            if ((t.Kind == SchemaTypeKind.Domain) != t.BaseTypeId.HasValue ||
                (t.Kind == SchemaTypeKind.Array) != t.ElementTypeId.HasValue ||
                (t.Kind == SchemaTypeKind.Range) != t.RangeSubtypeId.HasValue ||
                (t.Kind != SchemaTypeKind.Enum && t.EnumLabels.Length != 0) ||
                t.EnumLabels.Distinct(StringComparer.Ordinal).Count() != t.EnumLabels.Length) Error(5, path, t.Id);
            if (Dependency(t) is { } item && !types.ContainsKey(item)) Error(4, path, t.Id);
            Facets(t.Facets, t.Dimensions, path, t.Id);
            if (t.Binding is not null && !BindingSyntax.Valid(t.Binding)) Error(6, path + "/binding", t.Id);
            if (RequiresCodec(t))
            {
                overrides.TryGetValue(t.Id, out var typeOverride);
                var effective = typeOverride?.TypeBinding ?? t.Binding;
                if (effective?.CodecId != null) return;
                // A column-specific codec resolves that use alone; transitive or external uses require a type binding.
                if (!columnOverrideTypes.Contains(t.Id) || needsTypeBinding.Contains(t.Id))
                    Error(7, path, t.Id, policy == UnresolvedTypePolicy.Record ? SchemaDiagnosticSeverity.Warning : SchemaDiagnosticSeverity.Error);
            }
        }

        private static SchemaId? Dependency(SchemaType type) => type.BaseTypeId ?? type.ElementTypeId ?? type.RangeSubtypeId;
        private void Cycles()
        {
            var complete = new HashSet<SchemaId>();
            foreach (var start in types.Keys)
            {
                if (complete.Contains(start)) continue;
                var visiting = new HashSet<SchemaId>();
                SchemaId? next = start;
                while (next is { } current && !complete.Contains(current) && types.TryGetValue(current, out var type))
                {
                    if (!visiting.Add(current)) { Error(5, "/types", current); break; }
                    next = Dependency(type);
                }
                complete.UnionWith(visiting);
            }
        }

        private void Facets(SchemaTypeFacets f, ImmutableArray<int?> dims, string path, SchemaId id)
        {
            if (f.Length < 0 || f.Precision < 0 || f.FractionalSeconds < 0 ||
                f.Collation?.Name == "" || dims.Any(n => n < 0)) Error(5, path + "/facets", id);
        }

        private void Relation(SchemaRelation relation, string path)
        {
            if (relation.Name.Name.Length == 0 || relation.Id != SchemaIdentity.Relation(relation.Kind, relation.Name))
                Error(4, path + "/id", relation.Id);
            if (!Sqlite && (relation.Options.WithoutRowId != null || relation.Options.Strict != null)) Error(5, path + "/options", relation.Id);
            var ordinals = new HashSet<int>();
            var own = new HashSet<SchemaId>();
            for (int i = 0; i < relation.Columns.Length; i++)
            {
                var c = relation.Columns[i];
                string field = At(path + "/columns", i);
                own.Add(c.Id);
                if (c.Ordinal < 0 || c.Ordinal >= relation.Columns.Length || !ordinals.Add(c.Ordinal)) Error(3, field + "/ordinal", c.Id);
                if (c.Name.Length == 0 || c.Id != SchemaIdentity.Column(relation.Id, c.Name) || !types.ContainsKey(c.TypeId))
                    Error(4, field, c.Id);
                if (c.ClrName is not null && !SchemaIdentifierMap.Valid(c.ClrName)) Error(6, field + "/clrName", c.Id);
                if (!Sqlite && (c.Options.SqliteRowIdAlias != null || c.Options.SqliteAutoIncrement != null)) Error(5, field + "/options", c.Id);
                Facets(c.Facets, c.Dimensions, field, c.Id);
                var generation = c.Generation;
                bool expression = generation.Kind is SchemaColumnGenerationKind.Default or SchemaColumnGenerationKind.ComputedStored or SchemaColumnGenerationKind.ComputedVirtual;
                bool identity = generation.Kind is SchemaColumnGenerationKind.IdentityAlways or SchemaColumnGenerationKind.IdentityByDefault;
                if (expression != (generation.Expression != null) || generation.Expression?.Length == 0 ||
                    !identity && generation.Identity is not null || generation.Identity is { } options &&
                    !(Integer(options.Start) && Integer(options.Increment) && Integer(options.Minimum) && Integer(options.Maximum) && Integer(options.Cache)))
                    Error(5, field + "/generation", c.Id);
            }
            var keyNames = new HashSet<string>(StringComparer.Ordinal);
            int primaryKeys = 0;
            for (int i = 0; i < relation.Keys.Length; i++)
            {
                var key = relation.Keys[i];
                if (key.Name != null && !keyNames.Add(key.Name) || key.Kind == SchemaKeyKind.Primary && ++primaryKeys > 1)
                    Error(3, At(path + "/keys", i), key.Id);
                if (!ValidDegree(key.Columns, own) || key.Id != SchemaIdentity.Key(relation.Id, key.Kind, key.Name, key.Columns))
                    Error(4, At(path + "/keys", i), key.Id);
            }
            for (int i = 0; i < relation.ForeignKeys.Length; i++)
            {
                var fk = relation.ForeignKeys[i];
                if (fk.Name != null && !keyNames.Add(fk.Name)) Error(3, At(path + "/foreignKeys", i), fk.Id);
                ForeignKey(relation.Id, own, fk, At(path + "/foreignKeys", i));
            }
        }

        private static bool Integer(string? s)
        {
            if (s is null || s == "0") return true;
            int i = s.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
            if (i >= s.Length || s[i] is < '1' or > '9') return false;
            while (++i < s.Length) if (s[i] is < '0' or > '9') return false;
            return true;
        }

        private static bool ValidDegree(ImmutableArray<SchemaId> ids, HashSet<SchemaId> own) =>
            ids.Length > 0 && ids.All(own.Contains) && ids.Distinct().Count() == ids.Length;

        private void ForeignKey(SchemaId owner, HashSet<SchemaId> own, SchemaForeignKey fk, string path)
        {
            var targetIds = fk.TargetColumns.Select(c => c.Id).ToImmutableArray();
            if (!ValidDegree(fk.SourceColumns, own) || fk.SourceColumns.Length != targetIds.Length ||
                targetIds.Distinct().Count() != targetIds.Length ||
                fk.Id != SchemaIdentity.ForeignKey(owner, fk.Name, fk.SourceColumns, fk.TargetRelationId, targetIds))
                Error(4, path, fk.Id);
            relations.TryGetValue(fk.TargetRelationId, out var target);
            if (fk.ExternalTarget != (target == null) || target is not null && target.Name != fk.TargetRelationName ||
                fk.TargetRelationName.Name.Length == 0 ||
                (fk.TargetRelationId != SchemaIdentity.Relation(SchemaRelationKind.Table, fk.TargetRelationName) &&
                 fk.TargetRelationId != SchemaIdentity.Relation(SchemaRelationKind.View, fk.TargetRelationName)))
                Error(4, path + "/targetRelationId", fk.Id);
            foreach (var c in fk.TargetColumns)
            {
                if (c.Name.Length == 0 || c.Id != SchemaIdentity.Column(fk.TargetRelationId, c.Name) || !types.ContainsKey(c.TypeId) ||
                    target != null && (!columns.TryGetValue(c.Id, out var actual) || actual.Name != c.Name ||
                        actual.TypeId != c.TypeId || actual.Facets != c.Facets || !actual.Dimensions.SequenceEqual(c.Dimensions)))
                    Error(4, path + "/targetColumns", fk.Id);
                Facets(c.Facets, c.Dimensions, path + "/targetColumns", fk.Id);
            }
            if (target != null && fk.TargetKeyId is { } keyId &&
                (!keys.TryGetValue(keyId, out var key) || !target.Keys.Contains(key) || !key.Columns.SequenceEqual(targetIds)))
                Error(4, path + "/targetKeyId", fk.Id);
        }

        private void Error(int code, string path, SchemaId? id = null, SchemaDiagnosticSeverity severity = SchemaDiagnosticSeverity.Error)
        {
            string message = code switch
            {
                2 => "Unsupported schema version or profile.", 3 => "Duplicate or invalid identity, name or ordinal.",
                4 => "Invalid identity or inconsistent schema reference.", 5 => "Invalid type or structural metadata.",
                6 => "Invalid generation name, override or binding.", 7 => "The SQL type requires an explicit codec binding.",
                _ => throw new ArgumentOutOfRangeException(nameof(code))
            };
            errors.Add(new SchemaDiagnostic("ORMSCHEMA" + code.ToString("000", CultureInfo.InvariantCulture), severity, message, path, id));
        }
    }
}
