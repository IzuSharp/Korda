#pragma checksum "Views/Orders.korda" "{8829d00f-11b8-4213-878b-770e8597ac16}" "087f53f770b875136e38e3933f4e5de121a882df3b37c896656de5579aafa05d"
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

public sealed record Reading(int Value);

internal static class Program
{
    private static readonly List<string> Events = [];

    private static T Read<T>(T value, string label)
    {
        Events.Add(label);
        return value;
    }

    private static string caller = "";

    private static int Record(int value, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0,
        [CallerArgumentExpression(nameof(value))] string expression = "")
    {
        caller = file + "\n" + line + "\n" + expression + "\ncafé";
        return value;
    }

    private static string CurrentDocument([CallerFilePath] string file = "") => file;

    private static int Query(SqliteConnection connection, SqliteServices services, int limit, long value) =>
#line 81 "Views/Orders.korda"
        Record(Sql.Select(Sql.Value(value: checked((int)Read(value, "value")), type: SqlTypes.Int32))
            .First(OrmSession.Borrow(services: Read(services, "services"), connection: Read(connection, "connection"),
                profile: SqliteProfile.Create(Read(limit, "profile")))));
#line default

#if PCB26_WARNING
#line 91 "Views/Orders.korda"
#warning PCB26 original diagnostic
#line default
#endif

    private static Task<int> Filtered(SqliteConnection db, SqliteServices services, int limit, int threshold, CancellationToken token) =>
        Sql.Select(Sql.Literal(42)).Where(Sql.Value(Read(4, "left")).Ge(Read(threshold, "right"))).SingleOrDefaultAsync(
            cancellationToken: Read(token, "token"), session: OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));

    private static int CaptureAtDefinition(SqliteConnection db, SqliteServices services, int limit, int value)
    {
        var query = Sql.Select(Sql.Value(Read(value, "capture")).Add(Sql.One()));
        value = Read(value + 10, "changed");
        return checked((int)query.Single(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)));
    }

