using Korda.Orm;

internal static partial class RenderCases
{
    private static void ControlConstructionPaths()
    {
        var setting = Sql.Set(N("original"), Sql.Value(3L));
        var replacement = Sql.Value(7L);
        var changed = setting.WithName(N("new")).WithValue(replacement).WithLocal(true);
        if (setting.GetName().Segments[0] != "original" || setting.GetLocal() || changed.GetName().Segments[0] != "new" ||
            !changed.GetLocal() || !ReferenceEquals(changed.Captured, replacement.Captured) ||
            changed.GetValue().AsField(SqlTypes.Int64).Node != replacement.Node)
            throw new InvalidOperationException("A control model changed its source or retained a replaced parameter.");
        var unbound = changed.WithValue(new Param<long>("p", SqlTypes.Int64));
        if (!ReferenceEquals(unbound.Captured, ParameterValues.Empty) || unbound.GetValue().Type != SqlTypes.Int64.Descriptor)
            throw new InvalidOperationException("A declared slot inherited the prior value.");
        var rollback = Sql.Rollback().WithToSavepoint(N("old"));
        if (rollback.GetToSavepoint()?.Segments[0] != "old" || rollback.WithToSavepoint(null).GetToSavepoint() is not null)
            throw new InvalidOperationException("Optional rollback target lost.");
        if (Sql.SetCatalog("a").WithCatalog(N("b")).GetCatalog().Segments[0] != "b" ||
            Sql.SetSchema("s").WithSchema(N("z")).GetSchema().Segments[0] != "z")
            throw new InvalidOperationException("Wrong setting target.");
        RejectQuery(() => Sql.Commit().WithName(N("x")), "KORM-QUERY-002");
        var savepoint = Sql.Savepoint("before");
        var release = Sql.ReleaseSavepoint("released");
        foreach (var prior in new[] { savepoint, release })
        {
            var renamed = prior.WithName(N("after"));
            if (renamed.GetName().Segments is not ["after"] || prior.GetName().Segments[0] == "after" ||
                ((ControlStatementNode)renamed.Node).Operation != ((ControlStatementNode)prior.Node).Operation)
                throw new InvalidOperationException("Reading or renaming a savepoint changed its control variant.");
        }

        var commit = Sql.Commit();
        RejectQuery(() => commit.GetName(), "KORM-QUERY-002");
        RejectQuery(() => commit.GetLocal(), "KORM-QUERY-002");
        RejectQuery(() => commit.GetValue(), "KORM-QUERY-002");
        RejectQuery(() => commit.GetCatalog(), "KORM-QUERY-002");
        RejectQuery(() => commit.GetSchema(), "KORM-QUERY-002");
        RejectQuery(() => commit.GetToSavepoint(), "KORM-QUERY-002");
        RejectQuery(() => commit.WithLocal(true), "KORM-QUERY-002");
        RejectQuery(() => commit.WithValue(replacement), "KORM-QUERY-002");
        RejectQuery(() => commit.WithValue(new Param<long>("p", SqlTypes.Int64)), "KORM-QUERY-002");
        RejectQuery(() => commit.WithSchema(N("s")), "KORM-QUERY-002");
        RejectQuery(() => commit.WithCatalog(N("c")), "KORM-QUERY-002");
        RejectQuery(() => commit.WithToSavepoint(null), "KORM-QUERY-002");
    }

    private static void KeyConstructionPaths()
    {
        var table = Table.Define(N("operand_table"));
        var first = table.Column("a", SqlTypes.Text);
        var second = table.Column("b", SqlTypes.Int32);
        var name = Sql.Constraint("named_key");
        var key = name.ForeignKey(first, second);
        var typed = new[] { name.PrimaryKey(first, second), name.Unique(first, second), key.Definition };
        var byName = new[] { name.PrimaryKey(N("a"), N("b")), name.Unique("a", "b"), name.ForeignKey(N("a"), N("b")) };
        var kinds = new[] { DdlConstraintKind.PrimaryKey, DdlConstraintKind.Unique, DdlConstraintKind.ForeignKey };
        for (int i = 0; i < kinds.Length; i++)
        {
            if (typed[i].Node.Kind != kinds[i] || byName[i].Node.Kind != kinds[i] ||
                typed[i].GetName()?.Segments is not ["named_key"] || byName[i].GetName()?.Segments is not ["named_key"] ||
                typed[i].GetFields() is not [{ Name.Segments: ["a"], Field: { } a }, { Name.Segments: ["b"], Field: { } b }] ||
                !ReferenceEquals(a.AsField(SqlTypes.Text).Node, first.Node) || !ReferenceEquals(b.AsField(SqlTypes.Int32).Node, second.Node) ||
                byName[i].GetFields() is not [{ Name.Segments: ["a"], Field: null }, { Name.Segments: ["b"], Field: null }])
                throw new InvalidOperationException("Key construction lost the named constraint, source columns, type or ordinal.");
        }
        if (key.Definition.Node.ReferencedTable is not null)
            throw new InvalidOperationException("Declaring the foreign key also supplied a REFERENCES target.");
        var target = Table.Define(N("target"));
        var complete = key.References(target, target.Column("x", SqlTypes.Text), target.Column("y", SqlTypes.Int32));
        if (complete.GetReferencesTable()?.Segments is not ["target"] ||
            complete.GetReferencesFields() is not [{ Name.Segments: ["x"] }, { Name.Segments: ["y"] }])
            throw new InvalidOperationException("The deferred REFERENCES step lost its own target operands.");
    }
}
