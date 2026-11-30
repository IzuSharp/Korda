using Korda.Orm;

internal static class DeclaredDdlCases
{
    internal static void Render(DatabaseFamily family, string directory, string suffix)
    {
        if (suffix.Any(c => !char.IsAsciiLetterOrDigit(c))) throw new ArgumentException("Invalid fixture suffix.");
        var tableName = "x01_storage" + suffix;
        var profile = RenderProfiles.For(family);
        var shape = Sql.Project<int>(Sql.Literal(0).As("n"));
        var query = Sql.Fragment(profile, "SELECT {0} AS n UNION ALL SELECT {0} AS n",
            SqlTemplatePart.From(Sql.Literal(7))).AsQuery(shape);
        var view = Sql.CreateView("x01_rows" + suffix, new SqlName(["n"])).As(query).ToCommand();
        var table = Sql.CreateTable(tableName).Column("id", SqlTypes.Int32).Column("n", SqlTypes.Int32)
            .PrimaryKey(new SqlName(["id"]));
        var storage = family switch
        {
            DatabaseFamily.PostgreSql => Sql.Fragment(profile, "WITH (fillfactor = {0})", SqlTemplatePart.From(Sql.Literal(70))),
            DatabaseFamily.Sqlite => Sql.Raw(profile, "WITHOUT ROWID"),
            _ => Sql.Raw(profile, "ENGINE=InnoDB")
        };

        var value = Sql.Param("n", SqlTypes.Int32);
        var part = SqlTemplatePart.From(Sql.Value(value));
        var parameterized = Sql.Fragment(profile, "SELECT {0} AS n UNION ALL SELECT {0} AS n", part).AsQuery(shape);
        var template = SqlRenderer.Render(parameterized, profile);
        if (!template.Parameters.Select(p => p.Slot).SequenceEqual([value.Id, value.Id]))
            throw new InvalidOperationException("Declared query lost its repeated physical parameter.");
        Reject("KORM-DIALECT-004", () => SqlRenderer.Render(Sql.CreateView("invalid").As(parameterized).ToCommand(), profile));
        var mismatched = family == DatabaseFamily.PostgreSql ? DatabaseFamily.Sqlite : DatabaseFamily.PostgreSql;
        Reject("KORM-DIALECT-001", () => SqlRenderer.Render(view, RenderProfiles.For(mismatched)));
        var update = Sql.Command(profile, ("UPDATE " + tableName + " SET n={0}+{0} WHERE id=2"), part);
        var bound = SqlRenderer.RenderAndBind(update, profile, ParameterValues.Empty.With(value, 11));
        if (!bound.Template.RequiresZeroRowsets || !bound.Template.Parameters.Select(p => p.Slot).SequenceEqual([value.Id, value.Id]))
            throw new InvalidOperationException("Declared UPDATE lost its dispatch metadata.");
        File.WriteAllText(Path.Combine(directory, "update.sql"), bound.Template.Sql);
        File.WriteAllText(Path.Combine(directory, "view.sql"), SqlRenderer.Render(view, profile).Sql);
        File.WriteAllText(Path.Combine(directory, "table.sql"), SqlRenderer.Render(table.Storage(storage).ToCommand(), profile).Sql);
    }

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
