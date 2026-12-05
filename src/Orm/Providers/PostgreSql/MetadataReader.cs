using System.Collections.Immutable;
using System.Data.Common;
using System.Text.Json;
using Korda.Orm.Execution;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using Npgsql;

namespace Korda.Orm.PostgreSql;

/// <summary>Collects a PostgreSQL catalog in one statement snapshot on a caller-owned connection.</summary>
public sealed class PostgreSqlCatalogReader : ISchemaCatalogReader
{
    private static readonly string Catalog = Load();
    private static string Load()
    {
        using var stream = typeof(PostgreSqlCatalogReader).Assembly.GetManifestResourceStream("Korda.Orm.PostgreSql.Catalog.sql")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <inheritdoc/>
    public async Task<SchemaSnapshot> ReadAsync(DbConnection connection, SchemaReadOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (connection is not NpgsqlConnection { FullState: System.Data.ConnectionState.Open } pg) throw OrmSession.Incompatible();
        var profile = await ServerProfile.ReadForCatalogAsync(pg, cancellationToken).ConfigureAwait(false);
        if (!profile.Equals(options.Profile)) throw OrmSession.Incompatible();
        await using var cmd = pg.CreateCommand();
        cmd.CommandText = Catalog;
        var rows = new List<(string Kind, JsonElement Payload)>();
        await using (var data = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await data.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                using var obj = JsonDocument.Parse(data.GetString(2));
                rows.Add((data.GetString(0), obj.RootElement.Clone()));
            }
        }
        var model = new CatalogModel(pg.Database, rows);
        var raw = model.Build(new("postgres-18", "PostgreSql", pg.ServerVersion, profile.Settings.Select(s => new SchemaSetting(s.Key, s.Value)).ToImmutableArray()), options.Generation);
        var selected = SchemaSnapshotTransform.Apply(raw, options.Includes, options.Excludes, options.Overrides, options.UnresolvedTypes);
        var result = selected.Snapshot ?? throw new SchemaValidationException(selected.Diagnostics);
        if (result.Relations.Any(r => model.Unsupported.Contains(r.Id)))
            throw new SchemaValidationException([new("ORMSCHEMA007", SchemaDiagnosticSeverity.Error, "Unsupported selected PostgreSQL relation kind.", "")]);
        return result;
    }
}

// jOOQ-meta PostgreSQLDatabase (3.21.10, Apache-2.0): preserve physical type identity,
// catalog-qualified names, enum ordering and ordered composite constraints.
internal sealed class CatalogModel(string database, List<(string Kind, JsonElement Payload)> rows)
{
    internal HashSet<SchemaId> Unsupported { get; } = [];
    private readonly Dictionary<string, SchemaType> types = [];
    private readonly Dictionary<string, SchemaRelation> relations = [];
    private readonly Dictionary<(string, int), SchemaColumn> columns = [];
    private readonly Dictionary<string, SchemaId> keysByIndex = [];
    private IEnumerable<JsonElement> Of(string kind) => rows.Where(r => r.Kind == kind).Select(r => r.Payload);
    private static string S(JsonElement e, string field) => e.GetProperty(field).ToString();
    private static string? Optional(JsonElement e, string field) => e.GetProperty(field).ValueKind == JsonValueKind.Null ? null : S(e, field);
    private SchemaQualifiedName Name(JsonElement e) => new(database, S(e, "schema"), S(e, "name"));
    private static SchemaValidationException Missing() => new([new("ORMSCHEMA004", SchemaDiagnosticSeverity.Error, "Missing PostgreSQL catalog reference.", "")]);

