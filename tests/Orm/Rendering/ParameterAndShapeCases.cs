using Korda.Orm;

internal static class ParameterAndShapeCases
{
    internal static void Run()
    {
        var pg = RenderProfiles.For(DatabaseFamily.PostgreSql);
        CaptureOrder(pg);
        PortableShape(pg);
        CatalogueProvenance(pg);
        Correlation(pg);
        Frame(pg);
        FinalListShape();
        Temporal(pg);
        Durations();
        Transport();
        IdentityAndNames(pg);
    }

    private static void CaptureOrder(SqlProfile profile)
    {
        var a = Sql.Param("id", SqlTypes.Int32);
        var b = Sql.Param("id", SqlTypes.Int32);
        var shape = Sql.Project<int>(Sql.Literal(0).As("n"));
        var query = Sql.ResultQuery(profile, "SELECT {1} - ({0} - {0}) AS n", shape,
            SqlTemplatePart.From(Sql.Value(a)), SqlTemplatePart.From(Sql.Value(b)));
        var values = ParameterValues.Empty.With(a, 1).With(b, 2);
        var plan = SqlRenderer.RenderAndBind(query, profile, values);
        Expect(plan.Template.Parameters.Select(p => p.Slot).SequenceEqual([b.Id, a.Id, a.Id]) &&
            plan.Template.Sql == "SELECT $1 - ($2 - $3) AS n" && plan.Values.GetCaptured(b).Value == 2 &&
            plan.Values.GetCaptured(a).Value == 1, "Source order, same-label slots and physical holes");

        var t = Table.Define(new(["t"]));
        var col = t.Column("v", SqlTypes.NullableInt32);
        var p = Sql.Param("v", SqlTypes.NullableInt32);
        var nullTest = SqlRenderer.Render(Sql.Select(col).From(t).Where(col.IsNull()), profile);
        var nullableEquality = SqlRenderer.Render(Sql.Select(col).From(t).Where(col.Eq(p)), profile);
        Expect(nullTest.Parameters.IsEmpty && nullTest.Sql.Contains(" IS NULL", StringComparison.Ordinal) &&
            nullableEquality.Parameters is [{ Type.Nullability: SqlNullability.Nullable }], "IS NULL and nullable parameter");
        var x = Sql.Literal(5m);
        var sum = SqlRenderer.Render(Sql.Select(x.Subtract(x.Subtract(x))), profile);
        Expect(sum.Sql.Contains("5 - (5 - 5)", StringComparison.Ordinal), "Right operand associativity: " + sum.Sql);
    }

    private static void PortableShape(SqlProfile profile)
    {
        var p = Sql.Param("n", SqlTypes.Int32);
        var query = Sql.Select(Sql.Value(p).As("n"));
        var node = (SelectNode)query.Node;
        var item = node.Projection[0];
        var runtime = item.Type;
        var portable = SqlTypeDescriptor.FromMetadata(runtime.Id, runtime.ClrIdentity, runtime.Nullability, runtime.Facets);
        var expression = SqlSemanticBuilder.Parameter(p.Id, portable);
        var portableQuery = new Query<int>(query.Projection, node with
        {
            Projection = [item with { Type = portable, Expression = expression }]
        }, query.Captured);
        var runtimePlan = SqlRenderer.Render(query, profile);
        var portablePlan = SqlRenderer.Render(portableQuery, profile);
        Expect(portablePlan.Id == runtimePlan.Id && portablePlan.Parameters is [{ Type.RuntimeClrType: null }] &&
            portablePlan.Sql == runtimePlan.Sql, "Rendering a metadata-only descriptor");
    }

    private static void CatalogueProvenance(SqlProfile profile)
    {
        var query = Sql.Select(Sql.One());
        var layout = new TemplateLayout([], [], profile, []);
        var snapshot = ExpansionCatalog.Describe(profile);
        TemplateId Identity(DialectCapabilitySet rules) => TemplateFingerprint.Fluent(
            query.Node, query.Node, profile, rules, layout, query.Projection.Shape, null);
        var fingerprint = Identity(snapshot);
        Expect(fingerprint == Identity(snapshot with { CatalogHash = new string('a', 64) }),
            "An unrelated catalogue row must not change the selected query's identity.");
        Expect(fingerprint != Identity(snapshot with { RulesVersion = snapshot.RulesVersion + ".next" }),
            "The rendering rules version remains part of the selected semantics.");
    }

