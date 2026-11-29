using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

internal static partial class Program
{
    private static readonly Table Books = Table.Define(new(["books"]));
    private static readonly Table Source = Table.Define(new(["incoming"]));
    private static readonly Field<long> Id = Books.Column("id", SqlTypes.Int64);
    private static readonly Field<long> A = Books.Column("a", SqlTypes.Int64);
    private static readonly Field<long> B = Books.Column("b", SqlTypes.Int64);
    private static readonly Field<long> C = Books.Column("c", SqlTypes.Int64);
    private static readonly Field<long> SourceId = Source.Column("id", SqlTypes.Int64);
    private static readonly Field<long> X = Source.Column("x", SqlTypes.Int64);
    private static readonly Field<long> Y = Source.Column("y", SqlTypes.Int64);

    static partial void Degrees(Field<long>[] columns, ref bool ran);
    public static void Main(string[] args)
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported);
        bool ran = false;
        Degrees(Enumerable.Range(1, 22).Select(i => Books.Column("c" + i, SqlTypes.Int64)).ToArray(), ref ran);
        Check(ran);
        var start = Sql.Update(Books);
        var pair = Sql.Row(A, B);
        var swap = start.Set(pair, Sql.Row(B, A)).Set(C, 8L).Where(Id.Eq(1L));
        var correlated = start.Set(pair, Sql.Select(X, Y).From(Source).Where(SourceId.Eq(Id))).AllRows();
        var allSource = start.Set(pair, Sql.Select(X, Y).From(Source)).AllRows();
        var singleton = start.Set(Sql.Row(A), Sql.Select(X).From(Source).Where(SourceId.Eq(Id))).AllRows();
        var valueOnly = start.Set(pair, Sql.Select(Sql.Literal(7L, SqlTypes.Int64), Sql.Literal(8L, SqlTypes.Int64))).AllRows();
        var values = start.Set(pair, Sql.Row(Sql.Value(3L, SqlTypes.Int64), Sql.Value(4L, SqlTypes.Int64))).AllRows();
        var objects = ((UpdateNode)values.Node).Assignments;
        Check(objects.Length == 1 && ((UpdateNode)start.Node).Assignments.IsEmpty);
        var row = (RowValueNode)objects[0].Value;
        long Captured(int i) => values.Captured.GetCaptured(new Param<long>(((ParameterNode)row.Items[i]).Slot, "p", SqlTypes.Int64)).Value;
        Check(Captured(0) == 3 && Captured(1) == 4);
        Fail("KORM-QUERY-003", () => DmlValidator.Validate(start.Set(pair, Sql.Row(B, A)).Node, [], "Update"));
        Fail("KORM-QUERY-002", () => swap.Set(A, 1L));
        Fail("KORM-QUERY-002", () => start.Set(A, 1L).Set(pair, Sql.Row(A, A)));
        Fail("KORM-QUERY-002", () => start.Set(Sql.Row(X, B), Sql.Row(A, A)));
        Fail("KORM-QUERY-002", () => start.Set(Sql.Row(A, A), Sql.Row(A, B)));
        Fail("KORM-QUERY-002", () => start.Set(Sql.Row(Sql.Literal(1L, SqlTypes.Int64)), Sql.Row(A)));
        Fail("KORM-QUERY-002", () => start.Set(Sql.Row(new IField[] { A, B }), Sql.Row(new IField[] { A })));
        Fail("KORM-TYPE-003", () => start.Set(Sql.Row(new IField[] { A }), Sql.Row(new IField[] { Source.Column("v", SqlTypes.Text) })));
        Fail("KORM-SCOPE-001", () => DmlValidator.Validate(start.Set(pair, Sql.Row(X,Y)).AllRows().Node, [], "Update"));
        DmlValidator.Validate(start.Set(pair, Sql.Row(X,Y)).From(Source).AllRows().Node, [], "Update");
        DmlValidator.Validate(start.Set(Sql.Row(new IField[] { A, B }), Sql.Select(X, Y).From(Source)).AllRows().Node, [], "Update");

        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var path = Path.Combine(args[0], family.ToString());
            Directory.CreateDirectory(path);
            VerifyMutationPredicates(path, family);
            VerifyMutationTail(path, family);
            string Emit(string name, UpdateBuilder update)
            {
                var command = (UpdateNode)update.Node;
                DmlValidator.Validate(command, [], "Update");
                var writer = new LeafWriter(family);
                MutationStatementRenderer.Write(command, writer);
                File.WriteAllText(Path.Combine(path, name + ".sql"), writer.Text);
                return writer.Text;
            }
            Emit("constant", valueOnly);
            Emit("scalar", singleton);
            var bound = Emit("bound", values);
            var (first, second) = family == DatabaseFamily.PostgreSql ? ("$1", "$2") : ("@p0", "@p1");
            Check(bound.Contains(first, StringComparison.Ordinal) && bound.Contains(second, StringComparison.Ordinal));
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            {
                Fail("KORM-DIALECT-007", () => Emit("bad-swap", swap));
                Fail("KORM-DIALECT-001", () => Emit("multi-query", correlated));
                Check(!File.Exists(Path.Combine(path, "bad-swap.sql")));
            }
            else
            {
                Emit("swap", swap);
                var sql = Emit("correlated", correlated);
                Check(sql.Split("SELECT", StringSplitOptions.None).Length == 2);
                Emit("multi", allSource);
            }
        }
        Console.WriteLine("Typed and runtime-degree row assignments, scopes, ordering, bind capture and profile validation passed.");
    }

    private static void Check(bool value)
    {
        if (!value) throw new InvalidOperationException("UPDATE row assignment assertion failed.");
    }

    private static void Fail(string expected, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == expected) { return; }
        throw new InvalidOperationException("Expected " + expected);
    }

    // The fixture supplies only the leaf grammar delegated by the product's assignment-list renderer.
    private sealed class LeafWriter(DatabaseFamily family) : ISqlWriter
    {
        private readonly StringBuilder text = new();
        private int slots;
        private readonly Dictionary<RelationId, string> aliases = new() { [Books.Id] = "books", [Source.Id] = "incoming" };
        internal List<ParameterOccurrence> Occurrences { get; } = [];
        internal void Register(Table table) => aliases[table.Id] = table.Node.Alias ?? table.Node.Name.Segments[^1];
        public SqlProfile Profile { get; } = ProfileFor(family);
        private static SqlProfile ProfileFor(DatabaseFamily family)
        {
            (Version min, Version max) = family switch
            {
                DatabaseFamily.PostgreSql => (new Version(18, 0), new Version(19, 0)),
                DatabaseFamily.Sqlite => (new Version(3, 45), new Version(4, 0)),
                DatabaseFamily.MySql => (new Version(8, 4), new Version(8, 5)),
                _ => (new Version(11, 8), new Version(11, 9))
            };
            return new(family, min, max, family == DatabaseFamily.PostgreSql ? PlaceholderStyle.Numbered :
                PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);
        }
        public string Text => text.ToString();
        public void Write(string value) => text.Append(value);
        public string Quote(SqlName name)
        {
            var mark = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
            return string.Join(".", name.Segments.Select(segment => mark + segment.Replace(mark, mark + mark) + mark));
        }
        public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
        {
            var ordinal = slots++;
            var name = family == DatabaseFamily.PostgreSql ? string.Empty : "p" + ordinal.ToString(CultureInfo.InvariantCulture);
            Occurrences.Add(new ParameterOccurrence(slot, index, ordinal, name, type) { Constraint = constraint });
            return name.Length == 0 ? "$" + (ordinal + 1).ToString(CultureInfo.InvariantCulture) : "@" + name;
        }
        public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
        public void Visit(SqlNode node, int precedence)
        {
            if (AtomSqlWriter.TryWrite(node, this)) return;
            switch (node)
            {
                case SqlFragmentTableNode relation:
                    SqlFragmentWriter.WriteTable(relation, this); break;
                case SqlFragmentNode fragment:
                    SqlFragmentWriter.Write(fragment, this); break;
                case JunctionNode junction:
                    Write("("); Visit(junction.Left, 0); Write(junction.Operation == BooleanKind.And ? " AND " : " OR ");
                    Visit(junction.Right, 0); Write(")"); break;
                case NotNode not:
                    Write("NOT ("); Visit(not.Expression, 0); Write(")"); break;
                case TruthNode truth:
                    Write(truth.Value switch { true => "TRUE", false => "FALSE", null => "NULL" }); break;
                case ExistsNode exists:
                    Write("EXISTS ("); Visit(exists.Query, 0); Write(")"); break;
                case TableNode source:
                    Write(Quote(source.Name));
                    if (source.Alias is not null) Write(" AS " + Quote(new([source.Alias])));
                    break;
                case ColumnNode column:
                    Write(Quote(new([aliases[column.Relation]])) + "." + Quote(column.Name));
                    break;
                case SelectNode query:
                    Write("SELECT ");
                    for (int i = 0; i < query.Projection.Length; i++)
                    {
                        if (i > 0) Write(", ");
                        Visit(query.Projection[i].Expression, 0);
                    }
                    if (query.From is TableNode table) Write(" FROM " + Quote(table.Name));
                    if (query.Where is { } where) { Write(" WHERE "); Visit(where, 0); }
                    break;
                case CompareNode { Comparison: ComparisonKind.Eq } comparison:
                    Visit(comparison.Left, 0); Write(" = "); Visit(comparison.Right, 0); break;
                case LiteralNode { Value: TypedLiteral.IntegerValue number }:
                    Write(number.Value.ToString(CultureInfo.InvariantCulture)); break;
                case ParameterNode parameter:
                    Write(NextParameter(parameter.Slot, -1, parameter.Type, ParameterValueConstraint.None)); break;
                default: throw new InvalidOperationException("Unexpected fixture expression " + node.Kind);
            }
        }
    }
}
