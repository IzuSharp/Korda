using Korda.Orm;

internal static partial class StructuralDdlCases
{
    private static Fixture[] TypedColumnFixtures() => [
        Case(() => Sql.AlterDomain(Sql.Name("priority"), SqlTypes.Int32).SetDefault(-7).ToCommand()),
        Case(() => Sql.AlterDomainIfExists(Sql.Name("priority"), SqlTypes.Int32).SetDefault(-7).ToCommand()),
        Case(() => Sql.CreateDomain("priority").As<int>().Default(17).ToCommand()),
        Case(() => Sql.CreateDomain("priority").As<int>().Default(-23, SqlTypes.Int32).ToCommand()),
        Case(() => Sql.CreateSequence("ticket").As<long>().StartWith(17L).ToCommand()),
        WithTable(retained => Sql.CreateTable("target").Column(type: SqlTypes.Int32, field: retained.Column("payload", SqlTypes.Int32)).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").Add(retained.Column("payload", SqlTypes.Int32), SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AddColumn(retained.Column("payload", SqlTypes.Int32), SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AddIfNotExists(retained.Column("payload", SqlTypes.Int32), SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AddColumnIfNotExists(retained.Column("payload", SqlTypes.Int32), SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").Change(retained.Column("old", SqlTypes.Int16), retained.Column("new", SqlTypes.Int32)).Set(SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").ChangeColumn(retained.Column("old", SqlTypes.Int16), retained.Column("new", SqlTypes.Int32)).Set(SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").ChangeIfExists(retained.Column("old", SqlTypes.Int16), retained.Column("new", SqlTypes.Int32)).Set(SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").ChangeColumnIfExists(retained.Column("old", SqlTypes.Int16), retained.Column("new", SqlTypes.Int32)).Set(SqlTypes.Int32).ToCommand()),
        Case(() => Sql.CreateTable("target").Column("main", SqlTypes.Int32).Column(Sql.Column(Sql.Name("payload"), SqlTypes.Int32).Default(Sql.Literal(13))).ToCommand()),
        Case(() => Sql.CreateTable("target").Column("main", SqlTypes.Int32).Column(Sql.Column(Sql.Name("payload"), SqlTypes.Int32).GeneratedStored(Sql.Literal(13))).ToCommand()),
        Case(() => Sql.CreateTable("target").Column("main", SqlTypes.Int32).Column(Sql.Column(Sql.Name("payload"), SqlTypes.Int32).GeneratedVirtual(Sql.Literal(13))).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).Default(-31).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).Default(-31, SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).DefaultValue(-31).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).DefaultValue(-31, SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).SetDefault(-31).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).SetDefault(-31, SqlTypes.Int32).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).SetGeneratedAlwaysAs(-31).ToCommand()),
        WithTable(retained => Sql.AlterTable("target").AlterColumn(retained.Column("payload", SqlTypes.Int32)).SetGeneratedAlwaysAs(-31, SqlTypes.Int32).ToCommand()),
        new Fixture("""Sql.CreateIndex("sorted").On(retained, new SortField[] { retained.Column("id", SqlTypes.Int32).Desc() }).ToCommand()""",
            () => { var retained = Sql.NamedTable(Sql.Name("source"), "indexed"); return Sql.CreateIndex("sorted").On(retained, new SortField[] { retained.Column("id", SqlTypes.Int32).Desc() }).ToCommand(); },
            """var retained = Sql.NamedTable(Sql.Name("source"), "indexed");"""),
        Case(() => Sql.CreateDomain("unsigned_priority").As(SqlTypes.UInt64).Default(4000000000UL, SqlTypes.UInt64).ToCommand()),
        Case(() => Sql.CreateDomain("nullable_priority").As<int?>().Default((int?)17).ToCommand()),
        Case(() => Sql.CreateDomain("label").As<string>().Default("O'Brien").ToCommand()),
        Case(() => Sql.AlterDomainIfExists(Sql.Name("nullable_token"), SqlTypes.NullableInt32).SetDefault((int?)null).ToCommand())
    ];
}
