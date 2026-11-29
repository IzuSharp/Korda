using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
#if JOIN_SOURCE_CALLS
JoinSourceCalls.Verify();
#endif
var a = Table.Define(Sql.Name("ja"));
var b = Table.Define(Sql.Name("jb"));
var c = Table.Define(Sql.Name("jc"));
var x = a.Column("id", SqlTypes.Int32);
var y = b.Column("id", SqlTypes.Int32);
var z = c.Column("id", SqlTypes.Int32);
a = a.WithColumns(x); b = b.WithColumns(y); c = c.WithColumns(z);
var bc = b.InnerJoin(c).On(y.Eq(z));
var group = a.LeftOuterJoin(bc).On(x.Eq(y));
var grouped = Sql.Select(x.As("x"), y.Nullable().As("y"), z.Nullable().As("z")).From(group);
var flat = Sql.Select(x.As("x"), y.As("y"), z.As("z")).From(a).LeftJoin(b).On(x.Eq(y)).InnerJoin(c).On(y.Eq(z));
var alias = group.As("wrapped", Sql.Project<int>(x.As("only_x")));
var scoped = Sql.Select(alias.Column("only_x", SqlTypes.Int32)).From(alias);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(y).From(alias).Node));
Reject("KORM-SCOPE-002", () => QueryValidator.Validate(Sql.Select(x).From(a.InnerJoin(a).On(Sql.True())).Node));
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(x).From(a.LeftJoin(b.InnerJoin(c).On(x.Eq(z))).On(Sql.True())).Node));
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(y).From(a.LeftSemiJoin(b).On(x.Eq(y))).Node));
var joined = Sql.Select(x).From(a).InnerJoin(b).On(x.Eq(y));
TableLike absent = Sql.NoPath();
var dropped = x.Eq(Sql.Value(91));
var missingOn = joined.LeftJoin(absent).On(dropped).And(dropped).Or(dropped);
var missingKey = Sql.Select(x).From(a).Join(absent).OnKey();
var missingUsing = Sql.Select(x).From(absent).InnerJoin(a).Using();
var keptGroup = a.Join(b).On(x.Eq(y));
var missingGroup = keptGroup.LeftJoin(absent).OnKeyFields().WithPartitionBy2([Sql.Value(7)]).And(dropped);
var presentAgain = Sql.Select(x).From(missingGroup).InnerJoin(c).On(x.Eq(z));
var emptyPair = Sql.Select(Sql.Literal(9)).From(absent.Join(Sql.NoTable()).Using().Or(dropped));
var mixedFrom = Sql.Select(x).From(new List<TableLike> { absent, a, Sql.NoTable() });
var direct = joined.Join(absent, dropped).And(dropped);
var withCaptured = Sql.Select(Sql.Value(15).As("n")).AsTable("values_side");
var remaining = absent.LeftJoin(withCaptured).On(dropped);
if (!ReferenceEquals(remaining.Node, withCaptured.Node) || remaining.Id != withCaptured.Id ||
    !ReferenceEquals(remaining.Captured, withCaptured.Captured) ||
    !ReferenceEquals(missingGroup.Node, keptGroup.Node) ||
    !ReferenceEquals(missingOn.Node, joined.Node) || !ReferenceEquals(direct.Node, joined.Node) ||
    missingOn.Captured != ParameterValues.Empty || missingGroup.Captured != ParameterValues.Empty ||
    missingKey.Node is not SelectNode { From: TableNode, Joins.Length: 0 } ||
    missingUsing.Node is not SelectNode { From: TableNode, Joins.Length: 0 } ||
    emptyPair.Node is not SelectNode { From: null, Joins.Length: 0 })
    throw new InvalidOperationException("Optional path leaked qualifications, ignored a real source or changed its identity.");
