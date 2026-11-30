using System.Collections.Immutable;
using System.Data.Common;
using Korda.Orm.Execution;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using MySqlConnector;

namespace Korda.Orm.MySql;

// Catalog semantics: jOOQ-meta 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177),
// MySQLDatabase and MariaDBDatabase. This adapter uses MySqlConnector ADO.NET metadata.
/// <summary>Reads two complete metadata passes from a borrowed MySQL or MariaDB connection.</summary>
public sealed class MySqlCatalogReader : ISchemaCatalogReader
{
    /// <inheritdoc/>
    public async Task<SchemaSnapshot> ReadAsync(DbConnection connection, SchemaReadOptions options,
        CancellationToken cancellationToken = default)
    {
        if (connection is not MySqlConnection mysql || options?.Profile is null) throw OrmSession.Incompatible();
        var first = await ReadPass(mysql, options, cancellationToken).ConfigureAwait(false);
        var second = await ReadPass(mysql, options, cancellationToken).ConfigureAwait(false);
        if (SchemaSnapshotCodec.Fingerprint(first.Snapshot) != SchemaSnapshotCodec.Fingerprint(second.Snapshot) ||
            !first.Definitions.SequenceEqual(second.Definitions))
            throw new SchemaValidationException([new("ORMSCHEMA008",SchemaDiagnosticSeverity.Error,
                "The catalog changed during acquisition.","/relations")]);
        var result = SchemaSnapshotTransform.Apply(second.Snapshot, options.Includes, options.Excludes,
            options.Overrides, options.UnresolvedTypes);
        var snapshot = result.Snapshot ?? throw new SchemaValidationException(result.Diagnostics);
        if (options.UnresolvedTypes == UnresolvedTypePolicy.Error) ValidateEnumBindings(snapshot);
        return snapshot;
    }

    private static void ValidateEnumBindings(SchemaSnapshot snapshot)
    {
        // Enum retains ordered labels in schema v1. MySQL ENUM and SET still need
        // explicit CLR codecs, including for external foreign-key target types.
        var enums = snapshot.Types.Where(t => t.Kind == SchemaTypeKind.Enum).Select(t => t.Id).ToHashSet();
        foreach (var relation in snapshot.Relations)
        {
            foreach (var column in relation.Columns.Where(c => enums.Contains(c.TypeId)))
                Require(column.Id);
            foreach (var fk in relation.ForeignKeys.Where(fk => fk.ExternalTarget))
                foreach (var target in fk.TargetColumns.Where(c => enums.Contains(c.TypeId)))
                    Require(target.TypeId);
        }

        void Require(SchemaId id)
        {
            if (SchemaBindingResolver.Resolve(snapshot,id)?.CodecId is null)
                throw new SchemaValidationException([new("ORMSCHEMA007",SchemaDiagnosticSeverity.Error,
                    "The MySQL enum or set requires an explicit codec binding.","/types",id)]);
        }
    }

    private sealed class Relation(SchemaQualifiedName name, SchemaRelationKind kind)
    {
        internal SchemaQualifiedName Name { get; } = name;
        internal SchemaRelationKind Kind { get; } = kind;
        internal SchemaId Id { get; } = SchemaIdentity.Relation(kind,name);
        internal Dictionary<string,DdlScanner.Column> Ddl { get; set; } = new(StringComparer.Ordinal);
        internal List<SchemaColumn> Columns { get; } = [];
        internal List<SchemaKey> Keys { get; } = [];
        internal List<SchemaForeignKey> Fks { get; } = [];
        internal SchemaRelation Build() => new(Id,Kind,Name,[..Columns],[..Keys],[..Fks],new());
    }

    private sealed record KeyPart(SchemaId Source, SchemaQualifiedName? Target, string? TargetColumn, int Ordinal);
    private sealed record Constraint(SchemaQualifiedName Owner, string Name, string Kind);
    private sealed record Reference(string KeyName, SchemaReferentialAction Update, SchemaReferentialAction Delete,
        SchemaForeignKeyMatch Match);

