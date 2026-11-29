using Korda.Orm;

internal static partial class Program
{
    private static void FragmentCases(string? path)
    {
        var join = Sql.MergeInto(Books).Using(Incoming);
        var positive = Sql.Fragment(Postgres, "{0} > 0", SqlTemplatePart.From(SourcePrice));
        var start = join.On(Postgres, "{0} = {1}", SqlTemplatePart.From(Id), SqlTemplatePart.From(SourceId))
            .And(Sql.Fragment(Postgres, "true")).Or(Postgres, "false");
        var action = start.WhenMatched(positive).ThenUpdate().Set(Price, SourcePrice)
            .WhenNotMatchedByTarget(Postgres, "? > 0", SourcePrice).ThenInsert(Id, Price).Values(SourceId, SourcePrice)
            .WhenNotMatchedBySource(Postgres, "{0} > 0", SqlTemplatePart.From(Price)).ThenDelete();
        var text = Write(action.Returning(Sql.Project<Row<long,long>>(Id, Price)));
        if (path is not null) File.WriteAllText(Path.Combine(path, "fragments.sql"), text);

        var bound = Sql.Value(7L, SqlTypes.Int64);
        var boundAction = join.On(Sql.Fragment(Postgres, "TRUE"))
            .And(Postgres, "{0} = {0} AND '? literal' <> ''", bound)
            .Or(Sql.Fragment(Postgres, "FALSE")).WhenMatched(Postgres, "TRUE").ThenDoNothing();
        Check(Write(boundAction).Contains("($1 = $2 AND '? literal' <> '')", StringComparison.Ordinal),
            "repeated declared parameter uses lexical occurrence order");
        Check(boundAction.Captured.GetCaptured(new Param<long>(((ParameterNode)bound.Node).Slot, "v", SqlTypes.Int64)).Value == 7,
            "declared condition retains captured binding");
        Fail("KORM-SCOPE-001", () => Write(start.WhenNotMatchedBySource(positive).ThenDelete()));
        Fail("KORM-DIALECT-001", () => Write(start.WhenMatched(Sql.Fragment(Postgres with { MinimumVersion = new(18, 1) }, "TRUE")).ThenDelete()));
        Fail("KORM-MODEL-001", () => join.On(Postgres, "{3}", bound));
    }
}