Reject("KORM-QUERY-002", () => missingGroup.GetTable1());
Reject("KORM-QUERY-002", () => Sql.Select(x).From(a).InnerJoin(c).OnKey());
var completed = a.Join(b).Complete();
if (completed.Group.Join.On is null) throw new InvalidOperationException("Missing ON TRUE for optional inner join.");
var extended = joined.AndNot(x.Eq(Sql.Literal(2))).OrExists(Sql.Select(Sql.Literal(1)).Where(Sql.False()));
Reject("KORM-QUERY-002", () => Sql.Select(x).From(a).Join(bc).Using(Sql.JoinColumns(x, y)));
var common = b.Join(c).Using(Sql.JoinColumns(y, z));
var groupedUsing = Sql.Select(x).From(a).Join(common).Using(Sql.JoinColumns(x, y));
var filtered = Sql.Select(x).From(a.LeftJoin(b).On(x.Eq(y)).And(Sql.False())).Where(y.IsNull());
var memo = Sql.Value(42);
var captured = a.Join(b).On(x.Eq(memo)).Or(y.Eq(memo));
if (QueryExpressions.CapturedSlots(captured.Node).Distinct().Count() != 1)
    throw new InvalidOperationException("Repeated captured operands must retain one parameter slot.");

var skills = Table.Define(Sql.Name("skills")).As("__korda_dividend");
var worker = skills.Column("worker", SqlTypes.NullableInt32);
var skill = skills.Column("skill", SqlTypes.NullableInt32);
var need = Table.Define(Sql.Name("needed"));
var required = need.Column("skill", SqlTypes.NullableInt32);
var div = skills.DivideBy(need).On(skill.Eq(required));
var quotient = div.Returning("quotient", Sql.Project<int?>(worker.As("worker")));
var emptyNeed = Sql.Select(required).From(need).Where(Sql.False()).AsTable("no_need");
var emptyDivision = skills.DivideBy(emptyNeed).On(skill.Eq(emptyNeed.Column("skill", SqlTypes.NullableInt32)))
    .Returning("q_empty", [worker]);
var impossible = div.And(Sql.False()).Returning("q_none", [worker]);
var oneRow = Sql.Select(Sql.Literal(1));
var noRows = oneRow.Where(Sql.False());
var layeredDivision = div.Or(Sql.False()).AndNot(Sql.False()).OrNot(Sql.True())
    .AndExists(oneRow).OrExists(noRows).AndNotExists(noRows).OrNotExists(oneRow)
    .Returning("layered_quotient", [worker]);
var sameName = Sql.JoinColumns(x, y);
if (sameName.Left.Relation != a.Id || sameName.Right.Relation != b.Id)
    throw new InvalidOperationException("The typed USING pair changed relation order.");
Reject("KORM-QUERY-002", () => Sql.JoinColumns(x, x));
Reject("KORM-QUERY-002", () => Sql.JoinColumns(x, b.Column("other", SqlTypes.Int32)));
var key = Sql.ForeignKey(y).References(a, x);
var endpoint = new JoinPath(b, key);
if (!ReferenceEquals(endpoint.Endpoint, b)) throw new InvalidOperationException("Join path lost its endpoint identity.");
var inverse = key.Inverse();
if (!ReferenceEquals(key, inverse.GetForeignKey()) || inverse.GetForeignKeyFields() is not [var field] ||
    !QueryExpressions.Equivalent(field.AsField(SqlTypes.Int32).Node, y.Node) ||
    ReferenceEquals(inverse.GetForeignKeyFieldsArray(), inverse.GetForeignKeyFieldsArray()))
    throw new InvalidOperationException("Inverse key did not preserve the child identity and array ownership.");
var aliasedB = b.As("child");
var byPath = Sql.Select(x).From(a).InnerJoin(new JoinPath(aliasedB, key));
var byKeyFields = Sql.Select(x).From(a).AddJoinOnKeyFields(new JoinPath(aliasedB, key), JoinKind.Inner,
    aliasedB.Column("id", SqlTypes.Int32));
