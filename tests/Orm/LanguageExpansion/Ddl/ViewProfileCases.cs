using Korda.Orm;

internal static partial class RenderCases
{
    private static void WriteViewProfileFixtures(string directory)
    {
        var one = Sql.Select(Sql.Literal(1L));
        var two = Sql.Select(Sql.Literal(2L));
        var view = Sql.CreateView("ddl_profile_v", N("n")).As(one).ToCommand().Node;
        var ifNew = Sql.CreateViewIfNotExists("ddl_profile_v", N("n")).As(two).ToCommand().Node;
        var replace = Sql.CreateOrReplaceView("ddl_profile_v", N("n")).As(two).ToCommand().Node;
        var asTwo = Sql.AlterView("ddl_profile_v").WithFields([new SqlViewField(N("n"))]).WithAs(two).ToCommand().Node;
        var renameIf = Sql.AlterViewIfExists("ddl_profile_v").RenameTo(new SqlName(["ignored_destination", "ddl_profile_renamed"])).ToCommand().Node;
        var drop = Sql.DropViewIfExists("ddl_profile_v").ToCommand().Node;
        var materialized = Sql.CreateMaterializedViewIfNotExists("ddl_profile_m", N("n")).As(one).ToCommand().Node;
        var renameM = Sql.AlterMaterializedViewIfExists("ddl_profile_m").RenameTo(N("ddl_profile_mv")).ToCommand().Node;
        var dropM = Sql.DropMaterializedViewIfExists("ddl_profile_mv").ToCommand().Node;
        var cascade = Sql.DropView("ddl_profile_v").Cascade().ToCommand().Node;
        var restrict = Sql.DropView("ddl_profile_renamed").Restrict().ToCommand().Node;
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            Reject(family, Sql.CreateOrReplaceMaterializedView("m").As(one).ToCommand().Node);
            var items = new List<SqlNode> { view };
            if (family == DatabaseFamily.PostgreSql)
            {
                items.AddRange([ifNew, asTwo, replace, renameIf, restrict, view, cascade, materialized, renameM, dropM, drop]);
            }
            else
            {
                foreach (var n in new[] { materialized, renameM, dropM, cascade, restrict }) Reject(family, n);
                if (family == DatabaseFamily.MariaDb) items.Add(asTwo);
                else { Reject(family, renameIf); Reject(family, asTwo); }
                if (family == DatabaseFamily.Sqlite) Reject(family, replace);
                else items.Add(replace);
                if (family == DatabaseFamily.MySql) Reject(family, ifNew);
                else items.Add(ifNew);
                if (family == DatabaseFamily.MariaDb)
                {
                    items.Add(renameIf);
                    items.Add(Sql.DropView("ddl_profile_renamed").ToCommand().Node);
                }
                items.Add(drop);
            }
            WriteOperations(directory, family + ".view-options.sql", [.. items], family);
        }
    }
}
