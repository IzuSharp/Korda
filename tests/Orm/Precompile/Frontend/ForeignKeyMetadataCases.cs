using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class ForeignKeyMetadataCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var positive = new List<(string Setup, string Result, int Expected)>();
        for (int degree = 1; degree <= 22; degree++)
        {
            string types = string.Join(", ", Enumerable.Repeat("int", degree));
            string columns = string.Join(", ", Enumerable.Range(1, degree).Select(i => "c" + i));
            string targets = string.Join(", ", Enumerable.Range(1, degree).Select(i => "p" + i));
            string fields = string.Join("\n", Enumerable.Range(1, degree).Select(i =>
                $"var c{i} = child.Column(\"c{i}\", SqlTypes.Int32); var p{i} = parent.Column(\"p{i}\", SqlTypes.Int32);"));
            string setup = $$"""
                var parent = Table.Define(Sql.Name("parent")); var child = Table.Define(Sql.Name("child"));
                {{fields}}
                var named = Sql.Constraint("fk").ForeignKey<{{types}}>({{columns}}).References(parent, {{targets}});
                var unnamed = Sql.ForeignKey<{{types}}>({{columns}}).References(parent, {{targets}});
                var childRow = Sql.TableRow(child,Sql.SelectDynamic({{columns}}).Projection);
                var parentRow = Sql.TableRow(parent,Sql.SelectDynamic({{targets}}).Projection);
                var childInfo = childRow.Describe(new[] {named, unnamed});
                var parentInfo = parentRow.Describe(new[] {Sql.PrimaryKey({{targets}})});
                """;
            positive.Add((setup, "childInfo.GetReferences()[0].GetKeyFieldsArray(parentInfo).Length", degree));
        }
        const string common = """
            var parent = Table.Define(Sql.Name("parent")); var child = Table.Define(Sql.Name("child"));
            var pk = parent.Column("id", SqlTypes.Int32); var fk = child.Column("link", SqlTypes.Int32);
            var parentRow = Sql.TableRow(parent, Sql.SelectDynamic(pk).Projection);
            var childRow = Sql.TableRow(child, Sql.SelectDynamic(fk).Projection);
            var key = Sql.Constraint(Sql.Name("fk"),Sql.ForeignKey((System.Collections.Generic.IEnumerable<IField>)new IField[]{fk})
                .References(parent, (System.Collections.Generic.IEnumerable<IField>)new IField[]{pk})).OnUpdateCascade().OnDeleteSetNull();
            var parentInfo = parentRow.Describe(new[]{Sql.PrimaryKey(pk)});
            var childInfo = childRow.Describe(new[]{key, Sql.Unique(fk)});
            var schema = Sql.Schema("s").WithContents(tables: new[]{childInfo,parentInfo});
            """;
        const string composite = """
            var parent = Table.Define(Sql.Name("parent")); var child = Table.Define(Sql.Name("child"));
            var pk = parent.Column("id",SqlTypes.Int64); var fk = child.Column("id",SqlTypes.Int64);
            var code = parent.Column("code",SqlTypes.Text); var link = child.Column("link",SqlTypes.Text);
            var pr = Sql.TableRow(parent,Sql.SelectDynamic(pk,code).Projection);
            var cr = Sql.TableRow(child,Sql.SelectDynamic(fk,link).Projection);
            """;
        const string navigation = """
            var parents=Table.Define(Sql.Name("p"), [new(["id"],true,true)]);
            var children=Table.Define(Sql.Name("c"));
            var id=parents.Column("id",SqlTypes.Int32); var link=children.Column("parent_id",SqlTypes.Int32);
            var pr=Sql.TableRow(parents,Sql.SelectDynamic(id).Projection);
            var cr=Sql.TableRow(children,Sql.SelectDynamic(link).Projection);
            var constraint=Sql.ForeignKey(link).References(parents,id);
            var key=constraint.RecordReference(cr,pr);
            """;
        positive.AddRange([
            (composite, "cr.Describe(new[]{Sql.ForeignKey(fk,link).References(parent,pk,code)}).GetReferences()[0].GetKeyFieldsArray(pr.Describe(new[]{Sql.Unique(pk,code)})).Length", 2),
            (common, "schema.GetForeignKeys().Length", 1),
            (common, "(int)schema.GetForeignKeys()[0].GetUpdateRule()!.Value", (int)ReferentialAction.Cascade),
            (common, "(int)schema.GetForeignKeys()[0].GetDeleteRule()!.Value", (int)ReferentialAction.SetNull),
            (common, "childRow.Describe(new[]{Sql.ForeignKey(new[]{Sql.Name(\"link\")}).References(Sql.Name(\"parent\"),Sql.Name(\"id\")).OnDelete(ReferentialAction.Cascade)}).GetReferences()[0].GetFields().Length", 1),
            (common, "childRow.Describe(new[]{Sql.Constraint(\"fk\").ForeignKey(new[]{\"link\"}).References(\"parent\",(System.Collections.Generic.IEnumerable<string>)new[]{\"id\"}).OnUpdateRestrict()}).GetReferences().Length", 1),
            (common, "childRow.Describe(new[]{Sql.Constraint().ForeignKey(Sql.Name(\"link\")).References(\"parent\")}).GetReferences()[0].GetFields().Length", 1),
            (common, "childRow.Describe(new[]{Sql.ForeignKey(fk).References(Sql.Name(\"parent\"))}).GetReferences().Length", 1),
            (common, "schema.GetForeignKeys(\"fk\").Length", 1),
            (common, "schema.GetForeignKeys(Sql.Name(\"other\",\"fk\")).Length", 0),
            (common, "schema.ForeignKeyStream().Count()", 1),
            (common, "childInfo.GetReferencesTo(parent).Length", 1),
            (common, "parentInfo.GetReferencesFrom(childInfo).Length", 1),
            (common, "parentInfo.GetPrimaryKey()!.GetReferences(schema).Length", 1),
            (common, "schema.GetForeignKeys()[0].GetKeyFields(parentInfo).Length", 1),
            (common, "schema.GetForeignKeys()[0].GetInverseKey().GetForeignKeyFields().Length", 1),
            (common, "key.Inverse().GetForeignKeyFieldsArray().Length", 1)
        ]);
        ClosedMetadataCases.Verify(basis, profiles, "DeclaredForeignKeys", positive,
            ($"static long OpenNavigation(OrmSession s, System.Collections.Generic.IEnumerable<SqlTableRecord<DynamicRecord>> rows) {{ {navigation} return Sql.Select(Sql.Count()).From(key.Parents(rows)).Single(s); }}", "ORMPC004"),
            ($"static long ReassignedRecord(OrmSession s, DynamicRecord input) {{ {navigation} var row=cr.Record(input); row=cr.Record(input); return Sql.Select(Sql.Count()).From(key.Parent(row)).Single(s); }}", "ORMPC004"),
            ($"static long WrongRecordOrigin(OrmSession s, DynamicRecord input) {{ {navigation} var row=pr.Record(input); return Sql.Select(Sql.Count()).From(key.Parent(row)).Single(s); }}", "ORMPC008"),
            ($"static long WrongNavigationOrigin(OrmSession s, DynamicRecord input) {{ {navigation} var row=cr.Record(input); return Sql.Select(Sql.Count()).From(constraint.RecordReference(pr,cr).Parent(row)).Single(s); }}", "ORMPC008"),
            ($"static int Swapped(OrmSession s) {{ {composite} return Sql.Select(Sql.Literal(cr.Describe(new[]{{Sql.ForeignKey((System.Collections.Generic.IEnumerable<IField>)new IField[]{{fk,link}}).References(parent,(System.Collections.Generic.IEnumerable<IField>)new IField[]{{code,pk}})}}).GetReferences().Length)).Single(s); }}", "ORMPC008"),
            ($"static int WrongTarget(OrmSession s) {{ {common} return Sql.Select(Sql.Literal(childRow.Describe(new[]{{Sql.ForeignKey(fk).References(parent, fk)}}).GetReferences().Length)).Single(s); }}", "ORMPC008"),
            ("""
            static int Open(OrmSession s, System.Collections.Generic.IEnumerable<IField> fields)
            {
                var key = Sql.ForeignKey(fields);
                return Sql.Select(Sql.Literal(key.Inverse().GetForeignKeyFields().Length)).Single(s);
            }
            """, "ORMPC004"));
    }
}
