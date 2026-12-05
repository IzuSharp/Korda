using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;

static class LoweringTests
{
    private static readonly Table Book = Table.Define(new SqlName(["Book"]));
    private static readonly Field<int> Id = Book.Column("Id", SqlTypes.Int32);
    private static readonly Field<int> Author = Book.Column("AuthorId", SqlTypes.Int32);
    private static readonly Field<int> Price = Book.Column("Price", SqlTypes.Int32);
    private static readonly Table AuthorTable = Table.Define(new SqlName(["Author"]));
    private static readonly Field<int> AuthorId = AuthorTable.Column("Id", SqlTypes.Int32);
    private static readonly SqlProfile Sqlite = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
    private static readonly SqlProfile Pg = ExpansionFixtureProfiles.For(DatabaseFamily.PostgreSql);
    private static readonly SqlProfile Maria = ExpansionFixtureProfiles.For(DatabaseFamily.MariaDb);

    static void Main()
    {
        Expect(!RuntimeFeature.IsDynamicCodeSupported, "Native AOT is required.");
        var templateWriter = new LockWriter(Pg);
        Expect(ExpansionSqlWriter.TryWrite(Sql.Fragment(Pg, "1").AsField(SqlTypes.Int32).Node, templateWriter,
            0, ExpansionCatalog.Describe(Pg)) && templateWriter.Text == "(1)", "Trusted fragment dispatch failed.");
        WindowFrameSql();
        WindowModels();
        WindowAndDistinct();
        JoinsAndLocks();
        LockModel();
        ValuesAndJoins();
        TableFunctions();
        StarAndPaging();
        CorrelatedAndSeekValues();
        AfterDialectClosure();
        Quantifiers();
        ProfileAndStages();
        Console.WriteLine("Native SQL expansion checks passed.");
    }

    static void Expect(bool test, string description)
    {
        if (!test) throw new Exception(description);
    }

