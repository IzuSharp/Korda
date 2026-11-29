using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Korda.Orm;

internal static class RenderCases
{
    private static SqlName N(string x) => new([x]);
    private static SqlNode RoutineComment()
    {
        RoutineParameterMetadata[] args = [
            new(N("x"), SqlTypes.Int64.Descriptor, RoutineParameterMode.Input, false, false),
            new(N("label"), SqlTypes.Text.Descriptor, RoutineParameterMode.Output, false, false)
        ];
        var comment = Sql.CommentOnFunction(N("ddl_routine")).Parameters(args).Is("ordered roles").ToCommand();
        if (comment.Node.Actions is not [CommentOn { RoutineParameters:
            [{ Mode: DdlParameterMode.Input }, { Mode: DdlParameterMode.Output, Name.Segments: ["label"] }] }])
            throw new InvalidOperationException("Routine parameter declaration lost.");
        return comment.Node;
    }

    private static SqlNode[] DomainCommands()
    {
        var value = Sql.Value(SqlTypes.Int64);
        var positive = value.Gt(Sql.Literal(0L));
        var small = value.Lt(Sql.Literal(9L));
        return [
            Sql.CreateDomain("ddl_amount").As(SqlTypes.Int64)
                .Constraint(Sql.Constraint("positive").Check(positive.And(positive))).ToCommand().Node,
            Sql.AlterDomain(N("ddl_amount"), SqlTypes.Int64)
                .Add(Sql.Constraint("small").Check(small)).ToCommand().Node
        ];
    }