#if EXPLICIT_RUNTIME_DTO
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Exercise the generated DTO mapper at runtime.")]
#endif
    private static Reading ReadDto(OrmSession session) =>
        Sql.Select(Sql.Project<Reading>(Sql.One().As(_ => "Value"))).First(session);

    private static string FaultProbe(SqliteConnection db, SqliteServices services) =>
        Sql.Select(Sql.Upper(Sql.Value("abc"))).First(OrmSession.Borrow(db, SqliteProfile.Create(), services));

    private static JsonText? JsonMember(Func<JsonText?> read, OrmSession session) =>
        Sql.Select(Json.Value(Sql.Value(read(), Sql.GetDataType<JsonText?>()), JsonPath.Property("n"))).Single(session);

    private static bool HasJsonMember(Func<JsonText?> read, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Json.Exists(Sql.Value(read(), Sql.GetDataType<JsonText?>()), JsonPath.Property("n"))).ToList(session).Count != 0;

    private static void CheckJsonMember(OrmSession session)
    {
        foreach (var (input, expectedValue, expectedPresence) in new (string?, string?, bool)[]
        {
            (null, null, false), ("{}", null, false), ("""{"n":null}""", "null", true),
            ("""{"n":"null"}""", "\"null\"", true)
        })
        {
            int reads = 0;
            JsonText? ReadDocument() { reads++; return input is null ? null : JsonText.Parse(input); }
            var value = JsonMember(ReadDocument, session);
            bool present = HasJsonMember(ReadDocument, session);
            if (value?.ToString() != expectedValue || present != expectedPresence || reads != 2)
                throw new InvalidDataException($"Wrong JSON member for {input ?? "SQL NULL"}: {value}, {present}, {reads} reads.");
        }
    }

    public static void Main(string[] args)
    {
        if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected a native executable.");
        bool enabled = args[0] is "Auto" or "Require";
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var probeServices = new SqliteServices(SqliteProfile.Create(), SqliteServices.DefaultCodecs);
        try
        {
            string value = FaultProbe(connection, probeServices);
            if (!enabled || value != "ABC") throw new Exception($"{args[0]} unexpectedly returned '{value}' from the fault probe.");
        }
        catch (NotSupportedException) when (!enabled)
        {
            // The Off binary executes the specific Fluent method removed by the linker.
        }
        var probeSession = OrmSession.Borrow(connection, SqliteProfile.Create(), probeServices);
        CheckJsonMember(probeSession);
        CheckDeclared(connection, probeSession, enabled);
        foreach (int limit in new[] { 32766, 41 })
        {
            var profile = SqliteProfile.Create(limit);
            var services = new SqliteServices(profile, SqliteServices.DefaultCodecs);
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            int actual = Query(connection, services, limit, limit + 7);
            long after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            bool compiled = enabled && limit == 32766;
            // Runtime Value and frozen replay each create a fresh logical slot. The compiled
            // hit writes its frozen token directly. Exclude the second measuring slot itself.
            if ((after - before == 1) != compiled || actual != limit + 7 ||
                string.Join(',', Events) != "value,services,connection,profile")
                throw new InvalidOperationException($"Unexpected route, value or effects in {args[0]}, limit={limit}, slots={after - before - 1}.");
            Events.Clear();
            try { Query(connection, services, limit, long.MaxValue); throw new Exception("Overflow guard lost."); }
            catch (OverflowException) { }
            if (string.Join(',', Events) != "value") throw new Exception("Session ran after failed conversion.");
            Events.Clear();
            if (BoundScalar(OrmSession.Borrow(connection, profile, services), limit, limit + 19) != limit + 19 ||
                string.Join(",", Events) != "snapshot,session")
                throw new Exception("Explicit binding changed the installed consumer row or evaluation order.");
            foreach (int threshold in new[] { 4, 5 })
            {
                Events.Clear();
                before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                int filtered = Filtered(connection, services, limit, threshold, default).GetAwaiter().GetResult();
                after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                if (filtered != (threshold == 4 ? 42 : 0) || after - before - 1 != (compiled ? 0 : 2) ||
                    string.Join(',', Events) != "left,right,token,profile")
                    throw new Exception($"Filtered async route changed in {args[0]}, limit={limit}.");
            }
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            if (CaptureAtDefinition(connection, services, limit, 12) != 13 ||
                Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1 != (compiled ? 0 : 1) ||
                string.Join(',', Events) != "capture,changed,profile")
                throw new Exception("An SDK consumer moved a local capture past the intervening statement.");
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            string replaced = Sql.Select(Sql.Replace(replacement: Read("y", "replacement"),
                search: Sql.Lower(Read("O", "search")), text: Read("ox", "text")))
                .First(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services));
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (replaced != "yx" || slots != (compiled ? 0 : 3) || string.Join(',', Events) != "replacement,search,text,profile")
                throw new Exception("Raw text captures in the installed package changed parameter order or route.");
            Events.Clear();
            int conditional = Sql.Select(Read(limit == 32766, "selector") ? Sql.Two() : Sql.Zero())
                .First(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services));
            if (conditional != (limit == 32766 ? 2 : 0) || string.Join(',', Events) != "selector,profile")
                throw new Exception("The conditional projection selected the wrong template or evaluated the selector twice.");
            Events.Clear();
            int position = Sql.Select(Sql.Position(search: Read("b", "search"), source: Sql.Lower(Read("AB", "source"))))
                .Where(Sql.CharLength(Sql.Literal("ace")).Eq(Sql.Literal(3)))
                .First(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services));
            if (position != 2 || string.Join(',', Events) != "search,source,profile")
                throw new Exception("The installed package changed a Position operand or its nested text predicate.");
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            string slice = Sql.Select(Sql.Substring(length: Read(3, "length"), text: Sql.Lower(Sql.Value(Read("aBcDe", "text"))),
                start: Read(2, "start"))).Single(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services));
            if (slice != "bcd" || string.Join(',', Events) != "length,text,start,profile" ||
                Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1 != (compiled ? 0 : 3))
                throw new Exception("Substring lost a named operand, capture boundary or profile route.");
            Events.Clear();
            double magnitude = Sql.Select(Sql.Abs(Sql.Value(Read(-12.5, "number"))))
                .Single(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services));
            if (magnitude != 12.5 || string.Join(',', Events) != "number,profile")
                throw new Exception("The installed numeric scalar changed the stored value or evaluated it twice.");
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            long delta = Sql.Select(NumericFields.Subtract(right: Read(7L, "right"), left: Sql.Value(Read(-4294967300L, "left")).Negate()))
                .Single(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services));
            if (delta != 4294967293L || string.Join(',', Events) != "right,left,profile" ||
                Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1 != (compiled ? 0 : 2))
                throw new Exception("The promoted subtraction changed Int64 width, source order or capture route.");
            Events.Clear();
            double product = Sql.Select(Sql.Value(Read(-1.25, "left")).Abs().Multiply(Sql.Value(Read(-2.0, "right"))))
                .Single(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services));
            if (product != -2.5 || string.Join(',', Events) != "left,right,profile")
                throw new Exception("Nested floating arithmetic changed value or evaluation order.");
            var canceled = new CancellationToken(canceled: true);
            Events.Clear();
            try { _ = Filtered(connection, services, limit, 4, canceled); throw new Exception("Canceled call returned a task."); }
            catch (OperationCanceledException e) when (e.CancellationToken == canceled) { }
            if (string.Join(',', Events) != "left,right,token,profile") throw new Exception("Canceled filter changed argument order.");
            var session = OrmSession.Borrow(connection, profile, services);
            CheckDdl(connection, session);
            CheckJoinedTables(connection, session);
            var reading = ReadDto(session);
            if (reading.Value != 1) throw new Exception("Ordinary generated DTO mapping failed.");
        }
        File.WriteAllText(args[1], CurrentDocument() + "\n" + caller);
        Console.WriteLine($"{args[0]} native routes, capture effects, checked overflow and ordinary DTO mapping passed.");
    }
    private static void CheckDeclared(SqliteConnection connection, OrmSession session, bool compiled)
    {
        using var control = connection.CreateCommand();
        control.CommandText = "CREATE TABLE counters (x INTEGER, y INTEGER, z INTEGER)";
        control.ExecuteNonQuery();
        const string insert = "INSERT INTO counters (x, y, z) VALUES ({1}, {0}, {1})";
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        int count = Sql.Command(remainingBindings: Sql.Value(Read(42, "second")), firstBinding: Sql.Value(Read(7, "first")),
                text: insert, profile: SqliteProfile.Create())
            .Execute(Read(session, "session"));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (count != 1 || slots != (compiled ? 0 : 2) || string.Join(',', Events) != "second,first,session")
            throw new Exception("Declared command changed the count, capture route or operand order.");
        Events.Clear();
        var token = new CancellationToken(canceled: true);
        try
        {
            MutationExecutionExtensions.ExecuteAsync(cancellationToken: Read(token, "token"), session: Read(session, "session"),
                command: Sql.Command(SqliteProfile.Create(), insert, Sql.Value(Read(1, "first")), Sql.Value(Read(2, "second"))))
                .GetAwaiter().GetResult();
            throw new Exception("Canceled declared command completed.");
        }
        catch (OperationCanceledException error) when (error.CancellationToken == token) { }
        control.CommandText = "SELECT x || ',' || y || ',' || z || ',' || count(*) FROM counters";
        if (control.ExecuteScalar() as string != "42,7,42,1" || string.Join(',', Events) != "token,session,first,second")
            throw new Exception("Declared command changed physical parameters, cancellation or named argument order.");
        Events.Clear();
        before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        int updated = Sql.Command(SqliteProfile.Create(), "UPDATE counters SET x={1}, z={1} WHERE y={0}",
            SqlTemplatePart.From(field: Sql.Value(Read(7, "key"))), SqlTemplatePart.From(Sql.Value(Read(29, "target"))))
            .ExecuteAsync(Read(session, "session")).GetAwaiter().GetResult();
        slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (updated != 1 || slots != (compiled ? 0 : 2) || (string?)control.ExecuteScalar() != "29,7,29,1" ||
            string.Join(',', Events) != "key,target,session")
            throw new Exception("SQL template witnesses changed a repeated value, capture order or execution route.");
        Events.Clear();
        before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        int changed = Sql.Fragment(SqliteProfile.Create(), "UPDATE counters SET z={1} WHERE {0}",
            SqlTemplatePart.From(predicate: Sql.Value(Read(5, "left")).Lt(Sql.Value(Read(9, "right")))),
            SqlTemplatePart.From(Sql.Value(Read(-10, "target")))).AsCommand().Execute(session);
        slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (changed != 1 || slots != (compiled ? 0 : 3) || (string?)control.ExecuteScalar() != "29,7,-10,1" ||
            string.Join(',', Events) != "left,right,target")
            throw new Exception("Declared fragment changed predicate semantics, physical inputs or evaluation order.");
        int removed = Sql.Command(text: "DELETE FROM counters WHERE y=7", profile: SqliteProfile.Create()).Execute(session);
        control.CommandText = "SELECT count(*) FROM counters";
        if (removed != 1 || (long)control.ExecuteScalar()! != 0L) throw new Exception("Zero-hole declared command lost its effect.");
        int rawAdded = Sql.Raw(text: "INSERT INTO counters (x,y,z) VALUES (42,'{9}?',7)", profile: SqliteProfile.Create())
            .AsCommand().Execute(session);
        control.CommandText = "SELECT y FROM counters WHERE x=42 AND z=7";
        if (rawAdded != 1 || (string?)control.ExecuteScalar() != "{9}?") throw new Exception("Raw DML changed literal SQL.");
        int rawRemoved = Sql.Raw(SqliteProfile.Create(), "DELETE FROM counters").AsCommand(allowAllRows: true).Execute(session);
        control.CommandText = "SELECT count(*) FROM counters";
        if (rawRemoved != 1 || (long)control.ExecuteScalar()! != 0L) throw new Exception("Raw DML lost explicit all-row permission.");
        control.CommandText = "CREATE TABLE typed_input (label TEXT, serial INTEGER, scale REAL)";
        control.ExecuteNonQuery();
        Events.Clear();
        before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        int added = Sql.Command(SqliteProfile.Create(), "INSERT INTO typed_input VALUES ({2},{0},{1})",
            SqlTemplatePart.From(Sql.Value(Read(4294967297L, "serial"))), SqlTemplatePart.From(Sql.Value(Read(-1.25d, "scale"))),
            SqlTemplatePart.From(Sql.Value(Read("north", "label")))).Execute(session);
        slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        control.CommandText = "SELECT label,serial,scale FROM typed_input";
        using var row = control.ExecuteReader();
        if (added != 1 || !row.Read() || row.GetString(0) != "north" || row.GetInt64(1) != 4294967297L ||
            row.GetDouble(2) != -1.25d || row.Read() || slots != (compiled ? 0 : 3) ||
            string.Join(',', Events) != "serial,scale,label")
            throw new Exception("Declared SQL changed a mixed scalar value, evaluation order or capture count.");
    }

    private static void CheckJoinedTables(SqliteConnection db, OrmSession session)
    {
        using var setup = db.CreateCommand();
        setup.CommandText = "CREATE TABLE join_left (id INTEGER PRIMARY KEY, value INTEGER NOT NULL); " +
            "CREATE TABLE join_right (id INTEGER PRIMARY KEY); INSERT INTO join_left VALUES(3, 17); INSERT INTO join_right VALUES(3)";
        setup.ExecuteNonQuery();
        var left = Table.Define(Sql.Name("join_left"));
        var right = Table.Define(Sql.Name("join_right"));
        var matching = JoinOperations.InnerJoin(Sql.Select(left.Column("value", SqlTypes.Int32)).From(left), right)
            .Using(Sql.JoinColumns(left.Column("id", SqlTypes.Int32), right.Column("id", SqlTypes.Int32)));
        if (matching.First(session) != 17) throw new Exception("The retained USING operands no longer select the matching row.");
        long mark = Table.Define(Sql.Name("probe")).Id.Value;
        int grouped = Sql.Select(left.Column("value", SqlTypes.Int32))
            .From(JoinOperations.LeftJoin(left, Sql.Name("join_right")).On(Sql.True())).First(session);
        if (grouped != 17 || Table.Define(Sql.Name("probe")).Id.Value != mark + 3)
            throw new Exception("The grouped join changed its row or relation-allocation order.");
        setup.CommandText = "INSERT INTO join_left VALUES(5, 31); INSERT INTO join_right VALUES(11)";
        setup.ExecuteNonQuery();
        int keyed = JoinOperations.InnerJoin(Sql.Select(left.Column("value", SqlTypes.Int32)).From(left),
            new JoinPath(right, Sql.ForeignKey(left.Column("id", SqlTypes.Int32))
                .References(right, right.Column("id", SqlTypes.Int32)))).Single(session);
        if (keyed != 17) throw new Exception("The declared foreign key did not isolate the matching row.");
        int usingColumns = Sql.Select(Sql.Literal(JoinOperations.InnerJoin(left, right).Using(
            Sql.JoinColumns(left.Column("id", SqlTypes.Int32), right.Column("id", SqlTypes.Int32))).GetUsing().Length))
            .From(JoinOperations.InnerJoin(left, right).Using(
                Sql.JoinColumns(left.Column("id", SqlTypes.Int32), right.Column("id", SqlTypes.Int32)))).Single(session);
        if (usingColumns != 1) throw new Exception("Joined table inspection lost its USING column.");
        long beforeFilters = Table.Define(Sql.Name("filter_before")).Id.Value;
        int qualified = SelectFilters.Qualify(Sql.Select(left.Column("value", SqlTypes.Int32)).From(left),
            Sql.Literal(true)).OrderBy(left.Column("value", SqlTypes.Int32).Desc()).First(session);
        int distinct = QueryOperations.DistinctOn(Sql.Select(left.Column("value", SqlTypes.Int32)).From(left),
            left.Column("id", SqlTypes.Int32)).OrderBy(left.Column("id", SqlTypes.Int32).Asc()).First(session);
        long afterFilters = Table.Define(Sql.Name("filter_after")).Id.Value;
        if ((qualified, distinct) != (31, 17) || afterFilters - beforeFilters != 4)
            throw new Exception($"QUALIFY or DISTINCT ON changed ordered rows or render allocations: {qualified}, {distinct}, {afterFilters - beforeFilters}.");
        long beforeCancel = Table.Define(Sql.Name("cancel_before")).Id.Value;
        try
        {
            _ = SelectFilters.Qualify(Sql.Select(left.Column("value", SqlTypes.Int32)).From(left), Sql.Literal(true))
                .FirstAsync(session, new CancellationToken(canceled: true)).GetAwaiter().GetResult();
            throw new Exception("The canceled filter query executed.");
        }
        catch (OperationCanceledException) { }
        if (Table.Define(Sql.Name("cancel_after")).Id.Value != beforeCancel + 1)
            throw new Exception("A canceled terminal reserved renderer identities.");
        setup.CommandText = "DROP TABLE join_right; DROP TABLE join_left";
        setup.ExecuteNonQuery();
    }

    private static void CheckDdl(SqliteConnection db, OrmSession session)
    {
        long before = Sql.NamedTable(Sql.Name("probe")).Id.Value;
        Sql.CreateTable(Sql.NamedTable(Sql.Name("operand table"))).Column(Sql.Name("v"), SqlTypes.Int32)
            .PrimaryKey("v").ToCommand().Execute(session);
        long after = Sql.NamedTable(Sql.Name("probe")).Id.Value;
        if (after != before + 3) throw new Exception("Creating a physical table did not evaluate the original table declaration once.");
        var retained = Table.Define(Sql.Name("operand table"));
        Sql.CreateIndex("retained_index").On(retained, new IField[] { retained.Column("v", SqlTypes.Int32) })
            .ToCommand().Execute(session);
        Sql.CreateView("checked_view", new string[] { "payload" }).As(Sql.Select(Sql.Literal(29)))
            .WithOrReplace(Sql.CreateTable("source").Column("id", SqlTypes.Int32).GetTableElements().IsEmpty)
            .ToCommand().Execute(session);
        using (var evidence = db.CreateCommand())
        {
            evidence.CommandText = "SELECT payload FROM checked_view WHERE EXISTS (SELECT 1 FROM sqlite_schema WHERE type='index' AND name='retained_index')";
            if (Convert.ToInt32(evidence.ExecuteScalar()) != 29)
                throw new Exception("The retained index or the inspected view projection changed.");
            evidence.CommandText = "DROP VIEW checked_view";
            evidence.ExecuteNonQuery();
        }
        Sql.DropTable(Sql.NamedTable(Sql.Name("operand table"))).ToCommand().Execute(session);

        static OrmSession FailSession() => throw new InvalidOperationException("DDL session probe");
        long mark = Sql.NamedTable(Sql.Name("probe")).Id.Value;
        try
        {
            DdlExecutionExtensions.Execute(session: FailSession(), command: Sql.DropTable(Sql.NamedTable(Sql.Name("unused"))).ToCommand());
            throw new Exception("The failing session returned.");
        }
        catch (InvalidOperationException error) when (error.Message == "DDL session probe") { }
        if (Sql.NamedTable(Sql.Name("probe")).Id.Value != mark + 1) throw new Exception("A later named argument ran before the failing session.");

        mark = Sql.NamedTable(Sql.Name("probe")).Id.Value;
        try
        {
            DdlExecutionExtensions.Execute(command: Sql.DropTable(Sql.NamedTable(Sql.Name("unused"))).ToCommand(), session: FailSession());
            throw new Exception("The failing session returned.");
        }
        catch (InvalidOperationException error) when (error.Message == "DDL session probe") { }
        if (Sql.NamedTable(Sql.Name("probe")).Id.Value != mark + 3) throw new Exception("A preceding table declaration did not run exactly once.");

        using var control = db.CreateCommand();
        control.CommandText = "CREATE TABLE \"Mi x.ed\"(v INTEGER)";
        control.ExecuteNonQuery();
        control.CommandText = "CREATE VIEW \"Mi view\" AS SELECT v FROM \"Mi x.ed\"";
        control.ExecuteNonQuery();
        control.CommandText = "DROP VIEW IF EXISTS no_such_view";
        int expected = control.ExecuteNonQuery();
        int sync = Sql.DropViewIfExists("Mi view").ToCommand().Execute(session);
        if (sync != expected) throw new Exception($"DDL changed the provider's result from {expected} to {sync}.");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        try
        {
            DdlExecutionExtensions.ExecuteAsync(cancellationToken: canceled.Token, session: session,
                command: Sql.DropTableIfExists("Mi x.ed").ToCommand()).GetAwaiter().GetResult();
            throw new Exception("Canceled DDL completed.");
        }
        catch (OperationCanceledException error) when (error.CancellationToken == canceled.Token) { }
        control.CommandText = "SELECT COUNT(*) FROM sqlite_schema WHERE name IN ('Mi view','Mi x.ed')";
        if ((long)control.ExecuteScalar()! != 1L) throw new Exception("The table changed before cancellation.");
        const string oldName = "Mi x.ed", newName = "Mi renamed";
        int renamed = Sql.AlterTable(Sql.Name(oldName)).RenameTo(Sql.Name(newName)).ToCommand().Execute(session);
        control.CommandText = "SELECT COUNT(*) FROM sqlite_schema WHERE name = 'Mi renamed'";
        if (renamed != expected || (long)control.ExecuteScalar()! != 1L)
            throw new Exception("Compiled ALTER TABLE did not rename the quoted identifier.");
        int asyncCount = Sql.DropTable(Sql.Name(newName)).ToCommand().ExecuteAsync(session).GetAwaiter().GetResult();
        if (asyncCount != expected || (long)control.ExecuteScalar()! != 0L)
            throw new Exception("DDL did not preserve the provider count and table state.");
    }

    private static int BoundScalar(OrmSession session, int limit, int input)
    {
        var slot = Sql.Param("input", SqlTypes.Int32);
        return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(limit))
            .Bind(ParameterValues.Empty.With(slot, Read(input, "snapshot"))).First(Read(session, "session"));
    }
}
