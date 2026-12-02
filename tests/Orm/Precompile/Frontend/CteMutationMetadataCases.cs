using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class CteMutationMetadataCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string prefix = """
            var target = Table.Define(Sql.Name("items"));
            var clause = Sql.With("source","n").As(Sql.Select(Sql.Literal(9)));
            """;
        const string count = ".GetWith()!.GetCommonTableExpressions().Length";
        var positive = new List<(string Setup, string Result, int Expected)>();
        for (int degree = 1; degree <= 22; degree++)
        {
            var ordinals = Enumerable.Range(1, degree).ToArray();
            string setup = prefix + "\n" + string.Join("\n", ordinals.Select(i =>
                $"var c{i} = target.Column(\"c{i}\", SqlTypes.Int32);"));
            string fields = string.Join(", ", ordinals.Select(i => "c" + i));
            string values = string.Join(", ", ordinals.Select(i => $"Sql.Literal({i})"));
            string merge = $"clause.MergeInto(target, {fields}).Key(c1)";
            positive.Add((setup, $"clause.InsertInto(target, {fields})" + count, 1));
            positive.Add((setup, merge + $".Values({values})" + count, 1));
            if (degree > 1) positive.Add((setup, merge + $".Select(Sql.Select({values}))" + count, 1));
        }
        const string one = prefix + "\nvar id = target.Column(\"id\",SqlTypes.Int32);";
        const string mixed = one + "\nvar tag = target.Column(\"tag\",SqlTypes.Text);";
        const string mixedValues = "Sql.Literal(3),Sql.Literal(\"chosen\",SqlTypes.Text)";
        positive.AddRange([
            (one, "clause.InsertInto(target)" + count, 1),
            (one, "clause.Update(target)" + count, 1),
            (one, "clause.DeleteFrom(target)" + count, 1),
            (one, "clause.InsertInto(target,new IField[]{id})" + count, 1),
            (one, "clause.InsertInto(target,(System.Collections.Generic.IEnumerable<IField>)new IField[]{id})" + count, 1),
            (one, "clause.MergeInto(target,new IField[]{id}).Key(new IField[]{id}).Values(new IField[]{Sql.Literal(7)})" + count, 1),
            (mixed, "clause.MergeInto(target,(System.Collections.Generic.IEnumerable<IField>)new IField[]{id,tag}).Key((System.Collections.Generic.IEnumerable<IField>)new IField[]{id}).Select(Sql.Select(" + mixedValues + "))" + count, 1),
            (mixed, "clause.MergeInto(target,id,tag).Key(id).Select(Sql.Select(" + mixedValues + "))" + count, 1),
            (mixed, "clause.MergeInto(target,id,tag).Key(id).Values(" + mixedValues + ")" + count, 1)
        ]);
        var target = Table.Define(Sql.Name("target"));
        var id = target.Column("id", SqlTypes.Int32);
        try
        {
            _ = Sql.MergeInto(target, id).Key(id).Select(Sql.Select(Sql.Literal(1)));
            throw new InvalidOperationException("A query source with no non-key update column was accepted.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-QUERY-002" && error.Operation == "KeyedMerge") { }
        ClosedMetadataCases.Verify(basis, profiles, "RetainedCteMutations", positive,
            ($"static int InvalidDegreeOne(OrmSession s) {{ {one} return Sql.Select(Sql.Literal(clause.MergeInto(target,id).Key(id).Select(Sql.Select(Sql.Literal(1))){count})).Single(s); }}", "ORMPC008"),
            ($"static int Swapped(OrmSession s) {{ {mixed} return Sql.Select(Sql.Literal(clause.MergeInto(target,new IField[]{{id,tag}}).Key(id).Select(Sql.Select(Sql.Literal(\"wrong\",SqlTypes.Text),Sql.Literal(1))){count})).Single(s); }}","ORMPC008"),
            ($"static int Wrong(OrmSession s) {{ {one} var other = Table.Define(Sql.Name(\"items\")); var wrong = other.Column(\"id\",SqlTypes.Int32); return Sql.Select(Sql.Literal(clause.InsertInto(target,wrong){count})).Single(s); }}","ORMPC008"),
            ($"static int Dynamic(OrmSession s, IField[] fields) {{ {one} return Sql.Select(Sql.Literal(clause.InsertInto(target,fields){count})).Single(s); }}", "ORMPC004"),
            ($"static int BadKey(OrmSession s) {{ {one} var other = target.Column(\"other\",SqlTypes.Int32); return Sql.Select(Sql.Literal(clause.MergeInto(target,id).Key(other).Values(Sql.Literal(7)){count})).Single(s); }}", "ORMPC008"));
    }
}
