using System.Text.Json;
using Korda.Orm;

internal static partial class RenderCases
{
    internal static void WritePostgresTableFixtures(string directory)
    {
        Directory.CreateDirectory(directory);
        WriteTableCapabilities(directory, DatabaseFamily.PostgreSql);
        WritePostgresColumnBoundaries(directory);
        RequireConstraintOwner(Sql.CommentOnConstraint(N("requires_table")).Is("constraint").ToCommand().Node);
    }

    private static void WritePostgresColumnBoundaries(string directory)
    {
        var absent = new SqlName(["korda_ddl_absent_schema", "matrix_t"]);
        var longColumn = N(new string('列', 25));
        var table = Table.Define(N("matrix_t"));
        var value = table.Column("val", SqlTypes.Int64);
        var oldName = N("a");
        var newName = N("b");
        WriteOperations(directory, "PostgreSql.change-boundaries.sql",
            [Sql.AlterTableIfExists(absent).ChangeColumnIfExists(oldName, newName).Set(SqlTypes.Int64).ToCommand().Node,
             Sql.AlterTable(absent).ChangeColumnIfExists(oldName, newName).Set(SqlTypes.Int64).ToCommand().Node,
             Sql.AlterTable(N("matrix_t")).ChangeColumnIfExists(longColumn, newName).Set(SqlTypes.Int64).ToCommand().Node,
             Sql.AlterTable(table).ChangeColumnIfExists(Sql.UnquotedName("VAL"), Sql.UnquotedName("val")).Set(SqlTypes.Int64).ToCommand().Node,
             Sql.AlterTable(table).ChangeColumnIfExists(longColumn, N(new string('列', 24) + "x")).Set(SqlTypes.Int64).ToCommand().Node,
             Sql.CreateIndex(Sql.UnquotedName("KORDA_BARE")).On(table, value).ToCommand().Node,
             Sql.CreateTable(table).Column("val", SqlTypes.Int64)
                .Indexes(Sql.CreateIndex(Sql.UnquotedName("KORDA_INLINE")).On(table, value),
                         Sql.CreateIndex(Sql.QuotedName("KORDA_INLINE")).On(table, value)).ToCommand().Node],
            DatabaseFamily.PostgreSql);
    }