    private static void Correlation(SqlProfile profile)
    {
        RenderedTemplate<int> Make(bool referToOuter)
        {
            var outer = Table.Define(new(["items"])).As("outer_row");
            var inner = Table.Define(new(["items"])).As("inner_row");
            var outerId = outer.Column("id", SqlTypes.Int32);
            var innerId = inner.Column("id", SqlTypes.Int32);
            var slot = Sql.Param("value", SqlTypes.Int32);
            var matches = innerId.Eq(referToOuter ? outerId : innerId).And(innerId.Gt(slot));
            var exists = Sql.Exists(Sql.Select(innerId).From(inner).Where(matches));
            return SqlRenderer.Render(Sql.Select(outerId).From(outer).Where(outerId.Gt(slot).And(exists)), profile);
        }
        var left = Make(true);
        var right = Make(true);
        Expect(left.Id == right.Id && left.Sql == right.Sql && left.Id != Make(false).Id &&
            left.Parameters.Length == 2 && left.Parameters[0].Slot == left.Parameters[1].Slot &&
            left.Parameters[0].Slot != right.Parameters[0].Slot, "Correlated identity and alpha-renaming");
    }

    private static void Frame(SqlProfile profile)
    {
        var table = Table.Define(new(["measurements"]));
        var id = table.Column("id", SqlTypes.Int64);
        var n = Sql.Param("n", SqlTypes.Int64);
        var ordering = Sql.Window().OrderBy(id.Asc());
        var frame = ordering.RowsBetween(WindowBound.Preceding(n), WindowBound.CurrentRow);
        var totals = Sql.Select(Sql.Count().Over(frame)).From(table).Where(id.Gt(n));
        var direct = SqlRenderer.Render(totals, profile);
        Expect(direct.Parameters.Select(p => p.Constraint).SequenceEqual(
            [ParameterValueConstraint.NonNegativeInt64, ParameterValueConstraint.None]), "Direct window offset");
        direct.Bind(ParameterValues.Empty.With(n, 0L));
        var negative = ParameterValues.Empty.With(n, -2L);
        Reject("KORM-BIND-005", () => direct.Bind(negative));
        var expression = ordering.RowsBetween(WindowBound.Preceding(Sql.Value(n).Add(Sql.Literal(5L))), WindowBound.CurrentRow);
        var arithmetic = SqlRenderer.Render(Sql.Select(Sql.Count().Over(expression)).From(table).Where(id.Gt(n)), profile);
        Expect(arithmetic.Bind(negative).Template.Parameters.All(p => p.Constraint == ParameterValueConstraint.None),
            "Arithmetic window offset");
        var removed = SqlRenderer.Render(Sql.Select(Sql.Count().Over(ordering)).From(table).Where(id.Gt(n)), profile);
        Expect(removed.Bind(negative).Template.Parameters is [{ Constraint: ParameterValueConstraint.None }], "Removed frame");
    }

    private static void FinalListShape()
    {
        var table = Table.Define(new(["t"]));
        var id = table.Column("id", SqlTypes.Int32);
        var ids = Sql.ListParam("ids", SqlTypes.Int32);
        var query = Sql.Select(id).From(table);
        var filtered = query.Where(id.In(ids));
        var rules = new RenderProfiles.Rules { Rewrite = _ => query.Node };
        var profile = RenderProfiles.For(DatabaseFamily.PostgreSql, rules);
        var omitted = SqlRenderer.Render(filtered, profile);
        Expect(omitted.ListParameters.IsEmpty && omitted.Bind(ParameterValues.Empty).Template == omitted,
            "A removed list is absent from the final shape");
        rules.Rewrite = _ => filtered.Node;
        var introduced = SqlRenderer.Render(query, profile, RenderShape.Empty.WithList(ids, 0));
        Expect(introduced.ListParameters is [{ Count: 0, Slot: var slot }] && slot == ids.Id,
            "A new empty list survives lowering as required metadata");
        Reject("KORM-BIND-001", () => introduced.Bind(ParameterValues.Empty));
    }

    private static void Temporal(SqlProfile pg)
    {
        var midnight = new SqlOffsetTime(0, 0);
        var west = new SqlOffsetTime(0, -1);
        var exact = SqlTypes.OffsetTime;
        var p3 = SqlTypes.Define<SqlOffsetTime>(exact.Descriptor with { Facets = new(Precision: 3) });
        var utc = SqlRenderer.Render(Sql.Select(Sql.Literal(midnight, exact)), pg);
        var signed = SqlRenderer.Render(Sql.Select(Sql.Literal(west, exact)), pg);
        var precision = SqlRenderer.Render(Sql.Select(Sql.Literal(midnight, p3)), pg);
        Expect(utc.Id != signed.Id && utc.Id != precision.Id, "Structural time offset and precision");
        var slot = Sql.Param("time", exact);
        var query = Sql.Select(Sql.Value(slot));
        var bound = SqlRenderer.RenderAndBind(query, pg, ParameterValues.Empty.With(slot, midnight));
        var changed = SqlRenderer.RenderAndBind(query, pg, ParameterValues.Empty.With(slot, west));
        Expect(bound.Template.Id == changed.Template.Id && changed.Values.GetCaptured(slot).Value == west,
            "Bound time values retain the static shape");
    }

