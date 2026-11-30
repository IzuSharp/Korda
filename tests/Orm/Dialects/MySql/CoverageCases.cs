using Korda.Orm;

internal static class CoverageCases
{
    internal static void Run(SqlProfile profile, string? output)
    {
        var maximum = DateTime.UnixEpoch.AddSeconds(int.MaxValue).AddMicroseconds(499999);
        var instant = SqlRenderer.Render(Sql.Select(Sql.Literal(new DateTimeOffset(maximum), SqlTypes.TimestampTz).As("instant")), profile);
        Check(instant.Sql == "SELECT CAST('2038-01-19 03:14:07.499999' AS DATETIME(6)) AS `instant`", instant.Sql);
        try
        {
            _ = SqlRenderer.Render(Sql.Select(Sql.Literal(new DateTimeOffset(maximum.AddMicroseconds(1)), SqlTypes.TimestampTz)), profile);
            throw new InvalidOperationException("Out-of-range MySQL instant literal.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { }

        var users = Table.Define(Sql.Name("users"));
        var id = users.Column("id", SqlTypes.Int64);
        var score = users.Column("score", SqlTypes.NullableInt64);
        var slot = Sql.Param("wanted", SqlTypes.Int64);
        var original = Sql.Select(Sql.Value(slot).As("wanted"));
        var node = (SelectNode)original.Node;
        var runtime = slot.Type.Descriptor;
        var portable = SqlTypeDescriptor.FromMetadata(runtime.Id, runtime.ClrIdentity, runtime.Nullability, runtime.Facets);
        var item = node.Projection[0] with { Type = portable, Expression = new ParameterNode(slot.Id, portable) };
        var model = new Query<long>(original.Projection, node with { Projection = [item] }, original.Captured);
        var runtimePlan = SqlRenderer.Render(original, profile);
        var portablePlan = SqlRenderer.Render(model, profile);
        var restored = SqlTemplates.FromCompiled<long>(portablePlan.Id, portablePlan.Sql, profile, portablePlan.Parameters,
            portablePlan.ListParameters, portablePlan.Result, "0.4.0", portablePlan.AppliedRuleIds);
        Check(restored.Id == runtimePlan.Id && restored.Sql == runtimePlan.Sql &&
            restored.Parameters is [{ Type.RuntimeClrType: null }] &&
            restored.Parameters.SequenceEqual(runtimePlan.Parameters) &&
            restored.Result.Columns.SequenceEqual(runtimePlan.Result.Columns), "compiled metadata and layout");

        var one = Sql.Select(Sql.Literal(1).As("n"));
        var two = Sql.Select(Sql.Literal(2).As("n"));
        var compound = SqlRenderer.Render(one.UnionAll(one).ExceptAll(one.IntersectAll(two)), profile);
        Check(compound.Sql == "(SELECT 1 AS `n` UNION ALL SELECT 1 AS `n`) EXCEPT ALL " +
            "(SELECT 1 AS `n` INTERSECT ALL SELECT 2 AS `n`)" && compound.Result.Columns is [{ Alias: "n" }], compound.Sql);
        Save("compound", compound.Sql);
        var other = users.As("other");
        var full = Sql.Select(id).From(users).Join(other, id.Eq(other.Column("id", SqlTypes.Int64)), JoinKind.Full);
        try
        {
            _ = SqlRenderer.Render(full, profile);
            throw new InvalidOperationException("MySQL FULL JOIN passed admission.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { }

        var rank = Sql.RowNumber().Over(Sql.Window().OrderBy(id.Asc()));
        var qualify = SqlRenderer.Render(Sql.Select(id.As("id")).From(users).Qualify(rank.Le(2L)).OrderBy(id.Asc()), profile);
        Check(qualify.Result.Columns is [{ Alias: "id" }] &&
            qualify.AppliedRuleIds.Contains("qualify.window-filter"), "QUALIFY result layout");
        Save("qualify", qualify.Sql);

        var filter = SqlRenderer.Render(Sql.Select(Sql.Count().FilterWhere(score.IsNotNull()).As("n")).From(users), profile);
        Check(filter.Sql == "SELECT count((CASE WHEN (`users`.`score` IS NOT NULL) THEN 1 END)) AS `n` FROM `users`", filter.Sql);
        Save("filter", filter.Sql);
        var rhs = Sql.Select(score.As("score")).From(users);
        var quantified = SqlRenderer.Render(Sql.Select(Sql.Field(score.Gt(Sql.Any(rhs))).As("gt")).From(users)
            .OrderBy(id.Asc()), profile);
        Save("quantified", quantified.Sql);
        var named = Sql.Window().OrderBy(id.Asc()).RowsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow).As("w");
        var window = SqlRenderer.Render(Sql.Select(Sql.Count().Over("w").As("n")).From(users).Window(named).OrderBy(id.Asc()), profile);
        Check(window.Sql == "SELECT count(*) OVER `w` AS `n` FROM `users` WINDOW `w` AS " +
            "(ORDER BY `users`.`id` ASC ROWS BETWEEN 1 PRECEDING AND CURRENT ROW) ORDER BY `users`.`id` ASC", window.Sql);
        Save("window", window.Sql);
        var lockRows = Sql.Select(id).From(users).OrderBy(id.Asc()).ForUpdate();
        var noWait = SqlRenderer.Render(lockRows.NoWait(), profile);
        var skip = SqlRenderer.Render(lockRows.SkipLocked(), profile);
        Check(noWait.Sql == "SELECT `users`.`id` AS `id` FROM `users` ORDER BY `users`.`id` ASC FOR UPDATE NOWAIT", noWait.Sql);
        Check(skip.Sql == "SELECT `users`.`id` AS `id` FROM `users` ORDER BY `users`.`id` ASC FOR UPDATE SKIP LOCKED", skip.Sql);
        Save("lock", noWait.Sql);
        Save("skip-locked", skip.Sql);

        var name = Sql.Name("mysql_pc05");
        var create = SqlRenderer.Render(Sql.CreateTable(name).Column("id", SqlTypes.Int64).PrimaryKey(Sql.Name("id")).ToCommand(), profile);
        var drop = SqlRenderer.Render(Sql.DropTable(name).ToCommand(), profile);
        Check(create.Sql == "CREATE TABLE `mysql_pc05` (`id` BIGINT NOT NULL, PRIMARY KEY (`id`))", create.Sql);
        Check(drop.Sql == "DROP TABLE `mysql_pc05`", drop.Sql);
        Save("create", create.Sql);
        Save("drop", drop.Sql);
        try { _ = SqlRenderer.Render(Sql.AlterTable(name).RenameConstraint(Sql.Name("old")).To(Sql.Name("new")).ToCommand(), profile); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-004" && error.Operation == "alter.rename-constraint") { return; }
        throw new InvalidOperationException("Expected unsupported MySQL RENAME CONSTRAINT.");

        void Save(string key, string sql)
        {
            if (output is not null) File.WriteAllText(Path.Combine(output, "mysql-" + key + ".sql"), sql);
        }
    }

    private static void Check(bool value, string description)
    {
        if (!value) throw new InvalidOperationException(description);
    }
}