    private static async Task<(SchemaSnapshot Snapshot,List<string> Definitions)> ReadPass(MySqlConnection db,
        SchemaReadOptions options, CancellationToken token)
    {
        var family = options.Profile.Family;
        var verified = await ServerProfile.ReadAsync(db,family,null,null,token).ConfigureAwait(false);
        if (options.Profile != verified.Profile) throw OrmSession.Incompatible();
        var tables = new Dictionary<SchemaQualifiedName,Relation>();
        var types = new Dictionary<SchemaId,SchemaType>();
        var definitions = new List<string>();
        await Rows(CatalogQueries.Tables,r =>
        {
            var name = Name(r,0,1,2);
            var kind = r.GetString(3) switch
            {
                "VIEW" => SchemaRelationKind.View, "BASE TABLE" => SchemaRelationKind.Table, _ => throw DdlScanner.Invalid()
            };
            tables.Add(name,new(name,kind));
            definitions.Add(r.IsDBNull(4) ? "" : r.GetString(4));
        }).ConfigureAwait(false);
        using var quoting = new MySqlCommandBuilder();
        foreach (var relation in tables.Values)
        {
            var name = Sql.Name(relation.Name.Schema!, relation.Name.Name);
            string path = string.Join(".", name.Segments.Select(quoting.QuoteIdentifier));
            bool view = relation.Kind == SchemaRelationKind.View;
            await Rows("SHOW CREATE " + (view ? "VIEW " : "TABLE ") + path, r =>
            {
                var ddl = r.GetString(1);
                if (view) definitions.Add(ddl);
                else
                {
                    relation.Ddl = DdlScanner.Columns(ddl,out var definition);
                    definitions.Add(definition);
                }
            }).ConfigureAwait(false);
        }

        await Rows(CatalogQueries.Columns,r =>
        {
            var relation = tables[Name(r,0,1,2)];
            var name = r.GetString(3);
            DdlScanner.Column? ddl = null;
            if (relation.Kind == SchemaRelationKind.Table && !relation.Ddl.TryGetValue(name,out ddl)) throw DdlScanner.Invalid();
            var (type,facets) = TypeDecoder.Decode(r,ddl?.Json == true && family == DatabaseFamily.MariaDb);
            types.TryAdd(type.Id,type);
            var extra = r.GetString(15);
            var generation = Generation(extra, r.IsDBNull(16) ? null : r.GetString(16), ddl?.Default);
            relation.Columns.Add(new(SchemaIdentity.Column(relation.Id,name),r.GetInt32(4)-1,name,type.Id,r.GetString(6) == "YES",
                facets,[],generation,extra.Contains("INVISIBLE",StringComparison.OrdinalIgnoreCase),new()));
        }).ConfigureAwait(false);

        var keys = new Dictionary<Constraint,List<KeyPart>>();
        await Rows(CatalogQueries.Keys,r =>
        {
            var owner = Name(r,0,1,2);
            var constraint = new Constraint(owner,r.GetString(3),r.GetString(4));
            if (!keys.TryGetValue(constraint,out var parts)) keys.Add(constraint,parts=[]);
            if (r.IsDBNull(6)) throw DdlScanner.Invalid();
            parts.Add(new(SchemaIdentity.Column(tables[owner].Id,r.GetString(6)),
                r.IsDBNull(7) ? null : new SchemaQualifiedName(owner.Catalog,r.GetString(7),r.GetString(8)),
                r.IsDBNull(9) ? null : r.GetString(9),r.GetInt32(5)));
        }).ConfigureAwait(false);

        var references = new Dictionary<Constraint,Reference>();
        await Rows(CatalogQueries.References,r =>
        {
            var key = new Constraint(Name(r,0,1,3),r.GetString(2),"FOREIGN KEY");
            var match = r.GetString(8) switch
            {
                "NONE" => SchemaForeignKeyMatch.Unspecified, "SIMPLE" => SchemaForeignKeyMatch.Simple,
                "FULL" => SchemaForeignKeyMatch.Full, "PARTIAL" => SchemaForeignKeyMatch.Partial, _ => throw DdlScanner.Invalid()
            };
            references.Add(key,new(r.GetString(6),Action(r.GetString(9)),Action(r.GetString(10)),match));
        }).ConfigureAwait(false);
        foreach (var (constraint,parts) in keys)
        {
            if (constraint.Kind == "FOREIGN KEY") continue;
            var rel = tables[constraint.Owner];
            var kind = constraint.Kind == "PRIMARY KEY" ? SchemaKeyKind.Primary : SchemaKeyKind.Unique;
            ImmutableArray<SchemaId> ids = [..parts.OrderBy(p => p.Ordinal).Select(p => p.Source)];
            rel.Keys.Add(new(SchemaIdentity.Key(rel.Id,kind,constraint.Name,ids),constraint.Name,kind,ids));
        }
        foreach (var (constraint,reference) in references)
        {
            var owner = tables[constraint.Owner];
            var parts = keys[constraint].OrderBy(p => p.Ordinal).ToArray();
            var target = tables[parts[0].Target!];
            ImmutableArray<SchemaId> sources = [..parts.Select(p => p.Source)];
            ImmutableArray<SchemaForeignKeyTargetColumn> targets = [..parts.Select(p =>
            {
                if (p.Target != target.Name) throw DdlScanner.Invalid();
                var col = target.Columns.Single(c => c.Name == p.TargetColumn);
                return new SchemaForeignKeyTargetColumn(col.Id,col.Name,col.TypeId,col.Facets,col.Dimensions);
            })];
            var targetKey = target.Keys.SingleOrDefault(k => k.Name == reference.KeyName);
            var id = SchemaIdentity.ForeignKey(owner.Id,constraint.Name,sources,target.Id,[..targets.Select(c => c.Id)]);
            owner.Fks.Add(new(id,constraint.Name,sources,target.Id,target.Name,targets,targetKey?.Id,false,
                reference.Update,reference.Delete,reference.Match,null,null));
        }
        if (references.Count != keys.Count(k => k.Key.Kind == "FOREIGN KEY")) throw DdlScanner.Invalid();
        var profile = new SchemaProfile(family == DatabaseFamily.MySql ? "mysql-8.4" : "mariadb-11.8",
            family.ToString(),verified.ServerVersion.ToString(),[.. verified.Profile.Settings.Select(kv => new SchemaSetting(kv.Key,kv.Value))]);
        return (new(1,profile,options.Generation,[..types.Values],[..tables.Values.Select(t => t.Build())],[]),definitions);

        async Task Rows(string sql, Action<MySqlDataReader> apply)
        {
            await using var command = db.CreateCommand();
            command.CommandText = sql;
            await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
            while (await reader.ReadAsync(token).ConfigureAwait(false)) apply(reader);
        }
    }

