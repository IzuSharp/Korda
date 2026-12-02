using Korda.Orm;

internal static partial class StructuralDdlCases
{
    private static Fixture[] IndexInspectionFixtures() => [
        Case(() => Sql.DropView("metadata").WithIfExists(Sql.Domain("status", SqlTypes.Int32).WithChecks(Sql.Check(Sql.True())).GetChecks().IsEmpty).ToCommand()),
        Case(() => Sql.DropView("metadata").WithIfExists(Sql.Domain<int>("status").WithChecks(Sql.Check(Sql.True())).WithChecks().GetChecks().IsEmpty).ToCommand()),
        Case(() => Sql.DropTable(Sql.Domain(Sql.Name("qualified", "target"), SqlTypes.Int32).WithChecks(Sql.Check(Sql.True())).Name).ToCommand()),
        Case(() => Sql.CreateDomain("result_domain").As(SqlTypes.Int32).Constraints(Sql.Domain(Sql.Name("source"), SqlTypes.Int32)
            .WithChecks(Sql.Constraint(Sql.Name("first_check"),Sql.Check(Sql.True())), Sql.Constraint(Sql.Name("second_check"),Sql.Check(Sql.False()))).GetChecks()).ToCommand()),
        WithTable(retained => Sql.DropTable(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).GetTable()!).ToCommand()),
        WithTable(retained => Sql.DropView("conditional").WithIfExists(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).GetUnique()).ToCommand()),
        WithTable(retained => Sql.DropView("conditional").WithIfExists(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).Where(Sql.True()).GetWhere() is not null).ToCommand()),
        WithTable(retained => Sql.DropView("conditional").WithIfExists(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).GetWhere() is null).ToCommand()),
        WithTable(retained => Sql.CreateIndex("new").On(retained, new IField[] { retained.Column("placeholder", SqlTypes.Int32) }).WithOn(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).GetOn()).ToCommand()),
        WithTable(retained => Sql.CreateIndex("new").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).WithTable(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).GetTable()!).ToCommand()),
        WithTable(retained => Sql.DropTable(new SqlInlineIndex(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) })).Index.GetTable()!).ToCommand()),
        WithTable(retained => Sql.DropView("conditional").WithIfExists(new SqlInlineIndex(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) })).Index.GetUnique()).ToCommand()),
        WithTable(retained => Sql.DropView("conditional").WithIfExists(new SqlInlineIndex(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).Where(Sql.True())).Index.GetWhere() is not null).ToCommand()),
        WithTable(retained => Sql.DropView("conditional").WithIfExists(new SqlInlineIndex(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) })).Index.GetWhere() is null).ToCommand()),
        WithTable(retained => Sql.CreateIndex("new").On(retained, new IField[] { retained.Column("placeholder", SqlTypes.Int32) }).WithOn(new SqlInlineIndex(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) })).Index.GetOn()).ToCommand()),
        WithTable(retained => Sql.CreateIndex("new").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) }).WithTable(new SqlInlineIndex(Sql.CreateUniqueIndex("old").On(retained, new IField[] { retained.Column("id", SqlTypes.Int32) })).Index.GetTable()!).ToCommand())
    ];
}
