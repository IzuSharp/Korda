using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (!RuntimeFeature.IsDynamicCodeSupported)
{
    var pg = new SqlProfile(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0), PlaceholderStyle.Numbered,
        new Dictionary<string, string> { ["rules_version"] = "0.3.0", ["max_parameters"] = "65535",
            ["standard_conforming_strings"] = "on" }.ToImmutableDictionary());
    var table = Table.Define(Sql.Name("book")).As("_korda_image");
    var id = table.Column("id", SqlTypes.Int32);
    var title = table.Column("title", SqlTypes.Text, "book.title");
    var fields = new IField[] { id, title };
    var declared = table.WithColumns(fields);
    fields[0] = title;
    var insert = Sql.InsertInto(declared, id, title).Values(I(1), S("new"));
    var update = Sql.Update(declared).Set(title, S("new")).Where(id.Eq(I(1)));
    var delete = Sql.DeleteFrom(declared).Where(id.Eq(I(1)));
    DegreeChecks.Run(insert,id);
    var output = insert.Returning();
    Check(output.Projection.Shape.Columns.Select(c => c.Alias).SequenceEqual(["id","title"]) &&
        output.Projection.Shape.Columns[1].ConversionId == "book.title", "Declared row and conversion");
    Check(declared.As("alias").Node.DeclaredColumns.All(c => c.Relation != declared.Id), "Alias rebinds declared metadata");
    Check(insert.ReturningResult(id, title).Projection.Shape.Columns.Length == 2, "Typed returning result");
    Check(insert.Returning(declared.Identity(id)).Projection.Fields.Length == 1, "Typed identity");
    Check(insert.Returning(declared.Asterisk(id, title).Except(title)).Projection.Fields.Length == 1, "Excluded star");
    Check(insert.Returning(Sql.Asterisk()).Projection.Fields.Length == 2, "Unqualified star");
    Fail("KORM-QUERY-002", () => Sql.InsertInto(table,id).Values(I(1)).Returning());
    Fail("KORM-SCOPE-001", () => insert.Returning(declared.As("wrong").Asterisk()));
    Fail("KORM-QUERY-002", () => declared.WithColumns(id,id));

    var captureOne = Sql.Select(Sql.Value(1, SqlTypes.Int32));
    var captureTwo = Sql.Select(Sql.Value(2, SqlTypes.Int32));
    IStatementPart[] originals = [captureOne, update, output];
    var ordered = Sql.Queries(originals);
    originals[0] = delete;
    var all = ordered.Concat(Sql.Queries(captureTwo,captureOne));
    Check(all.Count == 5 && ReferenceEquals(all[0], all[4]) && ReferenceEquals(all[3],captureTwo) && all.Node.Result == StatementResultEffect.Mixed,
        "Statement ordering, duplicates and source snapshot");
    using (var entries = all.GetEnumerator())
    {
        foreach (var entry in new IStatementPart[]{ captureOne, update, output, captureTwo, captureOne })
            Check(entries.MoveNext() && ReferenceEquals(entries.Current, entry), "Enumeration keeps each original statement and its ordinal");
        Check(!entries.MoveNext(), "Enumeration stops after the repeated statement");
    }
    var mutable = ordered.Queries(); mutable[0] = delete;
    Check(ReferenceEquals(ordered.QueryStream().First(),captureOne) && ReferenceEquals(all[0].StatementCaptures,captureOne.Captured) &&
        !ReferenceEquals(all[0].StatementCaptures,all[3].StatementCaptures) && ReferenceEquals(all[2].DeclaredResult,output.Projection.Shape),
        "Each entry retains its original typed bind and result contract");
    Check(Sql.Queries(Sql.NullStatement(),update).Block().Statements.Length == 2 && Sql.Queries().Count == 0,"Procedural block boundary");
    Fail("KORM-QUERY-002", () => ordered.Block());

    var afterInsert = declared.WithFinalRowImage(afterInsert:true, afterUpdate:false);
    var finalInsert = Sql.FinalTable(Sql.InsertInto(afterInsert,id,title).Values(I(1),S("new")));
    var oldUpdate = Sql.OldTable(update).As("_korda_delta");
    var newUpdate = Sql.NewTable(update);
    Check(oldUpdate.Image == DataChangeImage.Old && ReferenceEquals(oldUpdate.Command,update), "Stable command and event metadata");
    Check(newUpdate.Shape.Columns.Select(c => c.Alias).SequenceEqual(["id","title"]) &&
        newUpdate.Shape.Columns[1].ConversionId == "book.title", "The image exposes its typed shape before profile rendering");
    Emit("old-update", oldUpdate);
    Emit("new-update", newUpdate);
    Emit("old-delete", Sql.OldTable(delete));
    Emit("new-insert", Sql.NewTable(insert));
    Emit("final-insert", finalInsert);
    var finalUpdate = Sql.FinalTable(update);
    Fail("KORM-DIALECT-001", () => Lower(finalUpdate,pg), "delta.final.update.after-update-effects");
    Fail("KORM-DIALECT-001", () => Lower(Sql.FinalTable(insert),pg), "delta.final.insert.after-insert-effects");
    foreach (var family in new[]{ DatabaseFamily.Sqlite,DatabaseFamily.MySql,DatabaseFamily.MariaDb })
        Fail("KORM-DIALECT-001", () => Lower(oldUpdate,pg with { Family = family }), "delta.old.update.writable-cte");

    var also = oldUpdate.As("another");
    var query = Sql.Select(oldUpdate.Column("title",SqlTypes.Text).As("a"),also.Column("title",SqlTypes.Text).As("b")).From(oldUpdate).CrossJoin(also);
    var once = (SelectNode)DataChangeDeltaLowering.Apply(query.Node,pg);
    Check(once.Ctes.Length == 1 && once.From is CteReferenceNode x && once.Joins[0].Right is CteReferenceNode y &&
        x.Cte == y.Cte && x.Relation != y.Relation, "Multiple references execute the command once");
    var independent = Sql.OldTable(update).As("otherCommand");
    var twice = Sql.Select(oldUpdate.Column("title",SqlTypes.Text)).From(oldUpdate).CrossJoin(independent);
    Check(((SelectNode)DataChangeDeltaLowering.Apply(twice.Node,pg)).Ctes.Length == 2,"Independent identical changes have distinct identities");
    EmitNode("twice-read",once);

    var input = Table.Define(Sql.Name("incoming")).As("src");
    var sourceId=input.Column("id",SqlTypes.Int32); var sourceTitle=input.Column("title",SqlTypes.Text);
    var merge=Sql.MergeInto(declared).Using(input).On(id.Eq(sourceId)).WhenMatched().ThenUpdate(Sql.Set(title,sourceTitle))
        .WhenNotMatchedByTarget().ThenInsert(id,title).Values(sourceId,sourceTitle).WhenNotMatchedBySource().ThenDelete();
    var collision = Sql.OldTable(merge,Sql.Project<int>(id.As("_korda_action")));
    var filtered = (SelectNode)DataChangeDeltaLowering.Apply(Sql.Select(collision.Column("_korda_action",SqlTypes.Int32)).From(collision).Node,pg);
    Check(filtered.Ctes[0].Columns.Columns.Select(c=>c.Alias).Distinct().Count()==2, "Hidden MERGE action cannot shadow a user projection alias");
    Emit("old-merge",Sql.OldTable(merge));
    Emit("new-merge",Sql.NewTable(merge));
    Fail("KORM-DIALECT-001", () => Lower(Sql.FinalTable(merge),pg), "delta.final.merge.after-insert-effects");
    var nested = Sql.Select(oldUpdate.Column("title",SqlTypes.Text)).From(oldUpdate);
    var wrapped = nested.AsTable("wrapped");
    var outer = Sql.Select(wrapped.Column("title",SqlTypes.Text)).From(wrapped);
    var lifted = (SelectNode)DataChangeDeltaLowering.Apply(outer.Node,pg);
    Check(lifted.Ctes.Length == 1 && lifted.From is DerivedTableNode { Query: SelectNode { Ctes.IsEmpty: true } },
        "Writable CTE moved to statement level");
    Console.WriteLine("PASS: returning projections, collections, writable CTE and trigger-event policies");

    SqlNode Lower<T>(DataChangeDeltaTable<T> rows, SqlProfile profile)
    {
        var query = Sql.Select(rows.Column("title",SqlTypes.Text)).From(rows);
        QueryValidator.Validate(query.Node);
        return DataChangeDeltaLowering.Apply(query.Node,profile);
    }
    void Emit<T>(string name, DataChangeDeltaTable<T> rows)
    {
        var q = Sql.Select(rows.Column("id",SqlTypes.Int32).As("id"),rows.Column("title",SqlTypes.Text).As("title")).From(rows);
        QueryValidator.Validate(q.Node);
        var lowered = ExpansionLowering.BeforeDialect(q.Node,pg,ExpansionCatalog.Describe(pg));
        QueryValidator.Validate((QueryNode)lowered);
        EmitNode(name,lowered);
    }
    void EmitNode(string name,SqlNode node)
    {
        var writer = new FixtureWriter(pg);
        writer.Visit(node,0);
        if (Array.IndexOf(args,"--emit") is var at && at >= 0) File.WriteAllText(Path.Combine(args[at+1],name+".sql"),writer.Text);
    }
}
else throw new InvalidOperationException("Run the Native AOT executable.");