    private static SchemaQualifiedName Name(MySqlDataReader row, int catalog, int schema, int name)
        => new(row.GetString(catalog),row.GetString(schema),row.GetString(name));

    private static SchemaColumnGeneration Generation(string extra, string? expression, string? defaultSql)
    {
        if (extra.Contains("on update",StringComparison.OrdinalIgnoreCase)) throw DdlScanner.Invalid();
        if (extra.Contains("auto_increment",StringComparison.OrdinalIgnoreCase))
            return new(SchemaColumnGenerationKind.IdentityByDefault,null,new(null,null,null,null,null,null));
        if (!string.IsNullOrEmpty(expression))
            return new(extra.Contains("STORED",StringComparison.OrdinalIgnoreCase) ? SchemaColumnGenerationKind.ComputedStored :
                SchemaColumnGenerationKind.ComputedVirtual,expression,null);
        return new(defaultSql == null ? SchemaColumnGenerationKind.None : SchemaColumnGenerationKind.Default,defaultSql,null);
    }

    private static SchemaReferentialAction Action(string action) => action switch
    {
        "RESTRICT" => SchemaReferentialAction.Restrict, "CASCADE" => SchemaReferentialAction.Cascade,
        "SET NULL" => SchemaReferentialAction.SetNull, "SET DEFAULT" => SchemaReferentialAction.SetDefault,
        "NO ACTION" => SchemaReferentialAction.NoAction, _ => throw DdlScanner.Invalid()
    };
}
