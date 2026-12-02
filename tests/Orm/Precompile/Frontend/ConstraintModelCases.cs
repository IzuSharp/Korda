using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class ConstraintModelCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = """
            var source = Table.Define(Sql.Name("source"));
            var target = Table.Define(Sql.Name("target"));
            var col = source.Column("link", SqlTypes.Int32);
            var pk = target.Column("id", SqlTypes.Int32);
            var fk = Sql.Constraint("fk").ForeignKey(col).References(target, pk);
            """;
        var flags = new List<(string Setup, string Result, bool Expected)>();
        foreach (string kind in new[] { "PrimaryKey", "Unique" })
        {
            foreach (string names in new[] { "\"id\"", "Sql.Name(\"id\")" })
                flags.Add((setup, $"Sql.Constraint(\"key\").{kind}({names}).GetFields()[0].Field is null", true));
            foreach (string fields in new[] { "new IField[]{pk}", "(System.Collections.Generic.IEnumerable<IField>)new IField[]{pk}" })
                flags.Add((setup, $"Sql.Constraint(\"key\").{kind}({fields}).GetFields()[0].Field is not null", true));
        }
        flags.AddRange([
            (setup, "fk.Enforced(false).GetEnforced()", false),
            (setup, "fk.NotEnforced().WithEnforced(true).GetEnforced()", true),
            (setup, "fk.Deferrable(true).GetEnforced()", true),
            (setup, "Sql.Check(Sql.True()).WithCondition(Sql.Constraint(\"ck\").Check(Sql.Unknown()).GetCondition()).GetCondition() is not null", true),
            (setup, "SqlKeyColumn.From(pk).Field is not null", true),
            (setup, "fk.WithFields(new[]{SqlKeyColumn.From(Sql.Name(\"link\"))}).GetFields()[0].Field is null", true),
            (setup, "fk.WithReferencesFields(new[]{SqlKeyColumn.From(pk)}).GetReferencesFields()[0].Field is not null", true),
            (setup, "fk.WithReferencesTable(null).GetReferencesTable() is null", true),
            (setup, "fk.WithReferencesTable(target).GetReferencesTable() is not null", true),
            (setup, "fk.WithName(null).GetName() is null", true),
            (setup, "fk.WithDeleteRule(null).GetDeleteRule() is null", true)
        ]);
        ClosedMetadataCases.Verify(basis, profiles, "ConstraintFlags", flags);
        var counts = new List<(string Setup, string Result, int Expected)>
        {
            (setup, "SqlKeyColumn.From(Sql.Name(\"id\")).Name.PartsCount()", 1),
            (setup, "(int)fk.WithUpdateRule(ReferentialAction.Cascade).GetUpdateRule()!.Value", (int)ReferentialAction.Cascade),
            (setup, "(int)fk.WithDeleteRule(ReferentialAction.Restrict).GetDeleteRule()!.Value", (int)ReferentialAction.Restrict)
        };
        try
        {
            _ = Sql.Check(Sql.False()).GetFields();
            throw new InvalidOperationException("CHECK returned key fields.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-QUERY-002" && e.Operation == "DDL") { }
        ClosedMetadataCases.Verify(basis, profiles, "ConstraintFacets", counts,
            ($"static int CheckFields(OrmSession s) {{ {setup} return Sql.Select(Sql.Literal(Sql.Check(Sql.False()).GetFields().Length)).Single(s); }}", "ORMPC008"),
            ($"static int WrongOwner(OrmSession s) {{ {setup} return Sql.Select(Sql.Literal(fk.WithReferencesFields(new[]{{SqlKeyColumn.From(col)}}).GetReferencesFields().Length)).Single(s); }}", "ORMPC008"),
            ($"static int Open(OrmSession s, System.Collections.Generic.IEnumerable<SqlKeyColumn> columns) {{ {setup} return Sql.Select(Sql.Literal(fk.WithFields(columns).GetFields().Length)).Single(s); }}", "ORMPC004"));
    }
}
