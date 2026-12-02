using Korda.Orm;

internal static partial class RenderCases
{
    private static void WriteConstraintProfileFixtures(string directory)
    {
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var commands = new List<SqlNode>();
            var keyCommands = new List<SqlNode>();
            foreach (int width in Enumerable.Range(1, 23).Concat([32, 33]))
            {
                var names = Enumerable.Range(1, width).Select(i => N("c" + i)).ToArray();
                var columns = names.Select(n => Sql.Column(n, SqlTypes.Int32)).ToArray();
                var parent = Sql.CreateTable("ddl_wide_parent").Columns(columns).Constraint(Sql.PrimaryKey(names)).ToCommand();
                var child = Sql.CreateTable("ddl_wide_child").Columns(columns).Constraint(Sql.ForeignKey(names)
                    .References(N("ddl_wide_parent"), names)).ToCommand();
                if (family == DatabaseFamily.MySql && width > 16 ||
                    family is DatabaseFamily.MariaDb or DatabaseFamily.PostgreSql && width > 32)
                { Reject(family, parent.Node); Reject(family, child.Node); }
                else keyCommands.AddRange([parent.Node, child.Node]);
            }
            WriteOperations(directory, family + ".key-width.sql", [.. keyCommands], family);
            var parentTable = N("ddl_fk_p");
            var key = N("id");
            var nullable = Sql.Column(key, SqlTypes.NullableInt32, Sql.Literal((int?)1, SqlTypes.NullableInt32));
            var foreign = Sql.Constraint("ddl_fk").ForeignKey(key).References(parentTable, key);
            var implicitKey = Sql.CreateTable("ddl_implicit_fk").Columns(nullable)
                .Constraint(Sql.ForeignKey(key).References(parentTable)).ToCommand();
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            {
                string absent = family == DatabaseFamily.MySql ? "mysql.foreign-key.explicit-target-columns" :
                    "mariadb.foreign-key.unknown-primary-key";
                Reject(family, implicitKey.Node, absent);
                var table = Sql.CreateTable(Sql.Name("first_schema", "same_table")).Columns(nullable);
                var reference = Sql.ForeignKey(key).References(Sql.Name("first_schema", "same_table"));
                Reject(family, table.Unique(key).Constraint(reference).ToCommand().Node, absent);
                Reject(family, table.PrimaryKey(key).Constraint(
                    Sql.ForeignKey(key).References(Sql.Name("second_schema", "same_table"))).ToCommand().Node, absent);
                Reject(family, table.Constraint(reference.OnDelete(ReferentialAction.SetDefault)).ToCommand().Node,
                    family == DatabaseFamily.MySql ? absent : "innodb.foreign-key.set-default");
            }
            else WriteOperations(directory, family + ".implicit-fk.sql", [implicitKey.Node], family);
            var actions = Enum.GetValues<ReferentialAction>();
            foreach (var action in actions)
            {
                var constrained = Sql.CreateTable("ddl_fk_c").Columns(nullable)
                    .Constraint(foreign.OnDelete(action).OnUpdate(action).Enforced()).ToCommand();
                if (action == ReferentialAction.SetDefault && family is DatabaseFamily.MariaDb or DatabaseFamily.MySql)
                    Reject(family, constrained.Node);
                else commands.Add(constrained.Node);
            }
            WriteOperations(directory, family + ".key-actions.sql", [.. commands], family);
            var check = Sql.Check(Sql.Literal(1L).Lt(Sql.Literal(0L))).WithName(N("ddl_false"));
            var unique = Sql.Constraint("ddl_uniq").Unique(key);
            var tbl = Sql.CreateTable("ddl_check").Column(key, SqlTypes.Int32);
            var disableCheck = tbl.Constraint(check.Enforced(false)).ToCommand();
            var disableFk = Sql.CreateTable("ddl_fk_c").Columns(nullable).Constraint(foreign.Enforced(false)).ToCommand();
            var enforcement = new List<SqlNode> { tbl.Constraint(unique.Enforced()).ToCommand().Node,
                tbl.Constraint(check.Enforced()).ToCommand().Node };
            Reject(family, tbl.Constraint(unique.Enforced(false)).ToCommand().Node);
            if (family is DatabaseFamily.MySql or DatabaseFamily.PostgreSql) enforcement.Add(disableCheck.Node);
            else Reject(family, disableCheck.Node);
            if (family == DatabaseFamily.PostgreSql) enforcement.Add(disableFk.Node);
            else Reject(family, disableFk.Node);
            WriteOperations(directory, family + ".enforcement.sql", [.. enforcement], family);
        }
    }
}
