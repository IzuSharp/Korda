using System.Collections.Immutable;
using ConnectionState = System.Data.ConnectionState;
using System.Data.Common;
using Korda.Orm.Execution;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

/// <summary>Acquires SQLite catalog metadata twice on a caller-owned connection and checks schema coherence.</summary>
public sealed class SqliteCatalogReader : ISchemaCatalogReader
{
    /// <inheritdoc/>
    public Task<SchemaSnapshot> ReadAsync(DbConnection connection, SchemaReadOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (connection is not SqliteConnection { State: ConnectionState.Open } sqlite) throw OrmSession.Incompatible();
        cancellationToken.ThrowIfCancellationRequested();
        var mathSetting = options.Profile.Settings.GetValueOrDefault(SqlProfile.SqliteMathFunctions);
        var profile = ServerProfile.Verify(sqlite, null, false, mathSetting, cancellationToken);
        if (!profile.Equals(options.Profile)) throw OrmSession.Incompatible();
        var queries = new CatalogQueries(sqlite, cancellationToken);
        var versions = Versions(queries);
        var first = Collect(queries, options, sqlite.ServerVersion);
        if (!versions.SequenceEqual(Versions(queries))) throw Changed();
        var second = Collect(queries, options, sqlite.ServerVersion);
        if (!versions.SequenceEqual(Versions(queries)) ||
            !SchemaSnapshotCodec.Write(first).AsSpan().SequenceEqual(SchemaSnapshotCodec.Write(second))) throw Changed();
        var result = SchemaSnapshotTransform.Apply(second, options.Includes, options.Excludes, options.Overrides, options.UnresolvedTypes);
        return Task.FromResult(result.Snapshot ?? throw new SchemaValidationException(result.Diagnostics));
    }

    private static List<(string, long)> Versions(CatalogQueries q)
    {
        var aliases = q.Query("SELECT name FROM pragma_database_list ORDER BY seq", r => r.GetString(0));
        if (!aliases.Contains("main", StringComparer.Ordinal)) throw Changed();
        var versions = new List<(string, long)>();
        foreach (string alias in aliases)
        {
            var version = q.Query($"PRAGMA {CatalogQueries.Quote(alias)}.schema_version", r => r.GetInt64(0));
            if (version.Count != 1) throw Changed();
            versions.Add((alias, version[0]));
        }
        return versions;
    }