static Field<int> I(int value) => Sql.Literal(value,SqlTypes.Int32);
static Field<string> S(string value) => Sql.Literal(value,SqlTypes.Text);
static void Check(bool ok,string message) { if (!ok) throw new InvalidOperationException(message); }
static void Fail(string code,Action action,string? operation=null)
{
    try { action(); }
    catch (KordaOrmException e) when (e.Code==code && (operation is null || e.Operation==operation)) { return; }
    throw new InvalidOperationException("Expected "+code+" "+operation);
}

// Grammar supplied by the downstream renderer for core nodes. Mutation tails,
// the MERGE statement and event-qualified RETURNING use the product writers.
sealed class FixtureWriter(SqlProfile profile) : ISqlWriter
{
    private readonly StringBuilder text = new();
    private readonly Dictionary<CteId,string> ctes=[];
    private readonly Dictionary<RelationId,string> relations=[];
    public string Text => text.ToString();
    public SqlProfile Profile => profile;
    public string Quote(SqlName name) => string.Join(".",name.Segments.Select(s => "\"" + s.Replace("\"","\"\"") + "\""));
    public void Write(string value) => text.Append(value);
    public void VisitCore(SqlNode n,int precedence) => Visit(n,precedence);
    public string NextParameter(SlotId slot,int index,SqlTypeDescriptor type,ParameterValueConstraint constraint) =>
        throw new InvalidOperationException("Literal-only SQL fixture");