    internal static void Run()
    {
        StatementCases.Run(new Writer(DatabaseFamily.PostgreSql).Profile, new Writer(DatabaseFamily.MySql).Profile);
        var table = Table.Define(N("Book"));
        var id = table.Column("Id", SqlTypes.Int64);
        var create = Sql.CreateTable(table).Column("Id", SqlTypes.Int64).Column("Price", SqlTypes.NullableInt64).PrimaryKey(N("Id")).ToCommand();
        var index = Sql.CreateIndex("ix").On(table, id).ToCommand();
        foreach (var f in Enum.GetValues<DatabaseFamily>())
        {
            bool mysql = f is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            char q = mysql ? '`' : '"';
            string I(string s) => q + s + q;
            string type = f == DatabaseFamily.Sqlite ? "INTEGER" : "BIGINT";
            Expect(f, create.Node, $"CREATE TABLE {I("Book")} ({I("Id")} {type} NOT NULL, {I("Price")} {type}, PRIMARY KEY ({I("Id")}))");
            Expect(f, index.Node, $"CREATE INDEX {I("ix")} ON {I("Book")} ({I("Id")} ASC)");
            Expect(f, Sql.Savepoint("sp").Node, $"SAVEPOINT {I("sp")}");
            Expect(f, Sql.Rollback().ToSavepoint("sp").Node, $"ROLLBACK TO SAVEPOINT {I("sp")}");
            Expect(f, Sql.StartTransaction().Node, f == DatabaseFamily.Sqlite ? "BEGIN TRANSACTION" : "START TRANSACTION");
            Expect(f, Sql.Commit().Node, "COMMIT");
            Expect(f, Sql.Rollback().Node, "ROLLBACK");
            Reject(f, Sql.Savepoint(new SqlName(["schema", "sp"])).Node);
            Expect(f, Sql.ReleaseSavepoint("sp").Node, $"RELEASE SAVEPOINT {I("sp")}");
        }
        const DatabaseFamily pg = DatabaseFamily.PostgreSql;
        const DatabaseFamily lite = DatabaseFamily.Sqlite;
        var profile = new Writer(pg).Profile;
        var partial = Sql.CreateIndex("partial_ix").On(table, id);
        var predicate = partial.Where(profile, "{0} = {0}", SqlTemplatePart.From(Sql.Literal(1L))).ToCommand().Node;
        Expect(pg, predicate, "CREATE INDEX \"partial_ix\" ON \"Book\" (\"Id\" ASC) WHERE (1 = 1)");
        Reject(pg, partial.Where(profile, "{0} > 0", SqlTemplatePart.From(Sql.Value(3L))).ToCommand().Node);
        Expect(pg, RoutineComment(), "COMMENT ON FUNCTION \"ddl_routine\"(IN BIGINT, OUT TEXT) IS 'ordered roles'");
        var domains = DomainCommands();
        Expect(pg, domains[0], "CREATE DOMAIN \"ddl_amount\" AS BIGINT CONSTRAINT \"positive\" CHECK ((VALUE) > 0 AND (VALUE) > 0)");
        Expect(pg, domains[1], "ALTER DOMAIN \"ddl_amount\" ADD CONSTRAINT \"small\" CHECK ((VALUE) < 9)");
        foreach (var family in new[] { lite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            foreach (var definition in domains) Reject(family, definition);
        var w = new Writer(pg);
        try { DdlStatementRenderer.TryWrite(Sql.Value<long>().Node, w); throw new InvalidOperationException("Unscoped VALUE rendered."); }
        catch (KordaOrmException e) when (e.Code == "KORM-SCOPE-001" && w.Sql.Length == 0) { }
        Expect(pg, Sql.CreateType("mood").AsEnum("can't", "calm").ToCommand().Node, "CREATE TYPE \"mood\" AS ENUM ('can''t', 'calm')");
        var label = Sql.Literal("later", SqlTypes.Text);
        Expect(pg, Sql.AlterType("mood").RenameValue(label).To("next").ToCommand().Node, "ALTER TYPE \"mood\" RENAME VALUE 'later' TO 'next'");
        Expect(pg, Sql.CreateType("mood").AsEnum(label).ToCommand().Node, "CREATE TYPE \"mood\" AS ENUM ('later')");
        Expect(pg, Sql.CommentOnColumn(new(["Book", "Id"])).Is("Joe's ID").ToCommand().Node,
            "COMMENT ON COLUMN \"Book\".\"Id\" IS 'Joe''s ID'");
        Expect(pg, Sql.RevokeGrantOptionFor(SqlPrivilege.Select).On(N("Book")).FromPublic().ToCommand().Node,
            "REVOKE GRANT OPTION FOR SELECT ON TABLE \"Book\" FROM PUBLIC");
        Expect(pg, Sql.CreateSchema("a").Authorization(N("o")).ToCommand().Node, "CREATE SCHEMA \"a\" AUTHORIZATION \"o\"");
        Expect(pg, Sql.CreateSequence("s").StartWith(5).NoMaxValue().NoCycle().ToCommand().Node,
            "CREATE SEQUENCE \"s\" START WITH 5 NO MAXVALUE NO CYCLE");
        Expect(pg, Sql.CreateDomain("price").As(SqlTypes.Int64).Default(9L, SqlTypes.Int64).ToCommand().Node,
            "CREATE DOMAIN \"price\" AS BIGINT DEFAULT 9");
        Expect(pg, Sql.TruncateTable("Book").RestartIdentity().Cascade().ToCommand().Node, "TRUNCATE TABLE \"Book\" RESTART IDENTITY CASCADE");
        Expect(pg, Sql.Begin(Sql.NullStatement()).Node, "DO $$ BEGIN NULL; END $$");
        Expect(pg, Sql.DropTypeIfExists(new SqlName(["library", "state"]), N("mood")).Cascade().ToCommand().Node,
            "DROP TYPE IF EXISTS \"library\".\"state\", \"mood\" CASCADE");
        Expect(pg, Sql.AlterSchema("old").RenameTo(new SqlName(["catalog", "new"])).ToCommand().Node,
            "ALTER SCHEMA \"old\" RENAME TO \"new\"");
        Expect(pg, Sql.SetCatalog(new SqlName(["catalog", "archive"])).Node, "SET search_path = \"archive\"");
        Expect(pg, Sql.SetCatalog("Archive").Node, "SET search_path = \"Archive\"");
        Expect(DatabaseFamily.MariaDb, Sql.SetSchema("Archive").Node, "USE `Archive`");
        Expect(lite, Sql.AlterTable("Book").RenameColumn(N("Price")).To(N("Cost")).ToCommand().Node,
            "ALTER TABLE \"Book\" RENAME COLUMN \"Price\" TO \"Cost\"");
        Expect(lite, Sql.DropViewIfExists("v").ToCommand().Node, "DROP VIEW IF EXISTS \"v\"");
        Reject(lite, Sql.AlterTable("Book").AlterColumn(N("Price")).SetNotNull().ToCommand().Node);
        Reject(lite, Sql.CommentOnTable(N("Book")).Remove().ToCommand().Node);
        Reject(lite, Sql.Begin().Node);
        Reject(DatabaseFamily.MySql, Sql.CreateIndexIfNotExists("ix").On(table, id).ToCommand().Node);
        Reject(pg, Sql.Set("n", new Param<long>("s", SqlTypes.Int64)).Node);
    }

    internal static void WriteDatabaseFixtures(string directory)
    {
        Directory.CreateDirectory(directory);
        WriteOperations(directory, "PostgreSql.routine.sql", [RoutineComment()], DatabaseFamily.PostgreSql);
        WriteOperations(directory, "PostgreSql.domain.sql", DomainCommands(), DatabaseFamily.PostgreSql);
        var name = N("ddl_book");
        var table = Table.Define(name);
        var create = Sql.CreateTable(name).Column("id", SqlTypes.Int64).Column("price", SqlTypes.NullableInt64)
            .PrimaryKey(N("id")).ToCommand();
        var view = Sql.CreateView(N("ddl_view"), N("n")).As(Sql.Select(Sql.Literal(19L, SqlTypes.Int64))).ToCommand();
        var index = Sql.CreateIndex("ddl_price_ix").On(table, table.Column("price", SqlTypes.NullableInt64)).ToCommand();
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            if (family is DatabaseFamily.PostgreSql or DatabaseFamily.MariaDb)
            {
                var sequence = Sql.Sequence(N("ddl_seq"), SqlTypes.Int16);
                WriteOperations(directory, family + ".sequence.sql",
                    [Sql.CreateSequence(sequence).StartWith(3).IncrementBy(Sql.Literal((short)2)).ToCommand().Node,
                     Sql.AlterSequence(sequence).RestartWith(Sql.Literal((short)9)).ToCommand().Node], family);
            }
            var dropIndex = Sql.DropIndex("ddl_price_ix");
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb) dropIndex = dropIndex.On(name);
            SqlNode[] operations = [create.Node, view.Node, index.Node, Sql.DropView("ddl_view").ToCommand().Node,
                dropIndex.ToCommand().Node, Sql.DropTable(name).ToCommand().Node];
            if (family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite)
                operations[2] = Sql.CreateIndex("ddl_price_ix").On(table, table.Column("price", SqlTypes.NullableInt64))
                    .Where(new Writer(family).Profile, "{0} = {0}", SqlTemplatePart.From(Sql.Literal(1L))).ToCommand().Node;
            WriteOperations(directory, family + ".sql", operations, family);
            WriteOperations(directory, family + ".tx.sql",
                [Sql.StartTransaction().Node, Sql.Savepoint("ddl_sp").Node, Sql.Rollback().ToSavepoint("ddl_sp").Node,
                 Sql.ReleaseSavepoint("ddl_sp").Node, Sql.Commit().Node, Sql.Rollback().Node], family);
        }
    }