    static void Reject(Action act, string code, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(act))] string expression = "")
    {
        try { act(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        catch (ArgumentException e) when (e.Data["KordaCode"] as string == code) { return; }
        throw new Exception($"Expected {code} for {expression}");
    }

    static SqlNode Before(SqlNode node, SqlProfile profile) => ExpansionLowering.BeforeDialect(node, profile, ExpansionCatalog.Describe(profile));

    private static void AfterDialectClosure()
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.MySql);
        var aggregate = (AggregateCallNode)Sql.Count().FilterWhere(Sql.True()).Node;
        var legal = AggregateFilterLowering.LowerFilter(aggregate, profile, ExpansionCatalog.Describe(profile), ExpansionPhase.AfterDialect);
        ExpansionLowering.ValidateAfterFilter(aggregate, legal, profile);
        var shape = Sql.Project<int>(Sql.Literal(1).As("leaf")).Shape;
        var child = new NestedShapeDescriptor("row", shape.Columns, shape.Members,
            [new(0, "leaf", ResultMemberKind.Scalar, SqlTypes.Int32.Descriptor)],
            NestedPresencePolicy.Required, new(1024, 4, 2), "row.mapping");
        var logicalRow = new NestedRowNode([], child);
        var wrapped = (CaseNode)legal.Arguments[0];
        var logicalBag = new NestedMultisetNode(Sql.Select(Sql.One()).Node, [], false, child);
        foreach (SqlNode lateNode in new SqlNode[] { logicalRow, logicalBag })
        {
            var reintroduced = wrapped with { Branches = [wrapped.Branches[0] with { Result = lateNode }] };
            try { ExpansionLowering.ValidateAfterFilter(aggregate, legal with { Arguments = [reintroduced] }, profile); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "aggregate.filter.after-closure") { continue; }
            throw new Exception($"The post-dialect FILTER pass accepted a new {lateNode.Kind}.");
        }
    }

    static void LockModel()
    {
        var source = Sql.Select(Id).From(Book);
        var locked = source.Of(Book).NoWait().SetForShare(true);
        var changed = locked.Of(new[] { Id, Price }.Cast<IField>()).SetForKeyShare(true);
        var clause = ((SelectNode)changed.Node).LockClause!;
        Expect(clause.Of.SequenceEqual([Book.Id]) && clause.Wait == LockWait.NoWait && clause.Strength == LockStrength.KeyShare,
            "Replacing only lock targets or strength must preserve the other lock operands.");
        Expect(((SelectNode)changed.SetForNoKeyUpdate(false).Node).LockClause is null &&
            ((SelectNode)source.Of(Id).Node).LockClause?.Strength == LockStrength.Update &&
            ((SelectNode)changed.Of().Node).LockClause!.Of.IsEmpty, "Lock enable/disable/default rules.");
        Reject(() => locked.Of(AuthorTable), "KORM-QUERY-002");
        Reject(() => locked.Of(Sql.Literal(1)), "KORM-QUERY-002");
        var plain = Sql.Select(AuthorId).From(AuthorTable).Join(Book, AuthorId.Eq(Author));
        var immediate = plain.SetForLockModeNoWait();
        var bounded = plain.ForShare(Book, AuthorTable).SetForLockModeWait(4);
        var skip = bounded.SetForLockModeSkipLocked();
        var noWait = skip.SetForLockModeNoWait();
        Expect(((SelectNode)plain.Node).LockClause is null &&
            ((SelectNode)immediate.Node).LockClause is { Strength: LockStrength.Update, Of.IsEmpty: true, Wait: LockWait.NoWait, WaitSeconds: null },
            "The first wait setter must create an update lock without modifying the original SELECT.");
        var previous = ((SelectNode)bounded.Node).LockClause!;
        Expect(previous is { Strength: LockStrength.Share, Wait: LockWait.WaitFor, WaitSeconds: 4 } &&
            previous.Of.SequenceEqual([Book.Id, AuthorTable.Id]) &&
            ((SelectNode)skip.Node).LockClause == (previous with { Wait = LockWait.SkipLocked, WaitSeconds = null }) &&
            ((SelectNode)noWait.Node).LockClause == (previous with { Wait = LockWait.NoWait, WaitSeconds = null }),
            "Replacing a wait must preserve strength and target order and clear the previous timeout.");
        Reject(() => plain.SetForLockModeWait(-1), "KORM-QUERY-002");
        Reject(() => plain.NoWait(), "KORM-QUERY-002");
        Reject(() => plain.ForUpdate().NoWait().SkipLocked(), "KORM-QUERY-002");
        var writer = new LockWriter(Pg);
        ExpansionSqlWriter.WriteLock((SelectNode)changed.Node, writer);
        Expect(writer.Text.Contains("FOR KEY SHARE", StringComparison.Ordinal) && writer.Text.EndsWith(" NOWAIT", StringComparison.Ordinal),
            "The PostgreSQL lock did not retain the replacement strength and wait mode.");
    }

    static void WindowModels()
    {
        var old = Sql.Value(7, SqlTypes.Int32);
        var replacement = Sql.Value(8, SqlTypes.Int32);
        var offset = Sql.Value(2L, SqlTypes.Int64);
        var parent = Sql.Window().PartitionBy(old).As("parent");
        var child = Sql.Window(parent).OrderBy(Id.Asc()).RowsBetween(WindowBound.Preceding(offset), WindowBound.CurrentRow);
        var change = child.WithFrameStart(WindowBound.Preceding(1)).WithFrameEnd(WindowBound.Following(1))
            .WithFrameUnits(WindowFrameUnit.Groups).WithExclude(WindowExclusion.Ties).WithExclude(null);
        Expect(ReferenceEquals(change.GetWindowDefinition(), parent) && parent.GetName().Segments[0] == "parent" &&
            parent.GetSpecification().GetPartitionBy()[0].AsField(SqlTypes.Int32).Node == old.Node &&
            change.GetFrameUnits() == WindowFrameUnit.Groups && change.GetFrameStart()?.Offset == 1 &&
            change.GetFrameEnd()?.Kind == WindowBoundKind.Following && change.GetExclude() is null &&
            change.GetOrderBy()[0].AsSort(SqlTypes.Int32).Direction == SortDirection.Ascending,
            "The declared parent, operands and frame edits must survive without stale offsets.");
        ParameterOccurrence Use(ParameterNode p) => new(p.Slot, -1, 0, "p", p.Type);
        change.Captured.ValidateBinding([], [Use((ParameterNode)old.Node)]);
        Reject(() => change.Captured.ValidateBinding([], [Use((ParameterNode)offset.Node)]), "KORM-BIND-001");
        Expect(change.WithFrameUnits(null).GetFrameStart() is null, "Removing a frame removes both bounds.");
        Reject(() => child.WithFrameStart(WindowBound.UnboundedFollowing), "KORM-QUERY-004");
        var baseQuery = Sql.Select(replacement);
        var windows = baseQuery.WithWindows([child.As("child"), parent]);
        var rehydrated = windows.GetWindows();
        Expect(rehydrated[0].GetName().Segments[0] == "child" && ReferenceEquals(rehydrated[0].GetSpecification().GetWindowDefinition(), rehydrated[1]),
            "Window inspection must preserve declaration order and parent identity.");
        var cleared = windows.WithWindows([]);
        cleared.Captured.ValidateBinding([], [Use((ParameterNode)replacement.Node)]);
        Reject(() => cleared.Captured.ValidateBinding([], [Use((ParameterNode)old.Node)]), "KORM-BIND-001");
        QueryValidator.Validate(Sql.Select(Sql.RowNumber().Over("p")).Window(Sql.Window().As("p")).Node);
        QueryValidator.Validate(Sql.Select(Sql.RowNumber().Over()).Node);
        var staged = Sql.RowNumber().Over().PartitionBy(Author).OrderBy(Id.Desc());
        var stagedSpec = staged.GetWindowSpecification()!;
        Expect(stagedSpec.GetPartitionBy().Length == 1 && stagedSpec.GetOrderBy()[0].Direction == SortDirection.Descending,
            "Staged OVER ordering must target the inline window.");
        QueryValidator.Validate(Sql.Select(staged).From(Book).Node);
        Reject(() => Sql.RowNumber().Over(new SqlName(["schema", "p"])), "KORM-QUERY-004");
        Reject(() => baseQuery.WithWindows([child.As("x")]), "KORM-SCOPE-001");
    }

    static void WindowFrameSql()
    {
        var offset = Sql.Param("offset", SqlTypes.Int64);
        var frame = Sql.Window().OrderBy(Id.Asc()).RowsBetween(WindowBound.Preceding(offset)).And(WindowBound.CurrentRow);
        var writer = new FrameWriter(Pg);
        Expect(ExpansionSqlWriter.TryWrite(frame.Node, writer, 0, ExpansionCatalog.Describe(Pg)) &&
            writer.Text == "ORDER BY \"Id\" ASC ROWS BETWEEN $1 PRECEDING AND CURRENT ROW" &&
            writer.Occurrences.SequenceEqual([(offset.Id, ParameterValueConstraint.NonNegativeInt64)]),
            "Frame offset must carry its validated constraint through the active physical writer.");
        var child = Sql.Window().OrderBy(Id.Asc()).As("base");
        var derived = Sql.Window(child).Rows(WindowBound.Preceding(1)).As("dependent");
        var named = new FrameWriter(Pg);
        WindowSpecificationWriter.WriteDefinitions([derived.Node, child.Node], named);
        Expect(named.Text.IndexOf("\"base\" AS", StringComparison.Ordinal) < named.Text.IndexOf("\"dependent\" AS", StringComparison.Ordinal) &&
            named.Text.Contains("\"dependent\" AS (\"base\" ROWS", StringComparison.Ordinal),
            "Window declaration order and copy semantics must reflect the dependency graph.");
        var excluded = Sql.Window().OrderBy(Id.Asc()).GroupsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow).Exclude(WindowExclusion.Ties);
        var sqlite = new FrameWriter(Sqlite);
        WindowSpecificationWriter.Write(excluded.Node, sqlite);
        Expect(sqlite.Text.Contains("GROUPS BETWEEN 1 PRECEDING AND CURRENT ROW EXCLUDE TIES", StringComparison.Ordinal),
            "GROUPS and EXCLUDE must retain peer semantics.");
        Reject(() => WindowSpecificationWriter.Write(excluded.Node, new FrameWriter(Maria)), "KORM-DIALECT-001");
        if (Environment.GetEnvironmentVariable("KORDA_EXPANSION_FRAME_SQL") is { } path)
            File.WriteAllText(path, "WITH x(\"Id\") AS (VALUES (1), (2), (2)), d AS (SELECT \"Id\", " +
                "SUM(\"Id\") OVER (" + sqlite.Text + ") AS s FROM x) SELECT \"Id\", s FROM d ORDER BY 1, 2;");
    }

    private sealed class FrameWriter(SqlProfile profile) : ISqlWriter
    {
        private readonly System.Text.StringBuilder text = new();
        public SqlProfile Profile => profile;
        internal string Text => text.ToString();
        internal List<(SlotId, ParameterValueConstraint)> Occurrences { get; } = [];
        public void Write(string value) => text.Append(value);
        public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
        public void Visit(SqlNode node, int precedence) => Write(Quote(((ColumnNode)node).Name));
        public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
        public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
        {
            Occurrences.Add((slot, constraint));
            return "$" + Occurrences.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    static void WindowAndDistinct()
    {
        var rank = Sql.RowNumber().Over(Sql.Window().PartitionBy(Author).OrderBy(Price.Desc(), Id.Asc()));
        var bound = Sql.Value(2L, SqlTypes.Int64);
        var query = Sql.Select(Id.As("__korda_qualify")).From(Book).Qualify(rank.Le(bound))
            .DistinctOn(Author).OrderBy(Author.Asc(), Price.Desc(), Id.Asc()).Limit(2);
        QueryValidator.Validate(query.Node);
        var trace = new List<string>();
        var outer = (SelectNode)ExpansionLowering.BeforeDialect(query.Node, Sqlite, ExpansionCatalog.Describe(Sqlite), trace.Add);
        Expect(trace.SequenceEqual(["qualify.window-filter", "distinct-on.row-number"]), "SQLite rewrite order");
        QueryValidator.Validate(outer);
        Expect(outer.Projection.Length == 1 && outer.Projection[0].Alias == "__korda_qualify" && outer.Limit is not null,
            "Hidden ranking/ordering expressions must stay outside the visible projection and query tail.");
        var ranked = (SelectNode)((DerivedTableNode)outer.From!).Query;
        Expect(outer.Where is CompareNode { Comparison: ComparisonKind.Eq } && ranked.Limit is null &&
            ranked.Projection.Any(p => p.Expression is OverNode), "DISTINCT ON must rank the QUALIFY-filtered input.");
        Expect(ranked.Where is CompareNode { Comparison: ComparisonKind.IsNotDistinctFrom }, "QUALIFY must precede ranking.");
        var predicate = (SelectNode)((DerivedTableNode)ranked.From!).Query;
        var p = predicate.Projection.Single(i => i.Expression is CompareNode);
        Expect(p.Alias != "__korda_qualify", "Generated aliases must avoid colliding with visible aliases.");
        var phase = (SelectNode)((DerivedTableNode)predicate.From!).Query;
        Expect(phase.Projection.Any(i => i.Expression == rank.Node) && phase.Qualify is null && phase.OrderBy.IsEmpty,
            "The source window is evaluated in its original SELECT block.");
        trace.Clear();
        var nativeDistinct = (SelectNode)ExpansionLowering.BeforeDialect(query.Node, Pg, ExpansionCatalog.Describe(Pg), trace.Add);
        Expect(trace.SequenceEqual(["qualify.window-filter"]), "Native DISTINCT ON must not report a rewrite");
        Expect(nativeDistinct.Distinct.Kind == SelectDistinctKind.On, "Native PostgreSQL DISTINCT ON was lost.");
        var repeatedColumn = Sql.SelectDistinct(Book.Column("AuthorId", SqlTypes.Int32)).From(Book)
            .Qualify(rank.Le(Sql.Literal(1L))).OrderBy(Book.Column("AuthorId", SqlTypes.Int32).Desc()).LimitLiteral(1);
        foreach (var profile in new[] { Pg, Sqlite, ExpansionFixtureProfiles.For(DatabaseFamily.MySql), Maria })
        {
            var lowered = (SelectNode)Before(repeatedColumn.Node, profile);
            Expect(QueryExpressions.Equivalent(lowered.Projection.Single().Expression, lowered.OrderBy.Single().Expression),
                "DISTINCT after QUALIFY must order by the same visible column when separately constructed.");
        }
        var locked = ((SelectNode)query.Node) with { LockClause = new(LockStrength.Share, [], LockWait.Wait) };
        Reject(() => Before(locked, Sqlite), "KORM-DIALECT-001");
    }

    static void JoinsAndLocks()
    {
        var filter = AuthorId.Eq(Author);
        var anti = Sql.Select(AuthorId).From(AuthorTable).Join(Book, filter, JoinKind.LeftAnti);
        var outer = (SelectNode)Before(anti.Node, Sqlite);
        Expect(outer.Joins.IsEmpty && outer.Where is NotNode { Expression: ExistsNode e } &&
            ((SelectNode)e.Query).Where == filter.Node, "An anti join must preserve left multiplicity and its correlation.");
        QueryValidator.Validate(outer);
        var other = Book.As("second");
        var chain = anti.Join(other, AuthorId.Eq(other.Column("AuthorId", SqlTypes.Int32)), JoinKind.Right);
        var barrier = (SelectNode)Before(chain.Node, Sqlite);
        Expect(barrier.From is DerivedTableNode { Query: SelectNode { Where: NotNode } } && barrier.Where is null &&
            barrier.Joins.Single().JoinKind == JoinKind.Right, "The anti filter moved across a preserving outer join.");
        QueryValidator.Validate(barrier);

        var locked = Sql.Select(Id).From(Book).ForKeyShareOfFields(Id, Price, Id).WaitFor(0).WaitFor(0);
        var spec = ((SelectNode)locked.Node).LockClause!;
        Expect(spec.Strength == LockStrength.KeyShare && spec.Of.SequenceEqual([Book.Id]) && spec.WaitSeconds == 0,
            "Field targets must deduplicate relation identities in first occurrence order.");
        Reject(() => locked.WaitFor(1), "KORM-QUERY-002");
        Reject(() => Sql.Select(Id).From(Book).ForUpdateOfFields(AuthorId), "KORM-QUERY-002");
        Reject(() => Sql.Select(Id).From(Book).ForShareOfFields(), "KORM-QUERY-002");
        var pg = new LockWriter(Pg);
        ExpansionSqlWriter.WriteLock((SelectNode)locked.ForKeyShareOfFields(Id).SkipLocked().Node, pg);
        Expect(pg.Text == " FOR KEY SHARE OF \"Book\" SKIP LOCKED", "Key-share lock/targets/skip syntax changed.");
        var wait = Sql.Select(Id).From(Book).ForShare().WaitFor(0);
        var maria = new LockWriter(Maria);
        ExpansionSqlWriter.WriteLock((SelectNode)wait.Node, maria);
        Expect(maria.Text == " LOCK IN SHARE MODE WAIT 0", "MariaDB bounded shared lock grammar changed.");
        Reject(() => ExpansionSqlWriter.WriteLock((SelectNode)wait.Node, new LockWriter(Pg)), "KORM-DIALECT-001");
        var left = Sql.Select(AuthorId).From(AuthorTable).Join(Book, filter, JoinKind.Left).ForUpdate(Book);
        Reject(() => ExpansionSqlWriter.WriteLock((SelectNode)left.Node, new LockWriter(Pg)), "KORM-DIALECT-001");
    }

    static void ValuesAndJoins()
    {
        var row = Sql.Row(Sql.Value(2, SqlTypes.Int32), Sql.Value("two", SqlTypes.Text));
        var inputs = new[] { row, row, Sql.Row(Sql.Value(4, SqlTypes.Int32), Sql.Value("four", SqlTypes.Text)) };
        var values = Sql.Values(inputs);
        inputs[0] = null!;
        Expect(values.Node.Query is SetNode { Operation: SetOperationKind.UnionAll } &&
            values.Shape.Columns.Select(c => c.Alias).SequenceEqual(["c1", "c2"]), "VALUES lost duplicate-preserving set or positional names.");
        QueryValidator.Validate(Sql.Select(values.Column("c2", SqlTypes.Text)).From(values).Node);
        var dynamicRow = Sql.Row(new IField[] { Id, Price });
        Reject(() => Sql.Values(dynamicRow, Sql.Row(new IField[] { Id })), "KORM-QUERY-002");
        Reject(() => Sql.Values(Array.Empty<RowExpression<int>>()), "KORM-QUERY-002");
        var pair = Sql.JoinColumns(Id, AuthorId);
        var select = Sql.Select(Id).From(Book);
        var join = select.JoinUsing(AuthorTable, JoinKind.Left, pair);
        QueryValidator.Validate(join.Node);
        var part = ((SelectNode)join.Node).Joins.Single();
        var output = new JoinWriter(Pg);
        Expect(ExpansionSqlWriter.TryWrite(part, output, 0, ExpansionCatalog.Describe(Pg)) &&
            output.Text == " LEFT JOIN \"Author\" USING (\"Id\")", "USING must use structural common names.");
        var foreign = Sql.ForeignKey(Author).References(AuthorTable, AuthorId);
        var keyed = select.JoinOnKey(AuthorTable, foreign);
        QueryValidator.Validate(keyed.Node);
        var resolved = ((SelectNode)keyed.Node).Joins.Single();
        var keyWriter = new JoinWriter(Pg);
        JoinClauseWriter.Write(resolved, keyWriter);
        Expect(keyWriter.Text == " JOIN \"Author\" ON (\"Book\".\"AuthorId\" = \"Author\".\"Id\")" &&
            resolved.Constraint is { Constraint: RelationJoinConstraint.Key, Keys.Length: 1 },
            "Foreign-key metadata must resolve both relation identities and generate the correct ON predicate.");
        QueryValidator.Validate(Sql.Select(AuthorId).From(AuthorTable).JoinOnKey(Book, foreign).Node);
        Reject(() => select.JoinOnKey(AuthorTable), "KORM-QUERY-002");
        Reject(() => select.JoinOnKey(AuthorTable, foreign, foreign), "KORM-QUERY-002");
        var authorAlias = AuthorTable.As("author_alias");
        var aliasedJoin = (SelectNode)select.JoinOnKey(authorAlias, foreign).Node;
        QueryValidator.Validate(aliasedJoin);
        Expect(aliasedJoin.Joins[0].Constraint?.Predicate is CompareNode { Right: ColumnNode destination } &&
            destination.Relation == authorAlias.Id, "A declared key must bind an aliased right input to its current relation.");
        Reject(() => select.JoinOnKey(Table.Define(Sql.Name("Author")).As("unbound"), foreign), "KORM-QUERY-002");
        var multiple = Sql.ForeignKey(Author, Id).References(AuthorTable, AuthorId, AuthorTable.Column("BookId", SqlTypes.Int32));
        var compound = ((SelectNode)select.JoinOnKey(AuthorTable, multiple).Node).Joins.Single().Constraint!;
        Expect(compound.Keys.Length == 2 && compound.Predicate is JunctionNode { Operation: BooleanKind.And },
            "Compound ON KEY must preserve declared key order and every equality.");
        if (Environment.GetEnvironmentVariable("KORDA_EXPANSION_KEY_SQL") is { } keyPath)
            File.WriteAllText(keyPath, "WITH \"Book\"(\"AuthorId\") AS (VALUES (1), (2)), \"Author\"(\"Id\") AS (VALUES (2), (2)) " +
                "SELECT COUNT(*) FROM \"Book\"" + keyWriter.Text + ";");
        Reject(() => select.JoinUsing(AuthorTable, JoinKind.Left, pair, pair), "KORM-QUERY-002");
        Reject(() => Sql.JoinColumns(Price, AuthorId), "KORM-QUERY-002");
        Reject(() => Sql.Select(AuthorId).From(AuthorTable).JoinUsing(Book, JoinKind.Inner, pair), "KORM-SCOPE-001");
        foreach (var kind in new[]{ JoinKind.NaturalInner, JoinKind.NaturalLeft, JoinKind.NaturalRight, JoinKind.NaturalFull, JoinKind.Cross })
        {
            Reject(() => select.Join(AuthorTable, Sql.True(), kind), "KORM-QUERY-002");
            if (kind == JoinKind.Cross) continue;
            var natural = select.NaturalJoin(AuthorTable, kind);
            QueryValidator.Validate(natural.Node);
            var writer = new JoinWriter(Sqlite);
            var node = ((SelectNode)natural.Node).Joins.Single();
            JoinClauseWriter.Write(node, writer);
            Expect(writer.Text.StartsWith(" NATURAL ", StringComparison.Ordinal), "Natural join carried an ON clause.");
            if (kind == JoinKind.NaturalFull) Reject(() => JoinClauseWriter.Write(node, new JoinWriter(Maria)), "KORM-DIALECT-001");
        }
        if (Environment.GetEnvironmentVariable("KORDA_EXPANSION_JOIN_SQL") is { } path)
            File.WriteAllText(path, "WITH \"Book\"(\"Id\") AS (VALUES (1), (2)), \"Author\"(\"Id\") AS (VALUES (2), (2)) " +
                "SELECT \"Book\".\"Id\", COUNT(\"Author\".\"Id\") FROM \"Book\"" + output.Text + " GROUP BY \"Book\".\"Id\" ORDER BY 1;");
    }

    private sealed class JoinWriter(SqlProfile profile) : ISqlWriter
    {
        private readonly System.Text.StringBuilder text = new();
        internal string Text => text.ToString();
        public SqlProfile Profile => profile;
        public void Write(string value) => text.Append(value);
        public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
        public void Visit(SqlNode child, int precedence)
        {
            switch (child)
            {
                case TableNode table: Write(Quote(table.Name)); break;
                case ColumnNode column:
                    Write(Quote(column.Relation == Book.Id ? Book.Node.Name : AuthorTable.Node.Name));
                    Write("."); Write(Quote(column.Name)); break;
                case CompareNode { Comparison: ComparisonKind.Eq } eq:
                    Write("("); Visit(eq.Left, 0); Write(" = "); Visit(eq.Right, 0); Write(")"); break;
                default: throw new InvalidOperationException();
            }
        }
        public void VisitCore(SqlNode child, int precedence) => Visit(child, precedence);
        public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint) => throw new InvalidOperationException();
    }

    static void TableFunctions()
    {
        var series = Sql.GenerateSeries(3, -1, -2).WithOrdinality().As("Series", "value", "position");
        var value = series.Column("value", SqlTypes.Int32);
        var ordinal = series.Column("position", SqlTypes.Int64);
        QueryValidator.Validate(Sql.Select(value, ordinal).From(series).Node);
        Reject(() => series.Column("position", SqlTypes.Int32), "KORM-QUERY-002");
        Reject(() => series.WithOrdinality(), "KORM-QUERY-002");
        Reject(() => series.As("same", "a", "a"), "KORM-SCOPE-002");
        var correlated = Sql.GenerateSeries(Id, 5);
        Reject(() => QueryValidator.Validate(Sql.Select(Id).From(Book).CrossJoin(correlated).Node), "KORM-SCOPE-001");
        QueryValidator.Validate(Sql.Select(Id).From(Book).CrossJoin(correlated.Lateral()).Node);

        var writer = new SeriesWriter(Pg);
        Expect(ExpansionSqlWriter.TryWrite(series.Node, writer, 0, ExpansionCatalog.Describe(Pg)) &&
            writer.Slots.SequenceEqual(series.Node.Arguments.Cast<ParameterNode>().Select(p => p.Slot)),
            "Series arguments lost physical parameter occurrence order.");
        Expect(writer.Text == "pg_catalog.generate_series($1, $2, $3) WITH ORDINALITY AS \"Series\"(\"value\", \"position\")",
            "Unexpected series table or alias syntax.");
        if (Environment.GetEnvironmentVariable("KORDA_EXPANSION_SERIES_SQL") is { } path)
            File.WriteAllText(path, "PREPARE seq(int,int,int) AS SELECT value, position FROM " + writer.Text +
                " ORDER BY position; EXECUTE seq(3,-1,-2); EXECUTE seq(9,1,1); EXECUTE seq(2,2,1);");
        var stepped = new SeriesWriter(Sqlite);
        Expect(TableFunctionWriter.TryWrite(series.Node, stepped) &&
            stepped.Slots.SequenceEqual(series.Node.Arguments.Cast<ParameterNode>().Select(p => p.Slot)),
            "SQLite recursive series must visit the lower bound, upper bound and signed step in source order.");
        Reject(() => TableFunctionWriter.TryWrite(correlated.Node, new SeriesWriter(Sqlite)), "KORM-DIALECT-001");

        var repeated = Sql.Value(1, SqlTypes.Int32);
        var sequence = Sql.GenerateSeries(repeated, repeated).WithOrdinality().As("sequence", "item", "position");
        var sqlite = new SeriesWriter(Sqlite);
        TableFunctionWriter.TryWrite(sequence.Node, sqlite);
        Expect(sqlite.Slots.Count == 2 && sqlite.Slots[0] == sqlite.Slots[1], "SQLite bounds must retain both occurrences of the same logical parameter.");
        var document = Sql.Value("[]", SqlTypes.Text);
        var rootPath = Sql.Value("$", SqlTypes.Text);
        var tree = Sql.JsonTree(document, rootPath).As("tree");
        Expect(tree.Shape.Columns.Length == 5 && tree.Column("parent", SqlTypes.NullableInt64).Type == SqlTypes.NullableInt64,
            "The JSON tree must preserve the nullable parent and statically typed metadata.");
        var scalar = new SeriesWriter(Sqlite);
        TableFunctionWriter.TryWrite(tree.Node, scalar);
        Reject(() => TableFunctionWriter.TryWrite(tree.WithOrdinality().Node, new SeriesWriter(Sqlite)), "KORM-DIALECT-001");
        Reject(() => TableFunctionWriter.TryWrite(tree.Node, new SeriesWriter(Pg)), "KORM-DIALECT-001");
        var jsonColumn = Book.Column("document", SqlTypes.Text);
        var each = Sql.JsonEach(jsonColumn).As("entry");
        var sibling = new SeriesWriter(Sqlite);
        TableFunctionWriter.TryWrite(each.Node, sibling);
        if (Environment.GetEnvironmentVariable("KORDA_EXPANSION_SQLITE_TABLES") is { } directory)
        {
            var independent = new SeriesWriter(Sqlite);
            TableFunctionWriter.TryWrite(Sql.GenerateSeries(0, 0).WithOrdinality().As("sequence", "item", "position").Node, independent);
            Expect(independent.Slots.Distinct().Count() == 2, "The boundary execution fixture must bind independent inputs.");
            File.WriteAllText(Path.Combine(directory, "series.sql"), "SELECT item, position FROM " + independent.Text + " ORDER BY position");
            File.WriteAllText(Path.Combine(directory, "tree.sql"), "SELECT type, fullkey FROM " + scalar.Text + " ORDER BY id");
            File.WriteAllText(Path.Combine(directory, "each.sql"), "SELECT Book.Id, entry.type FROM Book CROSS JOIN " + sibling.Text + " ORDER BY Book.Id, entry.id");
        }

        var integers = Sql.ArrayType(SqlTypes.Int32);
        var input = Sql.Array(integers, Sql.Value(2, SqlTypes.Int32));
        var table = Sql.Unnest(integers, input).WithOrdinality();
        Expect(table.Shape.Columns.Length == 2 && table.Column("unnest", SqlTypes.Int32).Type == SqlTypes.Int32,
            "UNNEST did not retain element and ordinal types.");
        var any = Sql.ArrayAnyMatch(integers, input, Sql.Lambda("x", SqlTypes.Int32, x => x.Gt(0)));
        var lowered = Before(any.Node, Pg);
        Expect(lowered is ScalarSubqueryNode && ReferenceEquals(lowered, Before(lowered, Pg)),
            "Array match must lower in the shared before-dialect stage exactly once.");
        Reject(() => Before(any.Node, Sqlite), "KORM-DIALECT-001");
    }

    private sealed class SeriesWriter(SqlProfile profile) : ISqlWriter
    {
        private readonly System.Text.StringBuilder text = new();
        internal string Text => text.ToString();
        internal List<SlotId> Slots { get; } = [];
        public SqlProfile Profile => profile;
        public void Write(string value) => text.Append(value);
        public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
        public void Visit(SqlNode node, int precedence)
        {
            if (node is ColumnNode c) { Write(Quote(c.Name)); return; }
            var p = (ParameterNode)node;
            Write(NextParameter(p.Slot, -1, p.Type, ParameterValueConstraint.None));
        }
        public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
        {
            Slots.Add(slot);
            return (profile.Family == DatabaseFamily.Sqlite ? "?" : "$") + Slots.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
    }

    static void StarAndPaging()
    {
        IField[] columns = [Id, Author, Price];
        var all = Book.Asterisk(columns);
        columns[0] = Price;
        var reduced = Sql.Select(all.Except(Author)).From(Book);
        Expect(reduced.Projection.Shape.Columns.Select(c => c.Alias).SequenceEqual(["Id", "Price"]),
            "Star exclusion must preserve declaration order and snapshot identity.");
        Reject(() => all.Except(AuthorId), "KORM-SCOPE-001");
        Reject(() => Sql.Select(Sql.Asterisk()), "KORM-QUERY-002");
        var sorted = Sql.Select(Id).From(Book).OrderBy(Price.Desc(), Id.Asc());
        var cursor = sorted.SeekAfter(Sql.Value(10, SqlTypes.Int32), Sql.Value(11, SqlTypes.Int32));
        var original = (SelectNode)cursor.Node;
        var range = (SelectNode)Before(original, Sqlite);
        var keys = original.Seek!.Keys;
        Expect(range.Seek is null && range.OrderBy.SequenceEqual(original.OrderBy) &&
            range.Where is CaseNode { CaseKind: CaseKind.Searched, Operand: null, Else: TruthNode { Value: false },
                Branches: [var priceAfter, var priceDifferent, var idAfter, var idDifferent] } &&
            TestsKey(priceAfter, priceDifferent, ComparisonKind.Lt, Price.Node, keys[0]) &&
            TestsKey(idAfter, idDifferent, ComparisonKind.Gt, Id.Node, keys[1]),
            "SQLite seek must compare price descending then id ascending, stop on a difference and exclude an equal cursor.");
        var pgRange = (SelectNode)Before(original, Pg);
        Expect(pgRange.Where is JunctionNode { Operation: BooleanKind.Or } && pgRange.Seek is null &&
            pgRange.OrderBy.SequenceEqual(original.OrderBy), "PostgreSQL must preserve its ordered lexicographic predicate.");

        static bool TestsKey(CaseBranchNode after, CaseBranchNode different, ComparisonKind direction, SqlNode field, SqlNode key) =>
            after.Result is TruthNode { Value: true } && after.Test is JunctionNode
                { Operation: BooleanKind.Or, Right: CompareNode cmp } &&
            cmp.Comparison == direction && cmp.Left == field && cmp.Right == key &&
            different.Result is TruthNode { Value: false } && different.Test is NotNode
                { Expression: CompareNode { Comparison: ComparisonKind.IsNotDistinctFrom } equal } &&
            equal.Left == field && equal.Right == key;
        QueryValidator.Validate(range);
        Reject(() => Before(cursor.OrderBy(Id.Asc()).Node, Sqlite), "KORM-QUERY-002");
        Reject(() => sorted.SeekBefore(Price), "KORM-QUERY-002");
        var grouped = Sql.Select(Id).From(Book).Distinct().OrderBy(Id.Asc()).SeekBefore(Sql.Value(3, SqlTypes.Int32)).Limit(2);
        var groupedRange = (SelectNode)Before(grouped.Node, Pg);
        Expect(groupedRange.From is DerivedTableNode { Query: SelectNode { Distinct.Kind: SelectDistinctKind.Distinct } }
            && groupedRange.Where is not null && groupedRange.Limit is not null,
            "A seek cannot move below duplicate elimination.");
        QueryValidator.Validate(groupedRange);
        var set = Sql.Select(Id).From(Book).Union(Sql.Select(AuthorId).From(AuthorTable)).OrderBy(Id.Asc());
        var setRange = (SelectNode)Before(set.SeekAfter(Sql.Value(1, SqlTypes.Int32)).Node, Pg);
        Expect(setRange.From is DerivedTableNode { Query: SetNode }, "A compound cursor must page the set result.");
        QueryValidator.Validate(setRange);
    }

    static void CorrelatedAndSeekValues()
    {
        var left = Sql.Select(Id).From(Book).Limit(1);
        var right = Sql.Select(AuthorId).From(AuthorTable).Limit(1);
        var plain = left.Compare(ComparisonKind.Eq, right);
        Expect(plain.Node is CompareNode { Left: ScalarSubqueryNode l, Right: ScalarSubqueryNode r } &&
            l.ResultType == SqlTypes.NullableInt32.Descriptor && r.ResultType == l.ResultType,
            "An empty scalar query must contribute nullable operands on both sides of a comparison.");
        QueryValidator.Validate(Sql.Select(Sql.Literal(1, SqlTypes.Int32)).Where(plain).Node);
        var quantified = left.Compare(ComparisonKind.Gt, Sql.Any(right));
        Expect(quantified.Node is QuantifiedComparisonNode { Source: ComparisonSource.Query, Left: ScalarSubqueryNode },
            "A scalar SELECT with ANY must retain both original query boundaries.");
        Expect(left.Compare(ComparisonKind.Ge, Id).Node is CompareNode { Left: ScalarSubqueryNode, Right: ColumnNode },
            "A typed field must retain its original correlation identity.");
        Reject(() => new QueryScalarWriter(Sqlite).Visit(Sql.Scalar(Sql.Select(Id).From(Book)).Node, 0), "KORM-DIALECT-006");
        var expected = Sql.Scalar(right.LimitLiteral(1));
        var writer = new QueryScalarWriter(Sqlite);
        writer.Visit(expected.Node, 0);
        Expect(writer.Text == "(SELECT 1)", "The scalar must produce one parenthesized SQL subquery.");
        var exists = new QueryScalarWriter(Pg);
        exists.Visit(Sql.Exists(left).Node, 0);
        Expect(exists.Text == "EXISTS (SELECT 1)", "EXISTS must preserve its query grouping.");

        var record = new DynamicRecord(left.Projection.Shape, [DynamicCells.Create(SqlTypes.Int32, 12)]);
        var wrong = new DynamicRecord(Sql.Project<long>(Sql.Literal(12L, SqlTypes.Int64)).Shape, [DynamicCells.Create(SqlTypes.Int64, 12L)]);
        Expect(left.Compare(ComparisonKind.Eq, record).Node is CompareNode { Left: ScalarSubqueryNode, Right: ParameterNode }, "A record comparison must capture its one typed cell.");
        Reject(() => left.Compare(ComparisonKind.Eq, wrong), "KORM-MAP-002");
        Expect(left.In(record, record).Node is PredicateNode { Arguments.Length: 3 }, "Each record contributes one scalar membership operand.");
        Expect(left.NotIn(Array.Empty<DynamicRecord>()).Node is TruthNode { Value: true }, "Empty NOT IN returns TRUE.");
        var listed = new QueryScalarWriter(Sqlite);
        listed.Visit(left.LimitLiteral(1).NotIn(right).Node, 0);
        Expect(listed.Text == "((SELECT 1) NOT IN (SELECT 1))", "Scalar subquery and membership brackets were lost.");
        if (Environment.GetEnvironmentVariable("KORDA_EXPANSION_SQLITE_TABLES") is { } directory)
            File.WriteAllText(Path.Combine(directory, "query-membership.sql"), "SELECT " + listed.Text);
        var page = Sql.Select(Id, Price).From(Book).OrderBy(Id.Asc(), Price.Desc());
        var sought = page.SeekAfter(2, 4);
        var keys = ((SelectNode)sought.Node).Seek!.Keys;
        Expect(keys is [ParameterNode a, ParameterNode b] && a.Slot != b.Slot, "Raw cursor components need distinct captured slots.");
        var mixed = page.SeekBefore(2, Id);
        Expect(((SelectNode)mixed.Node).Seek!.Keys[1] == Id.Node, "A typed field cannot become an erased CLR capture.");
        Reject(() => page.SeekAfter("2", "4"), "KORM-QUERY-002");
        Reject(() => page.SeekValues(false, 2), "KORM-QUERY-002");
        var dynamic = page.SeekValues(false, 2, 4);
        Expect(((SelectNode)dynamic.Node).Seek!.Keys.Length == 2, "Runtime-degree cursor must consume the declared order.");
        var unprojected = Sql.Select(Id).From(Book).OrderBy(Price.Asc());
        Expect(((SelectNode)unprojected.SeekAfter(3).Node).Seek!.Keys[0] is ParameterNode, "Nonprojected predefined order type should bind.");
        Reject(() => unprojected.SeekValues(false, 3), "KORM-TYPE-003");
    }

    private sealed class QueryScalarWriter(SqlProfile profile) : ISqlWriter
    {
        private readonly System.Text.StringBuilder text = new();
        public SqlProfile Profile => profile;
        internal string Text => text.ToString();
        public void Write(string value) => text.Append(value);
        public void Visit(SqlNode node, int precedence)
        {
            if (node is QueryNode) Write("SELECT 1");
            else if (!ExpansionSqlWriter.TryWrite(node, this, precedence, ExpansionCatalog.Describe(profile))) throw new InvalidOperationException();
        }
        public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
        public string Quote(SqlName name) => throw new InvalidOperationException();
        public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint) => throw new InvalidOperationException();
    }

    static void Quantifiers()
    {
        var right = Sql.Select(Price).From(Book);
        var predicate = AuthorId.Gt(Sql.Any(right));
        var scalar = (ScalarSubqueryNode)Before(predicate.Node, Sqlite);
        var select = (SelectNode)scalar.Query;
        var relation = (DerivedTableNode)select.From!;
        var compare = (SelectNode)relation.Query;
        Expect(compare.Projection.Single().Expression is CompareNode { Comparison: ComparisonKind.Gt } &&
            compare.From is DerivedTableNode d && ReferenceEquals(right.Node, d.Query),
            "Quantification must use one RHS and one comparison stream.");
        foreach (bool any in new[] { true,false })
        {
            var test = any ? AuthorId.Gt(Sql.Any(right)) : AuthorId.Gt(Sql.All(right));
            var reduced = (SelectNode)((ScalarSubqueryNode)Before(test.Node, Sqlite)).Query;
            foreach (bool?[] cases in new bool?[][] { [], [true], [false], [null], [true,null], [false,null], [true,false,null] })
            {
                bool? want = cases.Contains(any) ? any : cases.Contains(null) ? null : !any;
                object? actual = Eval(reduced.Projection[0].Expression, cases, null);
                Expect(Equals(actual, want), "ANY/ALL lost UNKNOWN or the empty-set identity.");
            }
        }
        var simple = right.Where(Author.Eq(AuthorId));
        var mariadb = (SelectNode)((ScalarSubqueryNode)Before(AuthorId.Eq(Sql.All(simple)).Node, Maria)).Query;
        Expect(mariadb.From is TableNode && mariadb.Where is CompareNode, "MariaDB correlation must remain in the aggregate SELECT.");
        Reject(() => Before(AuthorId.Eq(Sql.All(simple.Limit(1))).Node, Maria), "KORM-DIALECT-001");
    }

    // Evaluate only the scalar aggregation generated by quantified reduction
    // over a supplied stream of SQL comparison results (true/false/unknown).
    static object? Eval(SqlNode node, bool?[] stream, bool? cell) => node switch
    {
        ColumnNode => cell,
        LiteralNode { Value: TypedLiteral.BooleanValue b } => b.Value,
        LiteralNode { Value: TypedLiteral.IntegerValue i } => i.Value,
        LiteralNode { Value: TypedLiteral.NullValue } => null,
        NotNode n => !(bool?)Eval(n.Expression, stream, cell),
        CompareNode c => Equals(Eval(c.Left, stream, cell), Eval(c.Right, stream, cell)),
        CaseNode c => Eval(c.Branches.FirstOrDefault(b => Eval(b.Test, stream, cell) is true)?.Result ?? c.Else!, stream, cell),
        FunctionNode { Function: FunctionId.Coalesce } f => f.Arguments.Select(a => Eval(a, stream, cell)).FirstOrDefault(v => v is not null),
        FunctionNode { Function: FunctionId.Max } f => stream.Select(c => (long?)Eval(f.Arguments.Single(), stream, c)).Max(),
        _ => throw new Exception($"Unexpected generated scalar {node.Kind}")
    };

    static void ProfileAndStages()
    {
        var caps = ExpansionCatalog.Describe(Sqlite);
        Reject(() => ExpansionLowering.AfterDialect(new TruthNode(true), Pg, caps), "KORM-DIALECT-001");
        Reject(() => ExpansionLowering.BeforeDialect(new TruthNode(true), Sqlite, caps with { CatalogHash = "0" }), "KORM-DIALECT-001");
        var changed = caps.Entries.Select(row => row.OperationId == "comparison.quantified" ?
            row with { State = SqlCapabilityState.Native, Phase = ExpansionPhase.None, LoweringRuleId = null } : row).ToImmutableArray();
        var wrong = new DialectCapabilitySet(caps.CatalogHash, caps.RulesVersion, Sqlite, changed);
        Reject(() => ExpansionLowering.BeforeDialect(new TruthNode(true), Sqlite, wrong), "KORM-DIALECT-001");
        var frame = ExpansionCatalog.Describe(Maria).Require("window.frame", "direct-offset");
        Expect(frame.State == SqlCapabilityState.Native && frame.Transport == CommandTransportRequirement.MySqlConnectorText,
            "The MariaDB direct frame offset requires the fixed MySqlConnector text protocol.");
        Reject(() => ExpansionCatalog.Describe(Maria with { Settings = Maria.Settings.Remove("command_transport") }), "KORM-DIALECT-001");
        var filtered = new AggregateCallNode(AggregateId.Count, [], false, new TruthNode(false), [], SqlTypes.Int64.Descriptor, null);
        var filterRule = caps.Require("aggregate.filter", "null-ignoring") with
        {
            State = SqlCapabilityState.Emulated, Phase = ExpansionPhase.BeforeDialect, LoweringRuleId = "aggregate.filter.case"
        };
        var filterCaps = new DialectCapabilitySet(caps.CatalogHash, caps.RulesVersion, Sqlite, [filterRule]);
        Expect(ReferenceEquals(filtered, AggregateFilterLowering.LowerFilter(filtered, Sqlite, caps, ExpansionPhase.BeforeDialect)) &&
            AggregateFilterLowering.LowerFilter(filtered, Sqlite, filterCaps, ExpansionPhase.BeforeDialect)
                is AggregateCallNode { Filter: null, Arguments: [CaseNode] },
            "The same SQLite aggregate must follow the selected native or CASE capability.");
        var lower = ExpansionLowering.BeforeDialect(filtered, Maria, ExpansionCatalog.Describe(Maria));
        Expect(lower is AggregateCallNode { Filter: null, Arguments.Length: 1 } a && a.Arguments[0] is CaseNode,
            "MySQL-family FILTER must lower to an operand CASE.");
        var trace = new List<string>();
        var post = ExpansionLowering.AfterDialect(filtered, Maria, ExpansionCatalog.Describe(Maria), trace.Add);
        Expect(post is AggregateCallNode { Filter: null }, "A dialect-emitted FILTER did not reach the finite after-pass.");
        Expect(ReferenceEquals(ExpansionLowering.AfterDialect(post, Maria, ExpansionCatalog.Describe(Maria), trace.Add),post),
            "A completed post-dialect expansion was applied again.");
        Expect(trace.SequenceEqual(["aggregate.filter.case"]), "Only the actual FILTER replacement is reported");
    }

    private sealed class LockWriter(SqlProfile profile) : ISqlWriter
    {
        private readonly System.Text.StringBuilder buffer = new();
        public SqlProfile Profile => profile;
        internal string Text => buffer.ToString();
        public void Write(string sql) => buffer.Append(sql);
        public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
        public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint) => throw new InvalidOperationException("WAIT cannot allocate a parameter.");
        public void Visit(SqlNode child, int precedence) => throw new InvalidOperationException();
        public void VisitCore(SqlNode child, int precedence) => throw new InvalidOperationException();
    }
}
