using Korda.Orm;

internal static class SchemaCases
{
    private enum Mood { First, Second }
    internal static void Run()
    {
        var parent = Table.Define(Sql.Name("catalog","library","p"),[new(["id"],true,true)]);
        var child = Table.Define(Sql.Name("catalog","library","c"));
        var pid = parent.Column("id",SqlTypes.Int32);
        var cid = child.Column("id",SqlTypes.Int32);
        var fk = child.Column("pid",SqlTypes.NullableInt32);
        var primary = Sql.PrimaryKey([pid]).WithName(Sql.Name("p_pk"));
        var unique = Sql.Unique([fk]).WithName(Sql.Name("child_unique"));
        var reference = Sql.ForeignKey((IEnumerable<IField>)[fk]).References(parent,pid).WithName(Sql.Name("parent_ref"));
        var check = Sql.Check(cid.Eq(Sql.Value(7))).WithName(Sql.Name("child_ck")).WithEnforced(false);
        var index = Sql.CreateUniqueIndex(Sql.Index(Sql.Name("ix"))).On(child,cid.Desc()).Where(fk.IsNotNull());
        var p = Sql.TableRow(parent,Sql.SelectDynamic(pid).Projection).Describe([primary],identity:pid,comment:"parent");
        var c = Sql.TableRow(child,Sql.SelectDynamic(cid,fk).Projection).Describe([reference,check,unique],[index],recordVersion:cid);
        var key = c.GetReferences().Single();
        var inverse = key.GetInverseKey();
        if (p.GetPrimaryKey()?.IsPrimary() != true || p.GetUniqueKeys().Length != 0 || c.GetKeys().Single().IsPrimary() ||
            key.GetKey(p) != p.GetPrimaryKey() || key.GetKeyFieldsArray(p).Single() != pid || key.GetKeyFields(p).Single() != pid ||
            key.GetFields().Single() != fk || !key.Unique() || !key.Nullable() || inverse.GetForeignKey() != reference ||
            key.GetTable() != child || fk.GetTable() != child || p.Identity?.Field != pid || p.Identity.Table != parent ||
            c.Identity != null || c.RecordVersion != cid || c.RecordTimestamp != null ||
            c.GetTableType() != SqlTableType.Table || c.Options.Type != SqlTableType.Table ||
            c.GetReferencesTo(parent.As("alias")).Single() != key || p.GetReferencesFrom(c).Single() != key ||
            c.GetChecks().Single().Enforced() || c.GetChecks().Single().Condition().Node != check.GetCondition().Node ||
            c.GetChecks().Single().Constraint != check || key.GetUpdateRule() is not null || key.GetDeleteRule() is not null)
            throw new Exception("Declared table, key, FK or constraint inspection lost its evidence.");
        var copied = key.GetFieldsArray(); copied[0] = cid;
        if (key.GetFields()[0] != fk) throw new Exception("Key metadata array mutated the source.");
        var seq = Sql.Sequence<int>(Sql.Name("library","seq"));
        var composite = Sql.Composite<int>(Sql.Name("library","xt"), static i => i,Sql.CompositeAttribute("a",SqlTypes.Int32));
        var typedDomain = Sql.Domain("q",SqlTypes.Int32).WithChecks(Sql.Check(Sql.Value<int>(SqlTypes.Int32).Gt(Sql.Literal(0))));
        var untyped = Sql.Domain(Sql.Name("library","q"));
        var array = new[] {p,c};
        var schema = Sql.Schema("library").WithContents(array,[untyped,typedDomain],[seq],[composite]);
        array[0] = c;
        var catalog = Sql.Catalog(Sql.Name("catalog")).WithSchemas(schema);
        var actual = catalog.GetSchema("library")!;
        if (actual.GetCatalog() != catalog || Sql.Schema("unqualified").GetCatalog() != null || catalog.GetSchemas().Single() != actual ||
            catalog.GetSchema(Sql.Name("other","library")) != actual || !catalog.SchemaStream().SequenceEqual(catalog.GetSchemas()) ||
            actual.GetTable("p") != p || actual.GetTable(Sql.Name("wrong","library","p")) != p || actual.GetTable("none") != null ||
            actual.GetDomain("q") != untyped || actual.GetDomain(Sql.Name("q")) != typedDomain || untyped.BaseType != null ||
            typedDomain.GetChecks().Length != 1 || actual.GetSequence("seq") != seq || actual.GetUdt(Sql.Name("library","xt")) != composite ||
            !actual.TableStream().SequenceEqual(actual.GetTables()) || !actual.DomainStream().SequenceEqual(actual.GetDomains()) ||
            !actual.SequenceStream().SequenceEqual(actual.GetSequences()) || !actual.UdtStream().SequenceEqual(actual.GetUdts()) ||
            actual.GetPrimaryKeys("p_pk").Single() != p.GetPrimaryKey() || actual.GetUniqueKeys("child_unique").Single() != c.GetKeys().Single() ||
            actual.GetForeignKeys("parent_ref").Single() != key || actual.GetForeignKeys(Sql.Name("unrelated","parent_ref")).Length != 0 ||
            actual.GetIndexes("ix").Single() != index || !actual.GetIndexes().Single().GetUnique() || actual.GetIndexes().Single().GetWhere() == null ||
            !actual.PrimaryKeyStream().SequenceEqual(actual.GetPrimaryKeys()) || !actual.UniqueKeyStream().SequenceEqual(actual.GetUniqueKeys()) ||
            !actual.ForeignKeyStream().SequenceEqual(actual.GetForeignKeys()) || !actual.IndexStream().SequenceEqual(actual.GetIndexes()) ||
            p.GetPrimaryKey()!.GetReferences(actual).Single() != key || p.GetCommentPart().Text != "parent" || p.GetComment() != "parent" ||
            p.GetSchema()?.GetName() != "library" || p.GetCatalog()?.GetName() != "catalog" || p.GetQualifiedName().Segments.Length != 3)
            throw new Exception("Catalog membership, declaration order, exact/fallback lookup and object identity.");
        var originalName = Sql.Name("library", "named");
        var comment = Sql.Comment("catalogue entry");
        var named = Sql.Named(originalName, comment);
        if (named.GetQualifiedName() != originalName || named.GetName() != "named" || named.GetCommentPart().Text != comment.Text ||
            named.Name != originalName || named.Comment.Text != comment.Text || typedDomain.BaseType != SqlTypes.Int32.Descriptor ||
            untyped.BaseType is not null || p.Table != parent)
            throw new Exception("Explicit named object lost its identifier or comment.");
        var typedIdentity = parent.Identity(pid);
        var unnamed = Sql.TableRow(child,Sql.SelectDynamic(cid).Projection).Describe([Sql.Unique([cid])]);
        if (!ReferenceEquals(typedIdentity.Table, parent) || !ReferenceEquals(typedIdentity.Field, pid) ||
            typedDomain.Type != SqlTypes.Int32 || key.Name?.Segments[^1] != "parent_ref" ||
            unnamed.GetKeys().Single().Name is not null)
            throw new Exception("Typed identity, domain or constraint metadata changed its declaration.");
        var start = Sql.Value(3);
        var options = seq.WithOptions(start: start, max: Sql.Literal(19), cycle: true);
        if (options.StartWith != start || !options.Cycle || seq.Cycle || seq.StartWith is not null || options.MaxValue is null)
            throw new Exception("Sequence options changed the original declaration or lost an expression.");
        var labels = Sql.EnumLabels(Sql.Name("library","mood"),actual,(Mood.First,"happy"),(Mood.Second,"sad"));
        var label = labels.LookupLiteral("happy")!;
        if (label.Value != Mood.First || label.Literal != "happy" || label.GetSchema() != actual || label.GetCatalog() != catalog ||
            label.GetName() != "mood" || labels.LookupLiteral("First") != null || labels.LookupLiteral("HAPPY") != null ||
            Sql.CharacterSet(Sql.Name("utf8")).GetName() != "utf8" || Sql.Collation(Sql.Name("pg_catalog","C")).GetName() != "C")
            throw new Exception("SQL enum literals and qualified name metadata.");
        int callbacks = 0;
        var scalar = Sql.Select(Sql.Value(4)).AsField(f => { callbacks++; return "v"; });
        if (callbacks != 1 || scalar.Node is not AliasNode { Alias: "v", Expression: ScalarSubqueryNode } ||
            Sql.Select(Sql.Value<string?>("value",SqlTypes.NullableText)).AsReferenceField("s").TypeDescriptor.Nullability != SqlNullability.Nullable)
            throw new Exception("Scalar field composition must preserve SQL NULL and alias callback cardinality.");
        QueryValidator.Validate(Sql.Select(actual.GetTable("p")!.RecordType.Field<int>("id")!).From(p.Table).Node);
        Reject("KORM-SCOPE-001", () => Sql.TableRow(parent,Sql.SelectDynamic(pid).Projection).Describe([reference]));
        Reject("KORM-SCOPE-001", () => Sql.TableRow(parent,Sql.SelectDynamic(pid).Projection).Describe(indexes:[index]));
    }

    private static void Reject(string code, Action action)
    {
        try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