    private static void WriteOperations(string directory, string filename, SqlNode[] operations, DatabaseFamily family)
    {
        var lines = new List<string>();
        foreach (var operation in operations)
        {
            var writer = new Writer(family);
            if (!DdlStatementRenderer.TryWrite(operation, writer)) throw new InvalidOperationException("Expected DDL.");
            lines.Add(writer.Sql);
        }
        File.WriteAllLines(Path.Combine(directory, filename), lines);
    }

    private static void Expect(DatabaseFamily family, SqlNode node, string expected)
    {
        var w = new Writer(family);
        if (!DdlStatementRenderer.TryWrite(node, w) || w.Sql != expected)
            throw new InvalidOperationException($"Expected {family} '{expected}', got '{w.Sql}'.");
    }

    private static void Reject(DatabaseFamily family, SqlNode node)
    {
        var w = new Writer(family);
        try { DdlStatementRenderer.TryWrite(node, w); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-004" && e.Profile == w.Profile && w.Sql.Length == 0) { return; }
        throw new InvalidOperationException("Unsupported grammar reached the writer.");
    }

    private sealed class Writer(DatabaseFamily family) : ISqlWriter
    {
        private readonly StringBuilder sql = new();
        public string Sql => sql.ToString();
        public SqlProfile Profile { get; } = new(family, family switch
        {
            DatabaseFamily.PostgreSql => new Version(18, 0), DatabaseFamily.Sqlite => new Version(3, 45),
            DatabaseFamily.MySql => new Version(8, 4), _ => new Version(11, 8)
        }, family switch
        {
            DatabaseFamily.PostgreSql => new Version(19, 0), DatabaseFamily.Sqlite => new Version(4, 0),
            DatabaseFamily.MySql => new Version(8, 5), _ => new Version(11, 9)
        }, family == DatabaseFamily.PostgreSql ? PlaceholderStyle.Numbered : PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);
        public void Write(string s) => sql.Append(s);
        public string Quote(SqlName name)
        {
            string q = Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
            return string.Join(".", name.Segments.Select(s => q + s.Replace(q, q + q, StringComparison.Ordinal) + q));
        }
        public void Visit(SqlNode node, int parentPrecedence)
        {
            switch (node)
            {
                case SelectNode { From: null, Projection: [{ Expression: LiteralNode literal }] }:
                    Write("SELECT "); Visit(literal, 0); break;
                case SqlFragmentNode fragment: SqlFragmentWriter.Write(fragment, this); break;
                case CompareNode { Comparison: ComparisonKind.Gt or ComparisonKind.Lt } c:
                    Visit(c.Left, 0); Write(c.Comparison == ComparisonKind.Gt ? " > " : " < "); Visit(c.Right, 0); break;
                case JunctionNode { Operation: BooleanKind.And } j:
                    Visit(j.Left, 0); Write(" AND "); Visit(j.Right, 0); break;
                case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); break;
                case LiteralNode { Value: TypedLiteral.TextValue s }: Write("'" + s.Value.Replace("'", "''", StringComparison.Ordinal) + "'"); break;
                default: throw new InvalidOperationException("Unexpected dialect operand " + node.Kind);
            }
        }
        public void VisitCore(SqlNode node, int parentPrecedence) => Visit(node, parentPrecedence);
        public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint) =>
            throw new InvalidOperationException("Unexpected DDL parameter.");
    }
}
