using System.Runtime.CompilerServices;
using Korda.Orm;

internal static partial class Program
{
    private static readonly SqlProfile Pg = PostgreSqlProfile.Create();
    private static readonly Table Users = Table.Define(Sql.Name("users"), [new(["id"], true, true), new(["email"], false, true)]);
    private static readonly Table U = Users.As("u");
    private static readonly Field<long> Id = U.Column("id", SqlTypes.Int64);
    private static readonly Field<long?> Score = U.Column("score", SqlTypes.NullableInt64);

    private static int Main()
    {
        if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Requires Native AOT.");
        bool passed = true;
        foreach (Action test in new Action[] { Profile, Parameters, Nulls, IdentifiersAndTypes, Upsert, SetAndCte,
            DistinctAndQualify, NestedAndAdvanced, Budget, WindowAndLock, Ddl, TruthTable, PortableDescriptor })
        {
            try { test(); }
            catch (Exception e) { Console.Error.WriteLine(e); passed = false; }
        }
        return passed ? 0 : 1;
    }

    private static void Check(bool expected, [CallerArgumentExpression(nameof(expected))] string? expression = null)
    {
        if (!expected) throw new InvalidOperationException(expression);
    }

    private static string Fixture(string name)
    {
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(name + ".json"));
        return document.RootElement.GetProperty("sql").GetString()!;
    }

    private static void Exact(string actual, string expected)
    {
        if (actual != expected) throw new InvalidOperationException($"Expected {expected}, got {actual}");
    }

    private static KordaOrmException Reject(string code, Action operation)
    {
        try { operation(); }
        catch (KordaOrmException e) when (e.Code == code) { return e; }
        throw new InvalidOperationException($"Expected {code}");
    }

    private static void Profile()
    {
        var q = Sql.Select(Sql.Literal(1));
        var narrow = Pg with { MinimumVersion = new(18, 7), MaximumExclusive = new(18, 8) };
        Check(SqlRenderer.Render(q, narrow).Id != SqlRenderer.Render(q, Pg).Id);
        Check(SqlRenderer.Render(q, PostgreSqlProfile.Create()).Id == SqlRenderer.Render(q, Pg).Id);
        foreach (var (invalid, path) in new[] {
            (Pg with { MinimumVersion = new(17, 9) }, "Profile.MinimumVersion"),
            (Pg with { MaximumExclusive = new(19, 0, 1) }, "Profile.MaximumExclusive"),
            (Pg with { MaximumExclusive = Pg.MinimumVersion }, "Profile.MaximumExclusive"),
            (Pg with { Placeholders = PlaceholderStyle.Named }, "Profile.Placeholders"),
            (Pg with { Family = DatabaseFamily.MySql }, "Profile.Family"),
            (Pg with { Settings = Pg.Settings.Remove("rules_version") }, "Profile.Settings.rules_version"),
            (Pg with { Settings = Pg.Settings.Add("server_encoding", "UTF8") }, "Profile.Settings.max_identifier_length"),
            (Pg with { Settings = Pg.Settings.SetItem("standard_conforming_strings", "off") }, "Profile.Settings.standard_conforming_strings"),
            (Pg with { Settings = Pg.Settings.SetItem("max_parameters", "65536") }, "Profile.Settings.max_parameters") })
        {
            var error = Reject("KORM-DIALECT-003", () => SqlRenderer.Render(q, invalid));
            Check(error.Profile == invalid && error.ExpressionPath == path);
        }
    }

    private static void Parameters()
    {
        var slot = Sql.Param("minimum", SqlTypes.Int64);
        var score = U.Column("score", SqlTypes.Int64);
        var query = Sql.Select(Id.As("Id")).From(U).Where(score.Ge(slot).Or(Id.Eq(slot))).OrderBy(Id.Asc());
        var cmd = SqlRenderer.RenderAndBind(query, Pg, ParameterValues.Empty.With(slot, 2L));
        var plan = cmd.Template;
        Exact(plan.Sql, Fixture("pg-repeat"));
        Check(plan.Parameters is [{ Ordinal: 0, Name: "" }, { Ordinal: 1, Name: "" }] &&
            plan.Parameters.All(p => p.Slot == slot.Id && p.Type == SqlTypes.Int64.Descriptor));
        Check(plan.Result.Columns is [{ Alias: "Id" }]);
        var page = SqlRenderer.Render(query.Limit(0).Offset(2), Pg);
        Check(page.Sql.EndsWith(" LIMIT $3 OFFSET $4", StringComparison.Ordinal) &&
            page.Parameters[2..].All(p => p.Type == SqlTypes.Int32.Descriptor));
        Check(SqlRenderer.Render(query.Offset(1), Pg).Sql.EndsWith(" OFFSET $3", StringComparison.Ordinal));
    }

    private static void Nulls()
    {
        var slot = Sql.Param("score", SqlTypes.NullableInt64);
        var query = Sql.Select(Id.As("Id")).From(U);
        var bound = SqlRenderer.RenderAndBind(query.Where(Score.Eq(slot)), Pg, ParameterValues.Empty.With(slot, null));
        Check(bound.Template.Sql.EndsWith("""WHERE "u"."score" = $1""", StringComparison.Ordinal));
        var test = SqlRenderer.Render(query.Where(Score.IsNull()), Pg);
        Check(test.Sql.Contains("\"u\".\"score\" IS NULL", StringComparison.Ordinal) && test.Parameters.IsEmpty);
        Check(SqlRenderer.Render(query.OrderBy(Score.Asc().NullsLast(), Id.Asc()), Pg).Sql
            .EndsWith(Fixture("pg-null-order"), StringComparison.Ordinal));
    }

    private static void Budget()
    {
        var list = Sql.ListParam("numbers", SqlTypes.Int64);
        var query = Sql.Select(Id).From(U).Where(Id.In(list));
        var template = SqlRenderer.Render(query, Pg, RenderShape.Empty.WithList(list, 65535));
        Check(template.Parameters.Length == 65535 && template.Parameters[^1].ElementIndex == 65534 &&
            template.Sql.Contains("$65535", StringComparison.Ordinal));
        Reject("KORM-DIALECT-002", () => SqlRenderer.Render(query, Pg, RenderShape.Empty.WithList(list, 65536)));
    }
}