var changed = captured.WithOn(x.Eq(y));
if (changed.GetOn() is null || changed.GetHint() is not null || !changed.GetUsing().IsEmpty ||
    QueryExpressions.CapturedSlots(changed.Node).Any() || !ReferenceEquals(changed.Captured.SelectCaptured(QueryExpressions.CapturedSlots(memo.Node)), ParameterValues.Empty) ||
    changed.GetTable1().Id != a.Id || changed.GetTable2().Id != b.Id ||
    changed.WithUsing([Sql.JoinColumns(x,y)]).GetUsing().Length != 1)
    throw new InvalidOperationException("Rebuilt join lost its sources, qualification, or captured-value ownership.");
var partitioned = a.LeftJoin(b).On(x.Eq(y)).WithPartitionBy2([y]);
if (partitioned.GetPartitionBy2().Length != 1 || !partitioned.WithPartitionBy2([]).GetPartitionBy2().IsEmpty ||
    !partitioned.GetPartitionBy1().IsEmpty) throw new InvalidOperationException("Partition operands changed.");
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(x).From(partitioned.WithPartitionBy2([x])).Node));
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(x).From(changed.WithTable2(c)).Node));
if (JoinKind.Inner.ToSql() != "join" || JoinKind.Inner.ToKeyword(true).Text != "inner join" ||
    JoinKind.NaturalFull.ToKeyword(false).Text != "natural full join" || JoinKind.NaturalFull.ToKeyword().Text != "natural full outer join" ||
    JoinKind.LateralLeft.Qualified() || !JoinKind.LateralLeft.Correlated() || !JoinKind.LeftSemi.Qualified())
    throw new InvalidOperationException("Join grammar metadata changed.");
var inventory = Table.Define(Sql.Name("skills"));
var workerId = inventory.Column("worker", SqlTypes.NullableInt32);
var skillId = inventory.Column("skill", SqlTypes.NullableInt32);
inventory = inventory.WithColumns(workerId, skillId);
var prefix = new[] { Sql.Name("person") };
var renamed = inventory.As(Sql.Name("ignored", "people"), prefix);
prefix[0] = Sql.Name("changed");
var namedJoin = a.LeftJoin(c).On(x.Eq(z)).AsTable("ac", "left_id", "right_id");
Reject("KORM-QUERY-002", () => namedJoin.Column("right_id", SqlTypes.Int32));
var originalTable = Table.Define(Sql.Name("ja"), [new TableKeyDefinition(["id"], true, true)]);
var earlyAlias = originalTable.As("early");
var lateDeclaration = earlyAlias.WithColumns(earlyAlias.Column("id", SqlTypes.Int32)).WithFinalRowImage(true, false);
var secondAlias = lateDeclaration.AsTable("later", "renamed").AsTable("latest", "again");
if (secondAlias.GetAliased() is not Table restored || restored.Id != originalTable.Id ||
    restored.Node.DeclaredColumns is not [{ Name.Segments: ["id"] } col] || col.Relation != originalTable.Id ||
    restored.Node.Keys.Length != 1 || !restored.Node.InsertImageIsFinal || !originalTable.Node.DeclaredColumns.IsEmpty)
    throw new InvalidOperationException("Aliasing lost the updated physical declaration or mutated the original snapshot.");
Reject("KORM-QUERY-002", () => earlyAlias.AsTable("unchanged", "name"));
var filteredGroup = a.LeftJoin(c).On(x.Eq(z)).Where(z.IsNull()).Where(x.Eq(Sql.Literal(1)));
var afterFilter = Sql.Select(x.As("left_id"), z.Nullable().As("right_id")).From(filteredGroup);
var outerFilter = Sql.Select(y.As("id"), x.Nullable().As("left_id"), z.Nullable().As("right_id"))
    .From(b).LeftJoin(filteredGroup).On(y.Eq(x));
var namedFiltered = filteredGroup.AsTable("filtered", "left_id", "right_id");
var filteredAlias = Sql.Select(namedFiltered.Column("left_id", SqlTypes.Int32),
    namedFiltered.Column("right_id", SqlTypes.NullableInt32)).From(namedFiltered);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(x).From(a.InnerJoin(c).On(x.Eq(z)).Where(y.Eq(1))).Node));
