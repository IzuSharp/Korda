using Korda.Orm;

internal static partial class RenderCases
{
    private static void WritePublicProfileFixtures(string directory)
    {
        var query = Sql.Select(Sql.Literal(3L));
        var owner = Sql.CreateSchema("ddl_owner_schema").Authorization(N("postgres")).ToCommand();
        var owned = Sql.CreateSequence("ddl_owned_sequence").OwnedBy(new SqlName(["ddl_owner_table", "id"])).ToCommand();
        var data = Sql.CreateMaterializedView("ddl_with_data", N("n")).As(query).WithData().ToCommand();
        var noData = Sql.CreateMaterializedView("ddl_no_data", N("n")).As(query).WithNoData().ToCommand();
        var deferrable = Sql.CreateTable("ddl_deferred").Column("id", SqlTypes.Int32)
            .Constraint(Sql.ForeignKey(N("id")).References(N("ddl_owner_table"), N("id")).Deferrable(true)).ToCommand();
        var comments = new[] {
            Sql.CommentOnDatabase(N("ddl_database_token")).Is("database").ToCommand().Node,
            Sql.CommentOnSchema(N("ddl_namespace_token")).Is("schema").ToCommand().Node,
            Sql.CommentOnDomain(N("ddl_cd")).Is("domain").ToCommand().Node,
            Sql.CommentOnType(N("ddl_ct")).Is("type").ToCommand().Node,
            Sql.CommentOnIndex(N("ddl_ci")).Is("index").ToCommand().Node,
            Sql.CommentOnSequence(N("ddl_owned_sequence")).Is("sequence").ToCommand().Node,
            Sql.CommentOnFunction(N("ddl_cf"), SqlTypes.Int32.Descriptor).Is("function").ToCommand().Node,
            Sql.CommentOnProcedure(N("ddl_cp"), SqlTypes.Int32.Descriptor).Is("procedure").ToCommand().Node };
        var constraint = Sql.CommentOnConstraint(N("requires_table")).Is("constraint").ToCommand().Node;
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            if (family == DatabaseFamily.PostgreSql)
            {
                RequireConstraintOwner(constraint);
                WriteOperations(directory, family + ".public.sql", [owner.Node, owned.Node, data.Node, noData.Node, .. comments], family);
                WriteOperations(directory, family + ".deferred.sql", [deferrable.Node], family);
                continue;
            }
            foreach (var command in comments.Concat([constraint, owner.Node, owned.Node, data.Node, noData.Node])) Reject(family, command);
            if (family == DatabaseFamily.Sqlite)
                WriteOperations(directory, family + ".deferred.sql", [deferrable.Node], family);
            else Reject(family, deferrable.Node);
        }
    }
    private static void RequireConstraintOwner(SqlNode constraint)
    {
        var writer = new Writer(DatabaseFamily.PostgreSql);
        try { DdlStatementRenderer.TryWrite(constraint, writer); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-004" && e.Profile == writer.Profile &&
            e.Operation == "comment.constraint-owner" && writer.Sql == "") { return; }
        throw new InvalidOperationException("A constraint comment accepted an ambiguous unqualified owner.");
    }

}