    private static SchemaSnapshot Collect(CatalogQueries q, SchemaReadOptions options, string version)
    {
        var types = new Dictionary<SchemaId,SchemaType>();
        var relations = new Dictionary<(string,string),SchemaRelation>();
        var foreignKeyCounts = new Dictionary<SchemaId, int>();
        var tables = q.Query(CatalogQueries.Tables, r =>
            (Schema:r.GetString(0), Name:r.GetString(1), Kind:r.GetString(2), Without:r.GetBoolean(3),
                Strict:r.GetBoolean(4), ColumnCount:r.GetInt32(5)));
        // Even an empty main database reports its sqlite_schema table. An authorizer
        // can suppress this pragma without making SQLite return an error.
        if (!tables.Any(t => t.Schema == "main" && t.Name == "sqlite_schema" && t.Kind == "table")) throw Changed();
        foreach (var table in tables)
        {
            if (table.Name.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase)) continue;
            var kind = table.Kind switch { "table" => SchemaRelationKind.Table, "view" => SchemaRelationKind.View, _ => throw DdlScanner.Unsupported() };
            var qualified = new SchemaQualifiedName(null, table.Schema, table.Name);
            var id = SchemaIdentity.Relation(kind, qualified);
            var ddl = q.Query($"SELECT sql FROM {CatalogQueries.Quote(table.Schema)}.sqlite_schema WHERE name=@name AND type IN ('table','view')",
                r => r.GetString(0), name: table.Name);
            if (ddl.Count != 1) throw Changed();
            var scanner = kind == SchemaRelationKind.Table ? new DdlScanner(ddl[0]) : null;
            foreignKeyCounts[id] = scanner?.ForeignKeyCount ?? 0;
            var fields = q.Query(CatalogQueries.Columns, r => (Ordinal:r.GetInt32(0), Name:r.GetString(1), Type:r.GetString(2),
                Required:r.GetBoolean(3), Default:r.IsDBNull(4) ? null : r.GetString(4), Pk:r.GetInt32(5), Hidden:r.GetInt32(6)), table.Schema, table.Name);
            if (fields.Count != table.ColumnCount) throw Changed();
            var primary = fields.Where(c => c.Pk > 0).OrderBy(c => c.Pk).Select(c => SchemaIdentity.Column(id,c.Name)).ToImmutableArray();
            var columns = ImmutableArray.CreateBuilder<SchemaColumn>();
            var keys = ImmutableArray.CreateBuilder<SchemaKey>();
            if (!primary.IsEmpty) keys.Add(Key(id, SchemaKeyKind.Primary, null, primary));
            foreach (var field in fields)
            {
                var type = TypeDecoder.Decode(field.Type);
                types.TryAdd(type.Id,type);
                var declaration = scanner?.Column(field.Name) ?? default;
                bool alias = !table.Without && primary.Length == 1 && field.Pk == 1 &&
                    field.Type.Equals("INTEGER", StringComparison.OrdinalIgnoreCase) && !declaration.Desc;
                var generation = field.Hidden switch
                {
                    0 => new SchemaColumnGeneration(field.Default == null ? SchemaColumnGenerationKind.None : SchemaColumnGenerationKind.Default,
                        field.Default, null),
                    2 or 3 => new(field.Hidden == 2 ? SchemaColumnGenerationKind.ComputedVirtual : SchemaColumnGenerationKind.ComputedStored,
                        declaration.Generated ?? throw DdlScanner.Unsupported(), null),
                    _ => throw DdlScanner.Unsupported()
                };
                columns.Add(new(SchemaIdentity.Column(id, field.Name), field.Ordinal, field.Name, type.Id,
                    !(field.Required || alias || field.Pk > 0 && (table.Strict || table.Without)), new(), [], generation,
                    false, new(alias, declaration.Auto)));
            }
            var indexes = q.Query(CatalogQueries.Indexes, r => (Name:r.GetString(0), Unique:r.GetBoolean(1),
                Origin:r.GetString(2), Partial:r.GetBoolean(3)), table.Schema, table.Name);
            var storedIndexes = q.Query($"SELECT name FROM {CatalogQueries.Quote(table.Schema)}.sqlite_schema WHERE type='index' AND tbl_name=@name",
                r => r.GetString(0), name: table.Name);
            if (storedIndexes.Except(indexes.Select(index => index.Name), StringComparer.Ordinal).Any()) throw Changed();
            foreach (var index in indexes.Where(i => i.Unique && i.Origin != "pk" && !i.Partial))
            {
                var parts = q.Query(CatalogQueries.IndexColumns, r => r.GetInt32(0) < 0 ? null : r.GetString(1), table.Schema, index.Name);
                if (parts.Count == 0) throw Changed();
                if (parts.All(n => n != null)) keys.Add(Key(id, SchemaKeyKind.Unique, index.Name,
                    parts.Select(n => SchemaIdentity.Column(id,n!)).ToImmutableArray()));
            }
            relations.Add((table.Schema, table.Name), new(id, kind, qualified, columns.ToImmutable(),keys.ToImmutable(),[],
                new(table.Without,table.Strict)));
        }
        foreach (var (name, relation) in relations.ToArray())
        {
            var foreignKeys = ForeignKeys(q, relation, relations.Values);
            if (foreignKeys.Length != foreignKeyCounts[relation.Id]) throw Changed();
            relations[name] = relation with { ForeignKeys = foreignKeys };
        }
        return new(1, new("sqlite-3.45","Sqlite",version,options.Profile.Settings.Select(s => new SchemaSetting(s.Key,s.Value)).ToImmutableArray()),
            options.Generation, [.. types.Values], [.. relations.Values], []);
    }

    private static SchemaKey Key(SchemaId owner, SchemaKeyKind kind, string? name, ImmutableArray<SchemaId> columns) =>
        new(SchemaIdentity.Key(owner,kind,name,columns),name,kind,columns);

    private static ImmutableArray<SchemaForeignKey> ForeignKeys(CatalogQueries q, SchemaRelation source, IEnumerable<SchemaRelation> relations)
    {
        var rows = q.Query(CatalogQueries.ForeignKeys, r => (Group:r.GetInt32(0),Target:r.GetString(1),From:r.GetString(2),
            To:r.IsDBNull(3) ? null : r.GetString(3),Update:r.GetString(4),Delete:r.GetString(5)),source.Name.Schema,source.Name.Name);
        var keys = ImmutableArray.CreateBuilder<SchemaForeignKey>();
        foreach (var group in rows.GroupBy(row => row.Group))
        {
            var first = group.First();
            var target = relations.SingleOrDefault(r => r.Name.Schema == source.Name.Schema &&
                r.Name.Name.Equals(first.Target,StringComparison.OrdinalIgnoreCase)) ?? throw InvalidReference();
            var primary = target.Keys.SingleOrDefault(k => k.Kind == SchemaKeyKind.Primary);
            var from = group.Select(r => Named(source, r.From).Id).ToImmutableArray();
            if (first.To is null && primary?.Columns.Length != from.Length) throw InvalidReference();
            var to = group.Select((r,i) => r.To != null ? Named(target, r.To) :
                primary != null && i < primary.Columns.Length ? target.Columns.Single(c => c.Id == primary.Columns[i]) : throw InvalidReference()).ToArray();
            var ids = to.Select(c => c.Id).ToImmutableArray();
            var targetKey = target.Keys.FirstOrDefault(k => k.Columns.SequenceEqual(ids)) ?? throw InvalidReference();
            keys.Add(new(SchemaIdentity.ForeignKey(source.Id,null,from,target.Id,ids), null, from,target.Id,target.Name,
                to.Select(c => new SchemaForeignKeyTargetColumn(c.Id,c.Name,c.TypeId,c.Facets,c.Dimensions)).ToImmutableArray(),
                targetKey.Id,false,Action(first.Update),Action(first.Delete),SchemaForeignKeyMatch.Unspecified,null,null));
        }
        return keys.ToImmutable();
    }

    private static SchemaColumn Named(SchemaRelation relation, string name) =>
        relation.Columns.SingleOrDefault(c => c.Name.Equals(name,StringComparison.OrdinalIgnoreCase)) ?? throw InvalidReference();

    private static SchemaReferentialAction Action(string action) => action switch
    {
        "NO ACTION" => SchemaReferentialAction.NoAction, "CASCADE" => SchemaReferentialAction.Cascade,
        "RESTRICT" => SchemaReferentialAction.Restrict, "SET NULL" => SchemaReferentialAction.SetNull,
        "SET DEFAULT" => SchemaReferentialAction.SetDefault, _ => throw InvalidReference()
    };

    private static SchemaValidationException InvalidReference() => new([new("ORMSCHEMA004",SchemaDiagnosticSeverity.Error,
        "SQLite foreign key does not resolve to an ordered target key.", "")]);
    private static SchemaValidationException Changed() => new([new("ORMSCHEMA008",SchemaDiagnosticSeverity.Error,
        "SQLite schema changed during acquisition.", "")]);
}