Reject("KORM-QUERY-002", () => filteredGroup.Column("id", SqlTypes.Int32));
var uniqueFiltered = a.LeftJoin(inventory).On(x.Nullable().Eq(workerId)).Where(x.Eq(Sql.Literal(2)));
_ = uniqueFiltered.Column("id", SqlTypes.Int32);
_ = uniqueFiltered.Column("skill", SqlTypes.NullableInt32);
var runtimeTypes = new SqlTypeDescriptor[] { Sql.JsonType.Descriptor, Sql.JsonbType.Descriptor, Sql.ArrayType(SqlTypes.Int32).Type.Descriptor,
    Sql.ArrayType(Sql.JsonType).Type.Descriptor, SqlXml.Type.Descriptor,
    new(new("pg.tid"), typeof(SqlTupleId), SqlNullability.NonNull, new()), SqlTypes.Binary.Descriptor };
foreach (var type in runtimeTypes)
{
    var metadata = SqlTypeDescriptor.FromMetadata(type.Id, type.ClrIdentity, type.Nullability, type.Facets);
    if (SqlSemanticBuilder.OuterJoinColumn(type) != SqlSemanticBuilder.OuterJoinColumn(metadata))
        throw new InvalidOperationException("The runtime and compiler outer join carrier must match for " + type.Id.Value);
}
var openLeft = Table.Define(Sql.Name("ja"));
var openRight = Table.Define(Sql.Name("jc"));
var openX = openLeft.Column("id", SqlTypes.Int32);
var openZ = openRight.Column("id", SqlTypes.Int32);
var openGroup = openLeft.LeftJoin(openRight).On(openX.Eq(openZ)).Where(openZ.IsNull());
var openResult = Sql.Select(openX.As("left_id"), openZ.Nullable().As("right_id")).From(openGroup);
var observed = new List<string>();
var remapped = renamed.AsTable("again", (column, index) =>
{
    observed.Add(column.Alias);
    return "col_" + index;
});
var originalNames = renamed.AsTable("again_original");
if (!observed.SequenceEqual(["person", "skill"]) || !ReferenceEquals(renamed.GetAliased(), inventory) ||
    !ReferenceEquals(remapped.GetTable(), inventory) || renamed.GetAlias().Segments is not ["people"] ||
    !ReferenceEquals(inventory.AsTable(), inventory) || inventory.Id == renamed.Id ||
    !ReferenceEquals(inventory.As("plain").GetTable(), inventory))
    throw new InvalidOperationException("A table alias lost its source, identity, ordered output or unqualified name.");
Reject("KORM-QUERY-002", () => renamed.Column("person", SqlTypes.Int32));
Reject("KORM-SCOPE-002", () => inventory.As("duplicates", "skill"));
Reject("KORM-QUERY-002", () => Table.Define(Sql.Name("open")).As("unknown", "x"));
Reject("KORM-QUERY-002", () => inventory.As("long", "p", "q", "r"));
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(workerId).From(renamed).Node));
var open = Table.Define(Sql.Name("jb"));
var openId = open.Column("id", SqlTypes.Int32);
var rightFiltered = open.Where(openId.Eq(Sql.Literal(2))).Where(Sql.NoCondition());
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(openId).From(open.Where(x.Eq(openId))).Node));
var flags = Table.Define(Sql.Name("flags"));
var flagId = flags.Column("id", SqlTypes.Int32);
var flagValue = flags.Column("flag", SqlTypes.NullableBoolean);
var filterCapture = open.Where(openId.Eq(memo), openId.Eq(memo));
if (QueryExpressions.CapturedSlots(filterCapture.Node).Distinct().Count() != 1)
    throw new InvalidOperationException("Repeated slots in filtered table changed identity.");