    internal SchemaSnapshot Build(SchemaProfile profile, SchemaGenerationOptions generation)
    {
        var typeRows = Of("type").ToDictionary(t => S(t, "oid"));
        var enums = Of("enum").ToLookup(e => S(e, "type"));
        foreach (var (oid, t) in typeRows)
        {
            var name = Name(t);
            var binding = TypeDecoder.Binding(name);
            var kind = S(t, "kind") switch
            {
                "d" => SchemaTypeKind.Domain,
                "e" => SchemaTypeKind.Enum,
                "r" => SchemaTypeKind.Range,
                "b" when S(t, "category") == "A" => SchemaTypeKind.Array,
                _ when binding != null => SchemaTypeKind.Scalar,
                _ => SchemaTypeKind.Unresolved
            };
            SchemaId? Dependency(SchemaTypeKind k, string field) => kind != k ? null :
                typeRows.TryGetValue(S(t, field), out var target) ? SchemaIdentity.Type(Name(target)) : throw Missing();
            types.Add(oid, new(SchemaIdentity.Type(name), name, kind, Dependency(SchemaTypeKind.Domain, "base"),
                Dependency(SchemaTypeKind.Array, "element"), Dependency(SchemaTypeKind.Range, "subtype"),
                enums[oid].OrderBy(e => e.GetProperty("order").GetDouble()).Select(e => S(e, "label")).ToImmutableArray(),
                [], TypeDecoder.Facets(t, kind == SchemaTypeKind.Domain ? Name(typeRows[S(t, "base")]).Name : name.Name, database), binding));
        }
        var fields = Of("column").ToLookup(c => S(c, "relation"));
        foreach (var r in Of("relation"))
        {
            var oid = S(r, "oid");
            var name = Name(r);
            var kind = S(r, "kind") == "v" ? SchemaRelationKind.View : SchemaRelationKind.Table;
            var id = SchemaIdentity.Relation(kind, name);
            if (S(r, "kind") is not ("r" or "p" or "v")) Unsupported.Add(id);
            var list = ImmutableArray.CreateBuilder<SchemaColumn>();
            foreach (var c in fields[oid].OrderBy(c => c.GetProperty("attnum").GetInt32()))
            {
                var type = types[S(c, "type")];
                var columnName = S(c, "name");
                var column = new SchemaColumn(SchemaIdentity.Column(id, columnName), list.Count, columnName, type.Id,
                    !c.GetProperty("notNull").GetBoolean(), TypeDecoder.Facets(c, type.StoreName.Name, database),
                    Enumerable.Repeat<int?>(null, c.GetProperty("dimensions").GetInt32()).ToImmutableArray(), Generation(c), false, new());
                list.Add(column);
                columns.Add((oid, c.GetProperty("attnum").GetInt32()), column);
            }
            relations.Add(oid, new(id, kind, name, list.ToImmutable(), [], [], new()));
        }
        foreach (var c in Of("constraint").Where(c => S(c, "kind") != "f"))
        {
            string oid = S(c, "relation");
            var relation = relations[oid];
            var cols = Columns(oid, c, "columns").Select(col => col.Id).ToImmutableArray();
            var name = S(c, "name");
            var kind = S(c, "kind") == "p" ? SchemaKeyKind.Primary : SchemaKeyKind.Unique;
            var key = new SchemaKey(SchemaIdentity.Key(relation.Id, kind, name, cols), name, kind, cols);
            keysByIndex.Add(S(c, "index"), key.Id);
            relations[oid] = relation with { Keys = relation.Keys.Add(key) };
        }
        foreach (var c in Of("constraint").Where(c => S(c, "kind") == "f"))
        {
            string oid = S(c, "relation"), targetOid = S(c, "target");
            var relation = relations[oid];
            if (!relations.TryGetValue(targetOid, out var target)) throw Missing();
            var from = Columns(oid, c, "columns").Select(col => col.Id).ToImmutableArray();
            var to = Columns(targetOid, c, "targetColumns").Select(col => new SchemaForeignKeyTargetColumn(col.Id, col.Name, col.TypeId, col.Facets, col.Dimensions)).ToImmutableArray();
            var name = S(c, "name");
            SchemaId? key = null;
            if (keysByIndex.TryGetValue(S(c, "index"), out var match) && target.Keys.Any(k => k.Id == match && k.Columns.SequenceEqual(to.Select(x => x.Id)))) key = match;
            var fk = new SchemaForeignKey(SchemaIdentity.ForeignKey(relation.Id, name, from, target.Id, to.Select(x => x.Id).ToImmutableArray()), name,
                from, target.Id, target.Name, to, key, false, Action(S(c, "update")), Action(S(c, "delete")),
                S(c, "match") switch { "s" => SchemaForeignKeyMatch.Simple, "f" => SchemaForeignKeyMatch.Full, "p" => SchemaForeignKeyMatch.Partial, _ => throw Missing() },
                c.GetProperty("deferrable").GetBoolean(), c.GetProperty("initiallyDeferred").GetBoolean());
            relations[oid] = relation with { ForeignKeys = relation.ForeignKeys.Add(fk) };
        }
        return new(1, profile, generation, [.. types.Values], [.. relations.Values], []);
    }
    private IEnumerable<SchemaColumn> Columns(string oid, JsonElement c, string field) => c.GetProperty(field).EnumerateArray()
        .Select(n => columns.TryGetValue((oid, n.GetInt32()), out var value) ? value : throw Missing());
    private static SchemaReferentialAction Action(string code) => code switch
    {
        "a" => SchemaReferentialAction.NoAction,
        "r" => SchemaReferentialAction.Restrict,
        "c" => SchemaReferentialAction.Cascade,
        "n" => SchemaReferentialAction.SetNull,
        "d" => SchemaReferentialAction.SetDefault,
        _ => throw Missing()
    };
    private static SchemaColumnGeneration Generation(JsonElement c)
    {
        string? expression = Optional(c, "expression");
        if (S(c, "identity") is "a" or "d")
            return new(S(c, "identity") == "a" ? SchemaColumnGenerationKind.IdentityAlways : SchemaColumnGenerationKind.IdentityByDefault,
                null, new(Optional(c, "sequenceStart"), Optional(c, "sequenceIncrement"), Optional(c, "sequenceMin"), Optional(c, "sequenceMax"),
                    Optional(c, "sequenceCache"), c.GetProperty("sequenceCycle").GetBoolean()));
        return new(S(c, "generated") switch
        {
            "s" => SchemaColumnGenerationKind.ComputedStored,
            "v" => SchemaColumnGenerationKind.ComputedVirtual,
            _ => expression == null ? SchemaColumnGenerationKind.None : SchemaColumnGenerationKind.Default
        }, expression, null);
    }
}
