using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class InsertAssignmentCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = """
            var t=Table.Define(Sql.Name("touched"));
            var id=t.Column("id",SqlTypes.Int32);
            var score=t.Column("score",SqlTypes.NullableInt32);
            var text=t.Column("tag",SqlTypes.Text.AsNullableReference());
            """;
        const string start = "Sql.InsertInto(t)";
        const string first = "new InsertRecord(Sql.Set(id,Sql.Literal(17)))";
        const string batch = "new[]{" + first + "," + first + "}";
        const string all = "(System.Collections.Generic.IEnumerable<InsertRecord>)" + batch;
        const string typed = start + ".Columns(id,score).Values(Sql.Literal(17),Sql.Literal((int?)8)).AsInsert()";
        const string update = typed + ".OnConflict(id).BeginUpdate()";
        var inserts = new List<(string Setup,string Command)>();
        foreach (string stage in new[] {start,start+".NewRecord()"})
        {
            foreach (string method in new[] {".Set("+first+")", ".Set("+batch+")", ".Set("+all+")",
                ".AddRecord("+first+")", ".Set(id,Sql.Literal(17))", ".SetNull(score)",
                ".Set(score,Sql.Select(Sql.Literal(3)))", ".Set(score,Sql.Select(Sql.Literal((int?)3)))",
                ".SetReference(text,Sql.Select(Sql.Literal(\"label\",SqlTypes.Text)))"})
                inserts.Add((setup,stage+method+".AsInsert()"));
        }
        inserts.Add((setup,start+".Set(id,Sql.Literal(1)).Set(id,Sql.Literal(19)).NewRecord().Set("+first+").AsInsert()"));
        foreach (string fields in new[] {"new IField[]{id,score}","(System.Collections.Generic.IEnumerable<IField>)new IField[]{id,score}"})
            inserts.Add((setup,start+".SetSelect("+fields+",Sql.Select(Sql.Literal(17),Sql.Literal((int?)1)))"));
        KeyedTargetCases.VerifyTemplates(basis,profiles,"TouchedInsertRows",inserts,false,
            ($"static int Open(OrmSession s,InsertRecord[] records) {{ {setup} return {start}.Set(records).AsInsert().Execute(s); }}","ORMPC004"),
            ($"static int RequiredNull(OrmSession s) {{ {setup} return {start}.SetNull(id).AsInsert().Execute(s); }}","ORMPC008"),
            ($"static int Empty(OrmSession s) {{ {setup} return {start}.NewRecord().NewRecord().AsInsert().Execute(s); }}","ORMPC008"));

        var conflicts = new List<(string Setup,string Result,int Expected)>();
        foreach (string method in new[] {".Set("+first+")",".Set(id,Sql.Literal(23))",".SetNull(score)",
            ".Set(score,Sql.Select(Sql.Literal(3)))",".Set(score,Sql.Select(Sql.Literal((int?)3)))",
            ".SetReference(text,Sql.Select(Sql.Literal(\"label\",SqlTypes.Text)))"})
            conflicts.Add((setup,update+method+".AsInsert().ConflictOptions().GetUpdateSet().Length",1));
        foreach (string method in new[] {"SetAllToExcluded","SetNonKeyToExcluded","SetNonPrimaryKeyToExcluded","SetNonConflictingKeyToExcluded"})
            conflicts.Add((setup,update+"."+method+"().Where(Sql.True()).ConflictOptions().GetUpdateSet().Length",method=="SetNonConflictingKeyToExcluded"?1:2));
        conflicts.Add((setup,typed+".OnDuplicateKeyUpdate().Set("+first+").AsInsert().ConflictOptions().GetUpdateSet().Length",1));
        conflicts.Add((setup,start+".Set("+first+").OnConflict(id).DoNothing().ConflictOptions().GetOnConflict().Length",1));
        conflicts.Add((setup,start+".Set("+first+").OnAnyUniqueKey().DoNothing().ConflictOptions().GetOnConflict().Length",0));
        conflicts.Add((setup,typed+".OnConflictUniqueConstraint(new InsertUniqueConstraint(t,Sql.Name(\"uq_touched\"))).DoNothing().ConflictOptions().GetOnConflict().Length",0));
        conflicts.Add((setup,typed+".ConflictOptions().AddValueForUpdate(id,Sql.Literal(5)).GetUpdateSet().Length",1));
        conflicts.Add((setup,typed+".ConflictOptions().SetRecordForUpdate("+first+").GetUpdateSet().Length",1));
        conflicts.Add((setup,update+".Set(id,Sql.Excluded(id)).AsInsert().ConflictOptions().GetUpdateSet().Length",1));
        conflicts.Add((setup,"(int)MutationSort.From(id.Desc(NullOrder.First)).Direction",(int)Korda.Orm.SortDirection.Descending));
        conflicts.Add((setup,"(int)MutationSort.From(id.Asc(NullOrder.Last)).Nulls",(int)Korda.Orm.NullOrder.Last));
        conflicts.Add((setup,"MutationSort.From(id.SortDefault()).Field.ColumnName.PartsCount()",1));
        ClosedMetadataCases.Verify(basis,profiles,"TouchedConflictAssignments",conflicts);

        const string physicalKeys = """
            var t=Table.Define(Sql.Name("scores"),[new TableKeyDefinition(["NAME"],true,true)]);
            var name=t.Column("name",SqlTypes.Text); var key=t.Column("NAME",SqlTypes.Text); var score=t.Column("score",SqlTypes.Int64);
            var insert=Sql.InsertInto(t,name,score).Values(Sql.Literal("ALICE",SqlTypes.Text),Sql.Literal(7L,SqlTypes.Int64));
            var pending=insert.OnConflict(key).BeginUpdate();
            """;
        KeyedTargetCases.VerifyAvailableTemplates(basis,profiles,"PhysicalConflictKeys",
            [(physicalKeys,"pending.SetNonKeyToExcluded().AsInsert()"),
             (physicalKeys,"pending.SetNonPrimaryKeyToExcluded().AsInsert()"),
             (physicalKeys,"pending.SetNonConflictingKeyToExcluded().AsInsert()"),
             (physicalKeys,"pending.Set(name,Sql.Literal(\"Reserved\",SqlTypes.Text)).SetNonConflictingKeyToExcluded().AsInsert()")]);
        ClosedMetadataCases.Verify<bool>(basis,profiles,"TouchedIgnoreAssignments",[
            (setup,typed+".OnDuplicateKeyIgnore().ConflictOptions().GetOnDuplicateKeyIgnore()",true),
            (setup,typed+".OnConflictDoNothing().ConflictOptions().GetOnDuplicateKeyIgnore()",true)]);

        ClosedMetadataCases.Verify<bool>(basis,profiles,"ClosedExcludedColumns",[
            (setup,"MutationField.From(Sql.Excluded(id).GetExcludedField()).ColumnName is not null",true),
            (setup,"MutationField.From(Sql.Excluded(id).WithExcludedField(id).GetExcludedField()).ColumnName is not null",true),
            (setup,"MutationField.From(MutationField.From(id).AsField(SqlTypes.Int32)).ColumnName is not null",true)],
            ($"static bool WrongField(OrmSession s) {{ {setup} return Sql.Select(Sql.Literal(MutationField.From(id.GetExcludedField()).ColumnName is not null)).Single(s); }}","ORMPC008"),
            ($"static bool WrongDescriptor(OrmSession s) {{ {setup} return Sql.Select(Sql.Literal(MutationField.From(MutationField.From(id).AsField(SqlTypes.Int64)).ColumnName is not null)).Single(s); }}","ORMPC008"));

        const string merge = "Sql.MergeInto(t).Using(source).On(Sql.True()).WhenMatched().ThenUpdate()";
        var merges = new List<(string Setup,string Command)>();
        foreach (string stage in new[] {merge,merge+".Set(id,Sql.Literal(1))"})
            foreach (string method in new[] {".SetNull(score)",".Set(score,Sql.Select(Sql.Literal(3)))",
                ".Set(score,Sql.Select(Sql.Literal((int?)3)))",".SetReference(text,Sql.Select(Sql.Literal(\"label\",SqlTypes.Text)))"})
                merges.Add((setup+" var source=Table.Define(Sql.Name(\"src\"));",stage+method));
        KeyedTargetCases.VerifyTemplates(basis,profiles,"TouchedMergeAssignments",merges,true);
    }
}