    public void Visit(SqlNode n,int precedence)
    {
        if (n is SelectNode block)
            foreach (var definition in block.Ctes) ctes[definition.Id] = definition.Name;
        if (ExpansionSqlWriter.TryWrite(n,this,precedence,ExpansionCatalog.Describe(profile))) return;
        switch(n)
        {
            case MergeNode m: MergeRenderer.Write(m,this); return;
            case SelectNode q:
                if (!q.Ctes.IsEmpty) { Write("WITH "); Each(q.Ctes,c => Visit(c,0)); Write(" "); }
                Register(q.From);
                foreach(var join in q.Joins) Register(join.Right);
                Write("SELECT "); Each(q.Projection,p => { Visit(p.Expression,0); Write(" AS "+Name(p.Alias)); });
                if(q.From is not null) { Write(" FROM "); Visit(q.From,0); }
                foreach(var join in q.Joins) { Write(" CROSS JOIN "); Visit(join.Right,0); }
                if(q.Where is not null) { Write(" WHERE "); Visit(q.Where,0); }
                return;
            case InsertNode { Source: ValuesSource source, Returning: {} output } ins:
                Write("INSERT INTO "); Visit(ins.Target,0); Write(" ("); Each(ins.Columns,c=>Write(Quote(c.Name)));
                Write(") VALUES "); Each(source.Rows,r=>{ Write("("); Each(r,v=>Visit(v,0)); Write(")"); });
                Write(" RETURNING "); Visit(output,0); return;
            case CteDefinitionNode c:
                ctes[c.Id]=c.Name; Write(Name(c.Name)+" AS ("); Visit(c.Body,0); Write(")"); return;
            case CteReferenceNode r:
                Register(r); Write(Name(ctes[r.Cte])+" AS "+Name(r.Alias)); return;
            case TableNode t:
                Register(t); Write(Quote(t.Name)); if(t.Alias is not null) Write(" AS "+Name(t.Alias)); return;
            case ColumnNode c: Write(Name(relations[c.Relation])+"."+Quote(c.Name)); return;
            case CompareNode c: Visit(c.Left,0); Write(c.Comparison==ComparisonKind.Ne ? " <> " : " = "); Visit(c.Right,0); return;
            case LiteralNode { Value: TypedLiteral.TextValue t }: Write("'"+t.Value.Replace("'","''")+"'"); return;
            case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); return;
            default: throw new InvalidOperationException(n.Kind.ToString());
        }
    }
    private string Name(string name)=>Quote(new([name]));
    private void Register(SqlNode? n)
    {
        if(n is CteReferenceNode r) relations[r.Relation]=r.Alias;
        if(n is TableNode t) relations[t.Relation]=t.Alias??t.Name.Segments[^1];
    }
    private void Each<T>(IEnumerable<T> items,Action<T> apply)
    {
        bool first=true;
        foreach(var item in items) { if(!first) Write(", "); apply(item); first=false; }
    }
}