    private static void WriteTableCapabilities(string directory, DatabaseFamily? selected = null)
    {
        using var stream = File.Create(Path.Combine(directory, "table-capabilities.json"));
        using var trace = new Utf8JsonWriter(stream);
        trace.WriteStartArray();
        string group = "d01";
        var table = Table.Define(N("matrix_t"));
        var t = table.Node.Name;
        var field = table.Column("a", SqlTypes.Int32);
        var a = N("a"); var b = N("b"); var c = N("c");
        var check = Sql.Constraint("matrix_chk").Check(Sql.Literal(1L).Gt(Sql.Literal(0L)));
        var create = Sql.CreateTable(t).Column(a, SqlTypes.Int32);
        var alter = Sql.AlterTable(t);
        var add = alter.AddColumn(c, SqlTypes.NullableInt32);
        var col = alter.AlterColumn(field);
        var index = Sql.CreateIndex("matrix_ix").On(table, field);
        var body = Sql.Select(Sql.Literal(7L));
        var drop = Sql.DropTable(t);
        var trunc = Sql.TruncateTable(t);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            if (selected is not null && family != selected) continue;
            group = "d01";
            Case("entry.create-table create-table-element-list.column", create);
            Case("entry.create-table-if-not-exists", Sql.CreateTableIfNotExists(t).Column(a, SqlTypes.Int32));
            Case("entry.create-temporary-table",Sql.CreateTemporaryTable(t).Column(a,SqlTypes.Int32));
            Case("entry.create-temporary-table-if-not-exists",Sql.CreateTemporaryTableIfNotExists(t).Column(a,SqlTypes.Int32));
            Case("entry.create-local-temporary-table",Sql.CreateLocalTemporaryTable(t).Column(a,SqlTypes.Int32));
            Case("entry.create-local-temporary-table-if-not-exists",Sql.CreateLocalTemporaryTableIfNotExists(t).Column(a,SqlTypes.Int32));
            Case("entry.create-global-temporary-table",Sql.CreateGlobalTemporaryTable(t).Column(a,SqlTypes.Int32));
            Case("entry.create-global-temporary-table-if-not-exists",Sql.CreateGlobalTemporaryTableIfNotExists(t).Column(a,SqlTypes.Int32));
            Case("create-table-element-list.check",create.Check(Sql.Literal(2L).Gt(Sql.Literal(1L))));
            Case("create-table-element-list.constraint",create.Constraint(check));
            Case("create-table-element-list.constraints",create.Constraints(check));
            Case("create-table-element-list.primary-key",create.PrimaryKey(a));
            Case("create-table-element-list.unique",create.Unique(a));
            Case("create-table-element-list.table-elements",Sql.CreateTable(t).TableElements(Sql.Column(a,SqlTypes.Int32)));
            Case("create-table-element-list.index",create.Index(index));
            Case("create-table-element-list.indexes",create.Indexes(index));
            Case("create-table-element-list.table-elements.index",
                Sql.CreateTable(t).TableElements(Sql.Column(a,SqlTypes.Int32), new SqlInlineIndex(index)));
            Case("create-table-as.as",Sql.CreateTable(t).As(body));
            var collisionTable = Table.Define(N("korda_ctas_source"));
            Case("create-table-element-list.columns.source-name", Sql.CreateTable(t).Columns(a)
                .As(Sql.Select(collisionTable.Column("value",SqlTypes.Int32)).From(collisionTable)));
            Case("create-table-element-list.columns.no-data",Sql.CreateTable(t).Columns(a).As(body).WithNoData());
            Case("create-table-element-list.columns",Sql.CreateTable(t).Columns(a).As(body));
            Case("create-table-with-data.with-data",Sql.CreateTable(t).As(body).WithData());
            Case("create-table-with-data.with-no-data",Sql.CreateTable(t).As(body).WithNoData());
            Case("create-table-comment.comment",create.Comment("matrix"));
            if (family == DatabaseFamily.PostgreSql)
            {
                var special = Sql.CreateUniqueIndex("matrix_ix").On(table, field.Desc());
                var extra = Sql.CreateIndex("matrix_second_ix").On(table, field);
                Case("create-table-comment.with-indexes",create.Comment("matrix $$ $korda1$ 'quoted'").Indexes(special, extra));
                Case("create-table-comment.existing", Sql.CreateTableIfNotExists(t).Column(a, SqlTypes.Int32).Comment("existing"));
                Case("alter-table.change-if-both-exist", Sql.AlterTableIfExists(t).ChangeColumnIfExists(a, b).Set(SqlTypes.Int64));
            }
            var temp = Sql.CreateTemporaryTable(t).Column(a,SqlTypes.Int32);
            Case("create-table-on-commit.on-commit-drop",temp.OnCommitDrop());
            Case("create-table-on-commit.on-commit-preserve-rows",temp.OnCommitPreserveRows());
            Case("create-table-on-commit.on-commit-delete-rows",temp.OnCommitDeleteRows());
            Case("entry.drop-table",drop);
            Case("entry.drop-temporary-table-if-exists.no-temp",Sql.DropTemporaryTableIfExists(t));
            Case("entry.drop-table-if-exists",Sql.DropTableIfExists(t));
            Case("entry.drop-temporary-table",Sql.DropTemporaryTable(t));
            Case("entry.drop-temporary-table-if-exists",Sql.DropTemporaryTableIfExists(t));
            Case("entry.drop-local-temporary-table",Sql.DropLocalTemporaryTable(t));
            Case("entry.drop-local-temporary-table-if-exists",Sql.DropLocalTemporaryTableIfExists(t));
            Case("entry.drop-global-temporary-table",Sql.DropGlobalTemporaryTable(t));
            Case("entry.drop-global-temporary-table-if-exists",Sql.DropGlobalTemporaryTableIfExists(t));
            Case("drop-table.cascade",drop.Cascade());
            Case("drop-table.restrict",drop.Restrict());
            Case("entry.truncate entry.truncate-table",trunc);
            Case("entry.truncate.multi", Sql.TruncateTable(t,N("matrix_u")));
            Case("truncate-identity.continue-identity",trunc.ContinueIdentity());
            Case("truncate-identity.restart-identity",trunc.RestartIdentity());
            Case("truncate-cascade.cascade",trunc.Cascade());
            Case("truncate-cascade.restrict",trunc.Restrict());
            Case("entry.alter-table alter-table.add-column alter-table.add",add);
            Case("entry.alter-table-if-exists",Sql.AlterTableIfExists(t).Add(c,SqlTypes.NullableInt32));
            Case("alter-table.add-column-if-not-exists alter-table.add-if-not-exists",alter.AddColumnIfNotExists(c,SqlTypes.NullableInt32));
            Case("alter-table-add.after",add.After(a));
            Case("alter-table-add.before",add.Before(a));
            Case("alter-table-add.first",add.First());
            Case("alter-table.add.constraint",alter.Add(check));
            Case("alter-table.add.multiple",alter.Add(Sql.Column(b,SqlTypes.NullableInt32),Sql.Column(c,SqlTypes.NullableInt32)));
            Case("alter-table.alter alter-table.alter-column alter-table-alter.set-default alter-table-alter.default alter-table-alter.default-value",col.SetDefault(Sql.Literal(7,SqlTypes.Int32)));
            Case("alter-table-alter.drop-default",col.DropDefault());
            Case("alter-table-alter.drop-not-null",col.DropNotNull());
            Case("alter-table-alter.set-not-null",col.SetNotNull());
            Case("alter-table-alter.set",col.Set(SqlTypes.Int64));
            Case("alter-table-alter.set-generated-always-as",col.SetGeneratedAlwaysAs(Sql.Literal(7,SqlTypes.Int32)));
            Case("alter-table-alter.drop-generated",col.DropGenerated());
            Case("alter-table-alter.set-generated-always-as-identity",col.SetGeneratedAlwaysAsIdentity());
            Case("alter-table-alter.set-generated-by-default-as-identity",col.SetGeneratedByDefaultAsIdentity());
            Case("alter-table-alter.drop-identity",col.DropIdentity());
            Case("alter-table.alter-column-if-exists alter-table.alter-if-exists",alter.AlterColumnIfExists(field).SetDefault(Sql.Literal(7,SqlTypes.Int32)));
            Case("alter-table.alter-constraint alter-table-alter-constraint.enforced",alter.AlterConstraint(N("matrix_chk")).Enforced());
            Case("alter-table-alter-constraint.not-enforced",alter.AlterConstraint(N("matrix_chk")).NotEnforced());
            Case("alter-table.change alter-table.change-column alter-table-change.set",alter.ChangeColumn(a,b).Set(SqlTypes.Int64));
            Case("alter-table.change-column-if-exists alter-table.change-if-exists",alter.ChangeColumnIfExists(a,b).Set(SqlTypes.Int64));
            Case("alter-table.change.same-name-required", alter.Change(a, N("a")).Set(SqlTypes.Int64));
            Case("alter-table.change-column.same-name-nullable", alter.ChangeColumn(a, N("a")).Set(SqlTypes.NullableInt64));
            var typeOnly = SqlTypes.Define<string>(SqlTypes.Text.Descriptor with { Nullability = SqlNullability.Unknown });
            Case("alter-table-change.set.same-name-type-only", alter.ChangeColumn(a, N("a")).Set(typeOnly));
            Case("alter-table.change-if-exists.same-name", alter.ChangeColumnIfExists(a, a).Set(SqlTypes.Int64));
            Case("alter-table.comment",alter.Comment("matrix"));
            Case("alter-table.drop alter-table.drop-column",alter.DropColumn(a));
            Case("alter-table.drop-column-if-exists alter-table.drop-if-exists",alter.DropColumnIfExists(a));
            Case("alter-table.drop-columns",alter.DropColumns(a,b));
            Case("alter-table.drop-constraint",alter.DropConstraint(N("matrix_chk")));
            Case("alter-table.drop-constraint-if-exists",alter.DropConstraintIfExists(N("matrix_chk")));
            Case("alter-table.drop-primary-key",alter.DropPrimaryKey());
            Case("alter-table.drop-primary-key.named",alter.DropPrimaryKey(N("matrix_pk")));
            Case("alter-table.drop-foreign-key",alter.DropForeignKey(N("matrix_fk")));
            Case("alter-table.drop-unique",alter.DropUnique(N("matrix_uq")));
            Case("alter-table-drop.cascade",alter.DropColumn(a).Cascade());
            Case("alter-table-drop.restrict",alter.DropColumn(a).Restrict());
            Case("alter-table.rename-column alter-table-rename-column-to.to",alter.RenameColumn(a).To(b));
            Case("alter-table.rename-column-if-exists",alter.RenameColumnIfExists(a).To(b));
            Case("alter-table.rename-index alter-table-rename-index-to.to",alter.RenameIndex(N("matrix_ix")).To(N("matrix_ix_new")));
            Case("alter-table.rename-constraint alter-table-rename-constraint-to.to",alter.RenameConstraint(N("matrix_chk")).To(N("matrix_chk_new")));
            Case("alter-table.rename-to",alter.RenameTo(N("matrix_u")));

            group = "d02";
            var ns = N("matrix_ns"); var nsNew=N("matrix_ns_new");
            Case("entry.create-database",Sql.CreateDatabase(ns));
            Case("entry.create-database-if-not-exists",Sql.CreateDatabaseIfNotExists(ns));
            Case("entry.create-schema",Sql.CreateSchema(ns));
            group = "public.d02";
            Case("schema.authorization", Sql.CreateSchema(ns).Authorization(N("postgres")));
            group = "d02";
            Case("entry.create-schema-if-not-exists",Sql.CreateSchemaIfNotExists(ns));
            Case("entry.alter-database alter-database.rename-to",Sql.AlterDatabase(ns).RenameTo(nsNew));
            Case("entry.alter-database-if-exists",Sql.AlterDatabaseIfExists(ns).RenameTo(nsNew));
            Case("entry.alter-schema alter-schema.rename-to",Sql.AlterSchema(ns).RenameTo(nsNew));
            Case("entry.alter-schema-if-exists",Sql.AlterSchemaIfExists(ns).RenameTo(nsNew));
            Case("entry.drop-database",Sql.DropDatabase(ns));
            Case("entry.drop-database-if-exists",Sql.DropDatabaseIfExists(ns));
            Case("entry.drop-schema",Sql.DropSchema(ns));
            Case("entry.drop-schema-if-exists",Sql.DropSchemaIfExists(ns));
            Case("drop-schema.cascade",Sql.DropSchema(ns).Cascade());
            Case("drop-schema.restrict",Sql.DropSchema(ns).Restrict());

            group = "d03";
            var domain=N("matrix_domain"); var type=N("matrix_type"); var rename=N("matrix_renamed");
            var dc=Sql.CreateDomain(domain).As(SqlTypes.Int64);
            var da=Sql.AlterDomain(domain,SqlTypes.Int64);
            var dd=Sql.DropDomain(domain); var ta=Sql.AlterType(type);
            Case("entry.create-domain create-domain-as.as",dc);
            Case("entry.create-domain-if-not-exists",Sql.CreateDomainIfNotExists(domain).As(SqlTypes.Int64));
            Case("create-domain-default.default",dc.Default(Sql.Literal(3L)));
            Case("create-domain-constraint.constraints",dc.Constraints(check));
            Case("entry.alter-domain alter-domain.add",da.Add(check));
            Case("entry.alter-domain-if-exists",Sql.AlterDomainIfExists(domain).RenameTo(rename));
            Case("alter-domain.drop-constraint",da.DropConstraint(N("matrix_chk")));
            Case("alter-domain.drop-constraint-if-exists",da.DropConstraintIfExists(N("matrix_chk")));
            Case("alter-domain-drop-constraint-cascade.cascade",da.DropConstraint(N("matrix_chk")).Cascade());
            Case("alter-domain-drop-constraint-cascade.restrict",da.DropConstraint(N("matrix_chk")).Restrict());
            Case("alter-domain.drop-default",da.DropDefault());
            Case("alter-domain.set-default",da.SetDefault(Sql.Literal(9L)));
            Case("alter-domain.set-not-null",da.SetNotNull());
            Case("alter-domain.drop-not-null",da.DropNotNull());
            Case("alter-domain.rename-constraint alter-domain-rename-constraint.to",da.RenameConstraint(N("matrix_chk")).To(rename));
            Case("alter-domain.rename-constraint-if-exists",da.RenameConstraintIfExists(N("matrix_chk")).To(rename));
            Case("alter-domain.rename-to",da.RenameTo(rename));
            Case("entry.drop-domain",dd);
            Case("entry.drop-domain-if-exists",Sql.DropDomainIfExists(domain));
            Case("drop-domain-cascade.cascade",dd.Cascade());
            Case("drop-domain-cascade.restrict",dd.Restrict());
            Case("entry.create-type create-type.as-enum",Sql.CreateType(type).AsEnum("one","two"));
            Case("entry.create-type-if-not-exists",Sql.CreateTypeIfNotExists(type).AsEnum("one"));
            Case("create-type.as",Sql.CreateType(type).As(Sql.Column(a,SqlTypes.Int64)));
            Case("entry.alter-type alter-type.add-value",ta.AddValue("three"));
            Case("entry.alter-type-if-exists",Sql.AlterTypeIfExists(type).RenameTo(rename));
            Case("alter-type.rename-value alter-type-rename-value-to.to",ta.RenameValue("one").To("three"));
            Case("alter-type.rename-to",ta.RenameTo(rename));
            Case("alter-type.set-schema",ta.SetSchema(N("matrix_destination")));
            Case("entry.drop-type",Sql.DropType(type));
            Case("entry.drop-type-if-exists",Sql.DropTypeIfExists(type));
            Case("drop-type.cascade",Sql.DropType(type).Cascade());
            Case("drop-type.restrict",Sql.DropType(type).Restrict());

            group = "d04";
            // Either order preserves the owning relation, including the original public transition.
            var ix=N("matrix_ix"); var ixNew=N("matrix_ix_new");
            Case("entry.create-index create-index.on",index);
            Case("entry.create-index-if-not-exists",Sql.CreateIndexIfNotExists(ix).On(table,field));
            Case("entry.create-unique-index",Sql.CreateUniqueIndex(ix).On(table,field));
            Case("entry.create-unique-index-if-not-exists",Sql.CreateUniqueIndexIfNotExists(ix).On(table,field));
            Case("create-index.on.anonymous",Sql.CreateIndex().On(table,field));
            Case("create-index.on.null-order",Sql.CreateIndex(ix).On(table,new SortField(field,SortDirection.Descending,NullOrder.First)));
            Case("create-index.on.expression",Sql.CreateIndex(ix).On(table,new SortField(Sql.Literal(4L),SortDirection.Ascending,NullOrder.Unspecified)));
            Case("create-index-include.include",index.Include(b));
            Case("create-index-include.include.unique",Sql.CreateUniqueIndex(ix).On(table,field).Include(b));
            Case("create-index-where.exclude-null-keys",index.ExcludeNullKeys());
            Case("create-index-where.where",index.Where(Sql.Literal(2L).Gt(Sql.Literal(1L))));
            Case("entry.alter-index alter-index.rename-to",Sql.AlterIndex(ix).RenameTo(ixNew));
            Case("alter-index-on.on.after-rename", Sql.AlterIndex(ix).RenameTo(ixNew).On(table));
            Case("entry.alter-index-if-exists",Sql.AlterIndexIfExists(ix).RenameTo(ixNew));
            Case("alter-index-on.on",Sql.AlterIndex(ix).On(table).RenameTo(ixNew));
            Case("entry.drop-index",Sql.DropIndex(ix));
            Case("entry.drop-index-if-exists",Sql.DropIndexIfExists(ix));
            Case("drop-index-on.on",Sql.DropIndex(ix).On(table));
            Case("drop-index-on.on.conditional",Sql.DropIndexIfExists(ix).On(table));
            Case("drop-index-cascade.cascade",Sql.DropIndex(ix).Cascade());
            Case("drop-index-cascade.restrict",Sql.DropIndex(ix).Restrict());

            void Case<V,O>(string keys, DdlBuilder<V,O> builder)
            {
                var node = builder.ToCommand().Node;
                var writer = new Writer(family);
                string? error=null, reason=null;
                try { DdlStatementRenderer.TryWrite(node,writer); }
                catch (KordaOrmException e) when (e.Code is "KORM-DIALECT-001" or "KORM-DIALECT-004")
                { error=e.Code; reason=e.Operation; }
                foreach (var key in keys.Split(' '))
                {
                    trace.WriteStartObject();
                    trace.WriteString("family",family.ToString()); trace.WriteString("id",group+"."+key);
                    trace.WriteString("sql",writer.Sql); trace.WriteString("diagnostic",error);
                    trace.WriteString("reason",reason); trace.WriteEndObject();
                }
            }
        }
        trace.WriteEndArray();
    }
}
