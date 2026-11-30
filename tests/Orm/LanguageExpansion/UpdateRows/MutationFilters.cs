using Korda.Orm;

internal static partial class Program
{
    private static void VerifyMutationPredicates(string path, DatabaseFamily family)
    {
        var writer = new LeafWriter(family);
        var profile = writer.Profile;
        var start = Sql.Update(Books).Set(C, Sql.Literal(89L, SqlTypes.Int64));
        var empty = Array.Empty<Condition>();
        Check(ReferenceEquals(start.Where(empty), start));
        Fail("KORM-QUERY-003", () => DmlValidator.Validate(start.AddConditions(empty).Node, [], "Update"));
        var selected = Sql.Select(X).From(Source).Where(SourceId.Eq(Id));
        var update = start.AllRows().WhereExists(selected).And(profile, "{0} < 2", Id);
        var updateNode = (UpdateNode)update.Node;
        Check(!updateNode.AllowAllRows && updateNode.Where is JunctionNode);
        DmlValidator.Validate(updateNode, [], "Update");
        MutationStatementRenderer.Write(updateNode, writer);
        File.WriteAllText(Path.Combine(path, "filter-update.sql"), writer.Text);

        var remove = Sql.DeleteFrom(Books).WhereNotExists(selected)
            .Or(Sql.Fragment(profile, "{0} = 99", SqlTemplatePart.From(Id))).AndNot(Sql.False());
        var deleteNode = (DeleteNode)remove.Node;
        DmlValidator.Validate(deleteNode, [], "Delete");
        writer = new LeafWriter(family);
        MutationStatementRenderer.Write(deleteNode, writer);
        File.WriteAllText(Path.Combine(path, "filter-delete.sql"), writer.Text);

        var original = Sql.DeleteFrom(Books).Where(Id.Eq(1L));
        Check(ReferenceEquals(original, original.AddConditions(ConditionOperator.Or, empty)));
        var xor = original.AddConditions(ConditionOperator.Xor, Id.Eq(2L), Id.Eq(3L));
        Check(((DeleteNode)xor.Node).Where is PredicateNode { Operation: PredicateOperation.Xor });
        var reset = xor.Where(Sql.True());
        Check(((DeleteNode)reset.Node).Where is TruthNode { Value: true } && ((DeleteNode)xor.Node).Where is PredicateNode);
        var byTable = start.WhereExists(Source).OrNotExists(Source);
        DmlValidator.Validate(byTable.Node, [], "Update");
        var sources = start.From(new[] { Source }.AsEnumerable()).AddFrom(Table.Define(new(["tags"]))).AllRows();
        Check(((UpdateNode)sources.Node).From.Length == 2);
        Fail("KORM-SCOPE-002", () => DmlValidator.Validate(sources.AddFrom(Source).Node, [], "Update"));
        var usingName = original.Using(new SqlName(["incoming"]));
        Check(((DeleteNode)usingName.Node).Using.Length == 1);
        var wrong = original.And(profile, "{0} > 0", X);
        Fail("KORM-SCOPE-001", () => DmlValidator.Validate(wrong.Node, [], "Delete"));
        DmlValidator.Validate(wrong.AddUsing(Source).Node, [], "Delete");

        var declared = ResultShape.Flat([new(0, "value", SqlTypes.Int64.Descriptor)]);
        var one = Sql.Literal(1L, SqlTypes.Int64);
        var sourceUpdate = Sql.Update(Books).Set(C, Sql.Literal(99L, SqlTypes.Int64))
            .From(profile, "(SELECT {0} AS value)", "fx", declared, one).Where(Id.Eq(one));
        DmlValidator.Validate(sourceUpdate.Node, [], "Update");
        writer = new LeafWriter(family);
        MutationStatementRenderer.Write(sourceUpdate.Node, writer);
        File.WriteAllText(Path.Combine(path, "source-update.sql"), writer.Text);
        var sourceDelete = Sql.DeleteFrom(Books).Using(Sql.Fragment(profile, "(SELECT 1 AS value)"), "fx", declared)
            .Where(Id.Eq(one));
        DmlValidator.Validate(sourceDelete.Node, [], "Delete");
        writer = new LeafWriter(family);
        if (family == DatabaseFamily.Sqlite)
            Fail("KORM-DIALECT-001", () => MutationStatementRenderer.Write(sourceDelete.Node, writer));
        else
        {
            MutationStatementRenderer.Write(sourceDelete.Node, writer);
            File.WriteAllText(Path.Combine(path, "source-delete.sql"), writer.Text);
        }
        Fail("KORM-SCOPE-001", () => DmlValidator.Validate(start.From(profile, "(SELECT {0} AS value)", "fx", declared,
            SqlTemplatePart.From(Id)).AllRows().Node, [], "Update"));
        Fail("KORM-SCOPE-002", () => DmlValidator.Validate(original.Using(Sql.Fragment(profile, "incoming"), "books", declared)
            .Node, [], "Delete"));

        var mapped = Sql.Update(Books).Set(new Dictionary<IField,object?> { [A] = 4L, [B] = 6L });
        Check(((UpdateNode)mapped.Node).Assignments.Length == 2);
        Fail("KORM-QUERY-002", () => mapped.SetNull(C));
        var scalar = Sql.Update(Books).Set(Books.Column("a", SqlTypes.NullableInt64), selected).AllRows();
        DmlValidator.Validate(scalar.Node, [], "Update");
    }
}