var indexed = Table.Define(Sql.Name("q02_hint"));
var indexField = indexed.Column("id", SqlTypes.Int32);
var indexVariants = new (string Name, Table Table)[]{
    ("use", indexed.UseIndex("PRIMARY")), ("use-join", indexed.UseIndexForJoin("PRIMARY")),
    ("use-order", indexed.UseIndexForOrderBy("PRIMARY")), ("use-group", indexed.UseIndexForGroupBy("PRIMARY")),
    ("force", indexed.ForceIndex("PRIMARY")), ("force-join", indexed.ForceIndexForJoin("PRIMARY")),
    ("force-order", indexed.ForceIndexForOrderBy("PRIMARY")), ("force-group", indexed.ForceIndexForGroupBy("PRIMARY")),
    ("ignore", indexed.IgnoreIndex("PRIMARY")), ("ignore-join", indexed.IgnoreIndexForJoin("PRIMARY")),
    ("ignore-order", indexed.IgnoreIndexForOrderBy("PRIMARY")), ("ignore-group", indexed.IgnoreIndexForGroupBy("PRIMARY"))
};
foreach (var family in new[]{DatabaseFamily.Sqlite, DatabaseFamily.PostgreSql, DatabaseFamily.MySql, DatabaseFamily.MariaDb})
{
    var dir = Path.Combine(args[0], family.ToString());
    Directory.CreateDirectory(dir);
    var semi = b.LeftSemiJoin(c).On(y.Eq(z));
    var anti = b.LeftAntiJoin(c).On(y.Eq(z));
    var rightSemi = Sql.Select(x.As("x"), y.As("y")).From(a.LeftJoin(semi).On(x.Eq(y)));
    var rightAnti = Sql.Select(x.As("x"), y.As("y")).From(a).LeftJoin(anti).On(x.Eq(y));
    Emit("alias-join", Sql.Select(namedJoin.Column("left_id", SqlTypes.Int32), namedJoin.Column("right_id", SqlTypes.NullableInt32)).From(namedJoin).Node);
    Emit("late-physical-alias", Sql.Select(secondAlias.Column("again", SqlTypes.Int32)).From(secondAlias).Node);
    Emit("open-group-filter", openResult.Node);
    Emit("group-local-where", afterFilter.Node);
    Emit("group-where-null-extension", outerFilter.Node);
    Emit("group-where-alias", filteredAlias.Node);
    Emit("alias-prefix", Sql.Select(renamed.Column("person", SqlTypes.NullableInt32), renamed.Column("skill", SqlTypes.NullableInt32)).From(renamed).Node);
    Emit("alias-selector", Sql.Select(remapped.Column("col_0", SqlTypes.NullableInt32), remapped.Column("col_1", SqlTypes.NullableInt32)).From(remapped).Node);
    Emit("alias-reset", Sql.Select(originalNames.Column("worker", SqlTypes.NullableInt32), originalNames.Column("skill", SqlTypes.NullableInt32)).From(originalNames).Node);
    Emit("where-null-extension", Sql.Select(x.As("a_id"), openId.Nullable().As("b_id")).From(a).LeftJoin(rightFiltered).On(x.Eq(openId)).Node);
    Emit("where-empty", Sql.Select(openId).From(open.Where(Array.Empty<Condition>())).Node);
    Emit("where-nullable", Sql.Select(flagId).From(flags.Where(flagValue)).Node);
    var fragmentProfile = new Fixture(family).Profile;
    Emit("where-fragment", Sql.Select(openId).From(open.Where(fragmentProfile, "{0} = {1}", (IField)openId, Sql.Literal(2))).Node);
    Emit("where-exists", Sql.Select(openId).From(open.WhereExists(Sql.Select(z).From(c).Where(z.Eq(openId)))).Node);
    Emit("where-not-exists", Sql.Select(openId).From(open.WhereNotExists(Sql.Select(z).From(c).Where(z.Eq(openId)))).Node);
    Emit("division", Sql.Select(quotient.Column("worker", SqlTypes.NullableInt32)).From(quotient).Node);
    Emit("division-empty", Sql.Select(emptyDivision.Column("worker", SqlTypes.NullableInt32)).From(emptyDivision).Node);
    Emit("division-with-predicates", Sql.Select(layeredDivision.Column("worker", SqlTypes.NullableInt32)).From(layeredDivision).Node);
    Emit("division-impossible", Sql.Select(impossible.Column("worker", SqlTypes.NullableInt32)).From(impossible).Node);
    var inner = Sql.Select(z).From(c).AsTable("ci");
    var correlated = Sql.Select(z).From(c).Where(z.Eq(x)).AsTable("cc");
    var profile = new Fixture(family).Profile;
    var capabilities = ExpansionCatalog.Describe(profile);
    foreach (var id in new[] { "join.divide-start", "join.model-hint.read", "join.model-partition.read-right",
        "join.kind-metadata.correlated", "join.inverse-key.copied-fields", "join.using-column-pair",
        "join.by-kind", "join.stage.full", "join.stage.left-semi", "join.stage.left-anti" })
    {
        var operation = capabilities.Require(id, "default");
        if (operation.State != SqlCapabilityState.Native || !operation.RequiredCodecIds.IsEmpty)
            throw new InvalidOperationException("A typed JOIN model operation acquired an execution requirement: " + id);
    }
    var fragments = Sql.Select(x).From(a).InnerJoin(profile, "jb", "raw_side", Sql.Project<int>(y).Shape)
        .On(profile, "{0} = raw_side.id", SqlTemplatePart.From(x));
    Emit("fragment", fragments.Node);
    Emit("optional-complete", Sql.Select(x).From(completed).Node);
    var requested = Sql.Select(z).From(c).Where(z.Eq(x));
    Emit("typed-exists", Sql.Select(x).From(a).InnerJoin(b).On(x.Eq(y)).AndExists(requested).Node);
    Emit("typed-not-exists", Sql.Select(x).From(a.InnerJoin(b).On(x.Eq(y)).AndNotExists(requested)).Node);
    Emit("named-semi", Sql.Select(x).From(a).LeftSemiJoin(Sql.Name("jc")).On(Sql.True()).Node);
    Emit("fragment-anti", Sql.Select(x).From(a.LeftAntiJoin(Sql.Fragment(profile, "jc"), "member", Sql.Project<int>(z).Shape)
        .On(profile, "{0} = member.id", SqlTemplatePart.From(x))).Node);
    var right = Sql.Select(x.As("x"), z.Nullable().As("z")).From(c).RightOuterJoin(a).On(z.Eq(x));
    Emit("right", right.Node);
    Emit("natural-right", Sql.Select(x).From(c).NaturalRightOuterJoin(a).Node);
    Emit("natural-left", Sql.Select(x).From(a).NaturalLeftOuterJoin(c).Node);
    var full = Sql.Select(x.Nullable().As("x"), z.Nullable().As("z")).From(a).FullOuterJoin(c).On(x.Eq(z));
    var naturalFull = Sql.Select(x.Nullable().As("x"), z.Nullable().As("z")).From(a).NaturalFullOuterJoin(c);
    var straight = Sql.Select(x).From(a).StraightJoin(c).On(x.Eq(z));
    if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
    {
        Reject("KORM-DIALECT-001", () => Emit("full", full.Node));
        Reject("KORM-DIALECT-001", () => Emit("natural-full", naturalFull.Node));
        Emit("straight", straight.Node);
    }
    else
    {
        Emit("full", full.Node);
        Emit("natural-full", naturalFull.Node);
        Reject("KORM-DIALECT-001", () => Emit("straight", straight.Node));
    }
    var update = Sql.Update(a).Set(x, x).From(semi).Where(x.Eq(y));
    DmlValidator.Validate(update.Node, [], "Update");
    var loweredUpdate = (UpdateNode)GroupedMembership.Prepare(update.Node, profile);
    DmlValidator.Validate(loweredUpdate, [], "Update");
    if (loweredUpdate.From is not [DerivedTableNode]) throw new InvalidOperationException("Unlowered DML membership.");
    Emit("apply-table", Sql.Select(x).From(a).CrossApply(c).Node);
    Emit("apply-independent", Sql.Select(x).From(a).OuterApply(inner).Node);
    var dependent = Sql.Select(x.As("x"), correlated.Column("id", SqlTypes.Int32).As("z")).From(a).OuterApply(correlated);
    if (family is DatabaseFamily.PostgreSql or DatabaseFamily.MySql) Emit("lateral-correlated", dependent.Node);
    else Reject("KORM-DIALECT-001", () => Emit("lateral-correlated", dependent.Node));
    Emit("path-omitted-join", missingOn.Node);
    Emit("path-omitted-group", presentAgain.Node);
    Emit("path-omitted-using", missingUsing.Node);
    Emit("path-omitted-key", missingKey.Node);
    Emit("path-omitted-empty", emptyPair.Node);
    Emit("path-omitted-from-list", mixedFrom.Node);
    Emit("key-path", byPath.Node);
    Emit("key-fields", byKeyFields.Node);
    Emit("model-using", Sql.Select(x).From(changed.WithUsing([Sql.JoinColumns(x,y)])).Node);
    var unhinted = a.Join(b).On(x.Eq(y));
    var hinted = unhinted.WithHint(JoinHint.Hash);
    var withoutHint = hinted.WithHint(null);
    if (hinted.GetHint() != JoinHint.Hash || unhinted.GetHint() is not null || withoutHint.GetHint() is not null ||
        partitioned.GetPartitionBy2() is not [var stored] || !ReferenceEquals(stored.AsField(SqlTypes.Int32).Node, y.Node))
        throw new InvalidOperationException("A profile changed a structural join role or mutated its original model.");
    Emit("model-cleared", Sql.Select(x).From(withoutHint).Node);
    if (capabilities.Entries.Single(e => e.OperationId == "join.on" && e.AvailabilityId == "requested-algorithm").State != SqlCapabilityState.Unsupported)
        throw new InvalidOperationException("Algorithm constraints must apply when a JOIN is materialized.");
    Reject("KORM-DIALECT-001", () => Emit("model-hinted", Sql.Select(x).From(hinted).Node));
    Reject("KORM-DIALECT-001", () => Emit("partition", Sql.Select(x).From(partitioned).Node));
    Reject("KORM-DIALECT-001", () => Emit("algorithm", Sql.Select(x).From(a.Join(b, JoinKind.Inner, JoinHint.Hash).On(x.Eq(y))).Node));
    foreach (var (label, table) in indexVariants)
    {
        var query = Sql.Select(indexField).From(table);
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb) Emit("hint-" + label, query.Node);
        else Reject("KORM-DIALECT-001", () => Emit("hint-" + label, query.Node));
    }
    Emit("root-semi", Sql.Select(y).From(semi).Node);
    Emit("right-semi", rightSemi.Node);
    Emit("right-anti", rightAnti.Node);
    Emit("natural-semi", Sql.Select(x).From(a.NaturalJoin(semi)).Node);
    Emit("grouped", grouped.Node);
    Emit("flat", flat.Node);
    Emit("aliased", scoped.Node);
    Emit("before-extension", joined.Node);
    Emit("after-extension", extended.Node);
    Emit("filtered", filtered.Node);
    Emit("grouped-using", groupedUsing.Node);
    Emit("using", Sql.Select(x).From(a.Join(b).Using(Sql.JoinColumns(x, y))).Node);
    Emit("natural", Sql.Select(x).From(a.NaturalJoin(b)).Node);

    void Emit(string name, QueryNode query)
    {
        QueryValidator.Validate(query);
        var writer = new Fixture(family);
        query = (QueryNode)ExpansionLowering.BeforeDialect(query, writer.Profile, ExpansionCatalog.Describe(writer.Profile));
        QueryValidator.Validate(query);
        writer.BindNames(query);
        writer.Visit(query, 0);
        File.WriteAllText(Path.Combine(dir, name + ".sql"), writer.ToString());
    }
}
static void Reject(string code, Action test)
{
    try { test(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
    catch (ArgumentException e) when (Equals(e.Data["KordaCode"], code)) { return; }
    throw new InvalidOperationException("Expected diagnostic " + code);
}

sealed class Fixture(DatabaseFamily family) : ISqlWriter
{
    private readonly StringBuilder sql = new();
    private readonly Dictionary<RelationId,string> aliases = [];
    public SqlProfile Profile { get; } = ExpansionFixtureProfiles.For(family);
    public void Write(string value) => sql.Append(value);
    public override string ToString() => sql.ToString();
    public void BindNames(SqlNode node)
    {
        if (node is TableNode t) aliases[t.Relation] = t.Alias ?? t.Name.Segments[^1];
        if (node is DerivedTableNode d) aliases[d.Relation] = d.Alias;
        foreach (var child in QueryExpressions.Children(node)) BindNames(child);
    }

    public void Visit(SqlNode node, int precedence)
    {
        switch (node)
        {
            case TableProjectionNode t: ExpansionSqlWriter.WriteTableProjection(t, this); break;
            case SelectNode s:
                Write(s.Distinct.Kind == SelectDistinctKind.All ? "SELECT " : "SELECT DISTINCT ");
                for (int i = 0; i < s.Projection.Length; i++)
                {
                    if (i > 0) Write(", ");
                    Visit(s.Projection[i].Expression, 0);
                    Write(" AS " + Q(s.Projection[i].Alias));
                }
                if (s.From is not null) { Write(" FROM "); Visit(s.From, 0); }
                foreach (var join in s.Joins) Visit(join, 0);
                if (s.Where is not null) { Write(" WHERE "); Visit(s.Where, 0); }
                break;
            case JoinedRelationNode g: JoinClauseWriter.WriteGroup(g, this); break;
            case JoinNode j: JoinClauseWriter.Write(j, this); break;
            case TableNode { IndexHints.IsEmpty: false } t: TableIndexWriter.Write(t, this); break;
            case TableNode t: Write(Quote(t.Name)); if (t.Alias is not null) Write(" AS " + Q(t.Alias)); break;
            case DerivedTableNode d: Write("("); Visit(d.Query, 0); Write(") AS " + Q(d.Alias)); break;
            case ColumnNode c: Write(Q(aliases[c.Relation]) + "." + Quote(c.Name)); break;
            case CompareNode {Comparison: ComparisonKind.Eq} eq: Binary(eq.Left, " = ", eq.Right); break;
            case JunctionNode j: Binary(j.Left, j.Operation == BooleanKind.And ? " AND " : " OR ", j.Right); break;
            case NullTestNode n: Write("("); Visit(n.Expression, 0); Write(n.Negated ? " IS NOT NULL)" : " IS NULL)"); break;
            case ExistsNode ex: Write("EXISTS ("); Visit(ex.Query, 0); Write(")"); break;
            case NotNode n: Write("NOT ("); Visit(n.Expression, 0); Write(")"); break;
            case TruthNode t: Write(t.Value is true ? "TRUE" : t.Value is false ? "FALSE" : "NULL"); break;
            case SqlFragmentTableNode f: SqlFragmentWriter.WriteTable(f, this); break;
            case SqlFragmentNode f: SqlFragmentWriter.Write(f, this); break;
            case NullabilityNode nullable: Visit(nullable.Value, 0); break;
            case AliasNode a: Visit(a.Expression, 0); break;
            case LiteralNode {Value: TypedLiteral.IntegerValue n}: Write(n.Value.ToString(CultureInfo.InvariantCulture)); break;
            default: throw new InvalidOperationException(node.Kind.ToString());
        }
    }
    private void Binary(SqlNode left, string op, SqlNode right)
    {
        Write("("); Visit(left, 0); Write(op); Visit(right, 0); Write(")");
    }
    public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
    public string Quote(SqlName name) => string.Join(".", name.Segments.Select(Q));
    private string Q(string s)
    {
        var q = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? (char)96 : '"';
        return q + s.Replace(q.ToString(), new string(q, 2), StringComparison.Ordinal) + q;
    }
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint) => throw new InvalidOperationException();
}