    private static void Durations()
    {
        var first = Sql.Param("first", SqlTypes.Timestamp);
        var second = Sql.Param("second", SqlTypes.Timestamp);
        var elapsed = Sql.Select(Sql.TimestampDiff(Sql.Value(first), Sql.Value(second)).As("delta"));
        var localElapsed = Sql.Select(Sql.LocalDateTimeDiff(Sql.Value(first), Sql.Value(second)).As("delta"));
        var ticks = SqlTypes.Define(SqlTypes.DayToSecond.Descriptor with { Facets = new(Precision: 7) }, SqlTypes.DayToSecond);
        var fine = Sql.Select(Sql.Literal(TimeSpan.FromTicks(1), ticks));
        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var profile = RenderProfiles.For(family);
            var physicalOrder = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb
                ? new[] { second.Id, first.Id } : [first.Id, second.Id];
            foreach (var query in new[] { elapsed, localElapsed })
                Expect(SqlRenderer.Render(query, profile).Parameters.Select(p => p.Slot).SequenceEqual(physicalOrder),
                    "Timestamp subtraction preserves the emitted placeholder order on " + family);
            Reject("KORM-DIALECT-001", () => SqlRenderer.Render(fine, profile));
            var plus = SqlRenderer.Render(Sql.Select(Sql.Literal(TimeSpan.FromTicks(10), SqlTypes.DayToSecond)), profile);
            var minus = SqlRenderer.Render(Sql.Select(Sql.Literal(TimeSpan.FromTicks(-10), SqlTypes.DayToSecond)), profile);
            Expect(plus.Id != minus.Id, "One-microsecond duration sign");
        }
    }

    private static void Transport()
    {
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var profile = RenderProfiles.For(family);
            var query = Sql.Select(Sql.Literal(1));
            Expect(SqlRenderer.Render(query, profile).Profile.Settings["command_transport"] == "mysqlconnector.text",
                "Frozen MySqlConnector transport");
            Reject("KORM-DIALECT-001", () => SqlRenderer.Render(query, profile with
                { Settings = profile.Settings.Remove("command_transport") }));
            Reject("KORM-DIALECT-001", () => SqlRenderer.Render(query, profile with
                { Settings = profile.Settings.SetItem("command_transport", "binary") }));
        }
    }

    private static void IdentityAndNames(SqlProfile profile)
    {
        var source = Table.Define(new(["one.segment", "line\"item"]));
        var a = source.Column("a", SqlTypes.Int32);
        var b = source.Column("b", SqlTypes.Int32);
        var ids = Sql.ListParam("ids", SqlTypes.Int32);
        var query = Sql.Select(a, b).From(source).Where(a.In(ids));
        var one = RenderShape.Empty.WithList(ids, 1);
        var three = RenderShape.Empty.WithList(ids, 3);
        var plan = SqlRenderer.Render(query, profile, one);
        Expect(plan.Parameters is [{ ElementIndex: 0 }] && plan.Sql.Contains("\"one.segment\".\"line\"\"item\"", StringComparison.Ordinal),
            "One segment with a dot and a quoted second segment");
        Expect(plan.Id != SqlRenderer.Render(query, profile, three).Id &&
            plan.Id != SqlRenderer.Render(Sql.Select(b, a).From(source).Where(a.In(ids)), profile, one).Id &&
            plan.Id != SqlRenderer.Render(query, RenderProfiles.Sqlite(), one).Id,
            "Parameter arity, result order and profile shape");

        var inner = Table.Define(new(["inner_table"]));
        var child = Sql.Select(inner.Column("id", SqlTypes.Int32)).From(inner)
            .Where(inner.Column("id", SqlTypes.Int32).Eq(a)).AsTable("child");
        Reject("KORM-SCOPE-001", () => SqlRenderer.Render(Sql.Select(a).From(source).CrossJoin(child), profile));
    }

    private static void Expect(bool value, string what)
    {
        if (!value) throw new InvalidOperationException(what);
    }

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
