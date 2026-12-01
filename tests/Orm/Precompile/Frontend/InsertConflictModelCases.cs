using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class InsertConflictModelCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = """
            var t=Table.Define(Sql.Name("target")); var id=t.Column("id",SqlTypes.Int32); var tag=t.Column("tag",SqlTypes.Text);
            var insert=Sql.InsertInto(t).Columns(id,tag).Values(Sql.Literal(1),Sql.Literal("incoming",SqlTypes.Text)).AsInsert();
            var arbiter=insert.OnConflict(id);
            var update=arbiter.DoUpdate(Sql.Set(tag,Sql.Literal("replacement",SqlTypes.Text)));
            var options=update.ConflictOptions();
            """;
        const string collection = "new[]{Sql.False(),Sql.True()}";
        const string enumerable = "(System.Collections.Generic.IEnumerable<Condition>)" + collection;
        var flags = new List<(string Setup,string Result,bool Expected)>
        {
            (setup, "insert.WithInto(t).GetInto() is not null", true),
            (setup, "Sql.InsertInto(t).WithDefaultValues(true).SourceOptions().GetDefaultValues()", true),
            (setup, "Sql.InsertInto(t).DefaultValues().SourceOptions().WithDefaultValues(false).AsInsert().GetDefaultValues()", false),
            (setup, "insert.WithSelect(MutationSelect.From(Sql.Select(Sql.Literal(1),Sql.Literal(\"new\",SqlTypes.Text)))).GetSelect() is not null", true),
            (setup, "insert.WithSelect(null).GetSelect() is null", true),
            (setup, "MutationField.From(id).ColumnName is not null", true),
            (setup, "MutationField.From(Sql.Literal(1)).ColumnName is null", true),
            (setup, "MutationField.From(tag).Type is not null", true),
            (setup, "MutationAssignment.From(Sql.Set(id,Sql.Literal(2))).UsesSelect", false),
            (setup, "MutationAssignment.From(Sql.Set(id,Sql.Literal(2))).Select is null", true),
            (setup, "options.OnDuplicateKeyIgnore(true).GetOnDuplicateKeyIgnore()", true),
            (setup, "options.OnDuplicateKeyUpdate(false).GetOnDuplicateKeyUpdate()", false),
            (setup, "options.WithOnConflictWhere(Sql.True()).GetOnConflictWhere() is not null", true),
            (setup, "options.WithUpdateWhere(null).GetUpdateWhere() is null", true),
            (setup, "options.WithOnConflictWhere(Sql.Unknown()).AsInsert().ConflictOptions().GetOnConflictWhere() is not null", true),
            (setup, "update.ConflictUpdateWhere(Sql.False()).ConflictOptions().GetUpdateWhere() is not null", true)
        };
        foreach (string condition in new[]{"Sql.True()","Sql.Literal(false)","Sql.Literal((bool?)null)"})
        {
            foreach (string op in new[]{"Where","And","Or","AndNot","OrNot"})
                flags.Add((setup,$"update.{op}({condition}).ConflictOptions().GetUpdateWhere() is not null",true));
            flags.Add((setup,$"arbiter.Where({condition}).ConflictOptions().GetOnConflictWhere() is not null",true));
        }
        foreach (string group in new[]{collection,enumerable})
        {
            flags.Add((setup,$"update.Where({group}).ConflictOptions().GetUpdateWhere() is not null",true));
            flags.Add((setup,$"arbiter.Where({group}).ConflictOptions().GetOnConflictWhere() is not null",true));
            foreach (string args in new[]{group,"ConditionOperator.Or,"+group})
            {
                flags.Add((setup,$"update.AddConditions({args}).ConflictOptions().GetUpdateWhere() is not null",true));
                flags.Add((setup,$"options.AddConditions({args}).GetUpdateWhere() is not null",true));
            }
        }
        ClosedMetadataCases.Verify(basis, profiles, "ConflictModelFlags", flags);
        const string fieldInputs = "(System.Collections.Generic.IEnumerable<IField>)new IField[]{id}";
        const string stage = "Sql.InsertInto(t).Columns(id,tag).Values(Sql.Literal(1),Sql.Literal(\"in\",SqlTypes.Text))";
        var counts = new List<(string Setup,string Result,int Expected)>
        {
            (setup,"insert.WithColumns(insert.GetColumns()).GetColumns().Length",2),
            (setup,"insert.WithValues(new[]{MutationRow.From(id,tag)}).GetValues()[0].Fields.Length",2),
            (setup,"MutationSelect.From(Sql.Select(Sql.Literal(1),Sql.Literal(2))).Aliases.Length",2),
            (setup,"MutationSelect.From(Sql.Select(Sql.Literal(1),Sql.Literal(2))).Fields.Length",2),
            (setup,"MutationAssignment.From(Sql.Set(id,Sql.Literal(3))).Targets.Length",1),
            (setup,"MutationAssignment.From(Sql.Set(id,Sql.Literal(3))).Values.Length",1),
            (setup,"options.WithOnConflict(options.GetOnConflict()).GetOnConflict().Length",1),
            (setup,"options.WithUpdateSet(options.GetUpdateSet()).GetUpdateSet().Length",1),
            (setup,"insert.OnConflict("+fieldInputs+").TargetWhere(Sql.True()).ConflictOptions().GetOnConflict().Length",1),
            (setup,stage+".OnConflict(id).DoNothing().ConflictOptions().GetOnConflict().Length",1),
            (setup,stage+".OnAnyUniqueKey().DoNothing().ConflictOptions().GetOnConflict().Length",0),
            (setup,stage+".OnConflictConstraint(Sql.Name(\"uq\")).DoNothing().ConflictOptions().GetOnConflict().Length",0),
            (setup,"insert.OnConflictConstraint(Sql.Name(\"uq\")).DoNothing().ConflictOptions().GetOnConflict().Length",0),
            (setup,"insert.OnAnyUniqueKey().DoNothing().ConflictOptions().GetOnConflict().Length",0)
        };
        ClosedMetadataCases.Verify(basis,profiles,"ConflictModelColumns",counts,
            ($"static int Open(OrmSession session,System.Collections.Generic.IEnumerable<MutationRow> rows) {{ {setup} return Sql.Select(Sql.Literal(insert.WithValues(rows).GetValues().Length)).Single(session); }}","ORMPC004"),
            ($"static int Wrong(OrmSession session) {{ {setup} return Sql.Select(Sql.Literal(insert.WithValues(new[]{{MutationRow.From(Sql.Literal(7))}}).GetValues().Length)).Single(session); }}","ORMPC008"));
    }
}
