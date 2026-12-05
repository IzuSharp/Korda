"""Execute SQL/JSON temporal extractions from typed values using an installed SQLite provider."""
from pathlib import Path
import json
import shutil
import sys


# Each literal selects one fixed temporal value from a mixed document. An opaque
# column or parameter does not prove which session setting the conversion needs.
CONTEXT = [
    ("DateOrderValue", "JsonValue", "NullableDate", "01/02/03", "temporal-date-order"),
    ("DateOrderQuery", "JsonQuery", "NullableTimestamp", "01/02/03 04:05:06", "temporal-date-order"),
    ("EqualMonthDayValue", "JsonValue", "NullableDate", "01/01/02", "temporal-date-order"),
    ("EqualMonthDayQuery", "JsonQuery", "NullableTimestamp", "12/12/11 04:05:06", "temporal-date-order"),
    ("CenturyDateValue", "JsonValue", "NullableDate", "01/01/40", "temporal-date-order"),
    ("LeapClockQuery", "JsonQuery", "NullableTime", "02/02/29 04:05:06", "temporal-date-order"),
    ("SessionZoneValue", "JsonValue", "NullableTimestampTz", "2024-01-01T00:00:00", "temporal-session-zone"),
    ("SessionZoneQuery", "JsonQuery", "NullableTimestampTz", "2024-01-01", "temporal-session-zone"),
    ("TransactionStartValue", "JsonValue", "NullableTime", "now", "temporal-transaction-start"),
    ("TransactionStartQuery", "JsonQuery", "NullableTimestamp", "tomorrow", "temporal-transaction-start"),
]


def write_context(app):
    for cls, mode in (("ContextQueries", "Auto"), ("OrdinaryContextQueries", "Off")):
        methods = []
        for name, receiver, target, value, _ in CONTEXT:
            doc = json.dumps({"selected": value, "other": "2000-01-01"})
            wrapper = ".WithUnconditionalWrapper()" if receiver == "JsonQuery" else ""
            methods.append(f'    public static void {name}(OrmSession s) => _ = Sql.Select('
                           f'Sql.{receiver}(Sql.Literal(Sql.Json("""{doc}""")), Sql.Literal("$.selected"))'
                           f'.Returning(SqlTypes.{target}){wrapper}.NullOnEmpty().NullOnError()).Single(s);')
        source = f'using Korda.Orm; using Korda.Orm.Execution;\n[SqlPrecompile(SqlPrecompilePolicy.{mode}, Reason="Compare temporal context diagnostics.")]\n'
        (app / (cls + ".cs")).write_text(source + "internal static class " + cls + "\n{\n" + "\n".join(methods) + "\n}\n")


def check_context_manifest(sites):
    for path, off in (("ContextQueries.cs", False), ("OrdinaryContextQueries.cs", True)):
        selected = [s for s in sites if s["source"]["logicalPath"] == path]
        assert len(selected) == len(CONTEXT), (path, selected)
        for site, (_, _, _, _, reason) in zip(sorted(selected, key=lambda s: s["source"]["start"]), CONTEXT, strict=True):
            if off:
                assert site["classification"] == "RuntimeExplicit" and not site["templates"], site
            else:
                reasons = {c["rejectionReason"] for c in site["candidates"]}
                assert "document.sqlite.json-path." + reason in reasons, (path, reason, reasons, site)
    return [s for s in sites if s["source"]["logicalPath"] not in ("ContextQueries.cs", "OrdinaryContextQueries.cs")]


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from sqlite_json_temporal_carriers import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "json-temporal-carriers"
    write(app)
    write_context(app)
    nested = (corpus / "NestedTemporalQueries.cs.txt").read_text()
    (app / "NestedTemporalQueries.cs").write_text(nested)
    ordinary = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Check nested temporal path results.")]\ninternal static class OriginalNestedTemporalQueries'
    (app / "OriginalNestedTemporalQueries.cs").write_text(nested.replace("internal static class NestedTemporalQueries", ordinary))
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><RuntimeIdentifier>linux-x64</RuntimeIdentifier><PublishAot>true</PublishAot><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    calls = '\n'.join(f'        Check({cls}.{name}, "document.sqlite.json-path.{reason}");' for name, _, _, _, reason in CONTEXT
                       for cls in ("ContextQueries", "OrdinaryContextQueries"))
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
if (System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("This test requires Native AOT.");
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
foreach (int limit in new[] { 32766, 41 })
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    using (var transaction = db.BeginTransaction())
    {
        using var beforeOrm = db.CreateCommand();
        beforeOrm.Transaction = transaction;
        beforeOrm.CommandText = "CREATE TEMP TABLE context_input(v INTEGER)";
        beforeOrm.ExecuteNonQuery();
        await using var owner = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs), transaction);
        void Check(Action<OrmSession> read, string reason)
        {
            try { read(owner); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == reason) { return; }
            throw new InvalidDataException("The SQL/JSON operation must preserve " + reason);
        }
        // Inspect both published call paths in the same pre-existing transaction.
        foreach (var read in new Func<OrmSession,Func<JsonText?>,Func<string>,DateOnly?>[] {
            NestedTemporalQueries.FrozenBoundPathValue, OriginalNestedTemporalQueries.FrozenBoundPathValue })
        {
            var trace = new List<string>();
            JsonText? Document() { trace.Add("doc"); return Sql.Json("""{"dates":[{"v":"2024-02-29"},{"v":"now"}]}"""); }
            string Path(string path) { trace.Add("path"); return path; }
            if (read(owner, Document, () => Path("$.dates[0].v")) != new DateOnly(2024,2,29) ||
                !trace.SequenceEqual(["doc","path"])) throw new InvalidDataException("Frozen document/path capture changed.");
            trace.Clear();
            Check(s => _ = read(s, Document, () => Path("$.dates[1].v")), "document.sqlite.json-path.temporal-transaction-start");
            if (!trace.SequenceEqual(["doc","path"])) throw new InvalidDataException("A rejected pair repeated its capture.");
            trace.Clear();
            if (read(owner, Document, () => Path("$.dates.v")) != new DateOnly(1992,1,1) ||
                !trace.SequenceEqual(["doc","path"])) throw new InvalidDataException("Multi-item JSON_VALUE did not select ON ERROR.");
            trace.Clear();
            if (read(owner, Document, () => Path("$.dates[ * ].v")) != new DateOnly(1992,1,1) ||
                !trace.SequenceEqual(["doc","path"])) throw new InvalidDataException("The captured wildcard consumed an item before its path error.");
        }
        foreach (var read in new Func<OrmSession,Func<JsonText?>,Func<string>,DateTimeOffset?>[] {
            NestedTemporalQueries.FrozenBoundPathQuery, OriginalNestedTemporalQueries.FrozenBoundPathQuery })
        {
            var dates = Sql.Json("""{"a":"2020-02-03 12:13:14.123456+00","b":"2020-02-03 12:13:14.123456"}""");
            if (read(owner, () => dates, () => "$.a") != new DateTimeOffset(2020,2,3,12,13,14,TimeSpan.Zero).AddTicks(1234560))
                throw new InvalidDataException("The selected UTC member changed.");
            Check(s => _ = read(s, () => dates, () => "$.b"), "document.sqlite.json-path.temporal-session-zone");
            Check(s => _ = read(s, () => null, () => "$[01]"), "document.sqlite.json-path.path");
        }
        foreach (var read in new Func<OrmSession,Func<JsonText?>,DateOnly?>[] {
            NestedTemporalQueries.FrozenStrictIndex, OriginalNestedTemporalQueries.FrozenStrictIndex })
        {
            int visits = 0;
            JsonText? Document(string text) { visits++; return Sql.Json(text); }
            if (read(owner, () => Document("""{"dates":[{"v":"now"},{"v":"2024-02-29"}]}""")) != new DateOnly(2024,2,29) ||
                read(owner, () => Document("""[{"dates":[{"v":"now"},{"v":"now"}]}]""")) != new DateOnly(1992,1,1) ||
                visits != 2) throw new InvalidDataException("Strict JSON selection inspected a skipped member or repeated a capture.");
        }
        foreach (var read in new Func<OrmSession,Func<JsonText?>,DateOnly?>[] {
            NestedTemporalQueries.FrozenUnwrappedWildcard, OriginalNestedTemporalQueries.FrozenUnwrappedWildcard })
        {
            int visits = 0;
            JsonText? Document(string text) { visits++; return Sql.Json(text); }
            if (read(owner, () => Document("""{"v":[{},{"a":"2024-02-29"}]}""")) != new DateOnly(2024,2,29) ||
                read(owner, () => Document("""{"v":[{"a":"now"},{"a":"2024-02-29"}]}""")) != new DateOnly(1992,1,1) ||
                read(owner, () => Document("""{"v":[]}""")) != new DateOnly(1991,1,1) || visits != 3)
                throw new InvalidDataException("The unwrapped wildcard inspected a discarded match or took the wrong path outcome.");
        }
        void Frozen<T>(Func<OrmSession,Func<JsonText?>,T?>[] calls, string text, T expected) where T : struct
        {
            foreach (var read in calls)
            {
                int captured = 0;
                if (!Equals(read(owner, () => { captured++; return Sql.Json(text); }), expected) || captured != 1)
                    throw new InvalidDataException("A frozen canonical temporal source changed its result or capture count.");
            }
        }
        Frozen<TimeOnly>([NestedTemporalQueries.FrozenTimeValue, OriginalNestedTemporalQueries.FrozenTimeValue,
            NestedTemporalQueries.FrozenTimeQuery, OriginalNestedTemporalQueries.FrozenTimeQuery],
            """{"selected":"12:13:14.123500"}""", new TimeOnly(12,13,14,124));
        foreach (var read in new Func<OrmSession,Func<JsonText?>,TimeOnly?>[] { NestedTemporalQueries.FrozenTimeValue,
            OriginalNestedTemporalQueries.FrozenTimeValue, NestedTemporalQueries.FrozenTimeQuery, OriginalNestedTemporalQueries.FrozenTimeQuery })
            if (read(owner, () => Sql.Json("""{"selected":"    today      "}""")) is not null)
                throw new InvalidDataException("TIME accepted a padded relative-day keyword.");
        Frozen<DateTime>([NestedTemporalQueries.FrozenStampValue, OriginalNestedTemporalQueries.FrozenStampValue,
            NestedTemporalQueries.FrozenStampQuery, OriginalNestedTemporalQueries.FrozenStampQuery],
            """{"selected":"0300-02-28 23:59:59.999501","unselected":"now"}""", new DateTime(300,3,1));
        var utcCalls = new Func<OrmSession,Func<JsonText?>,DateTimeOffset?>[] {
            NestedTemporalQueries.FrozenUtcValue, OriginalNestedTemporalQueries.FrozenUtcValue,
            NestedTemporalQueries.FrozenUtcQuery, OriginalNestedTemporalQueries.FrozenUtcQuery };
        Frozen(utcCalls, """{"selected":"2020-02-03 12:13:14.123456+00"}""",
            new DateTimeOffset(2020,2,3,12,13,14,TimeSpan.Zero).AddTicks(1234560));
        Frozen(utcCalls, """{"selected":"0300-03-01 00:00:01.123456+00:00:02"}""",
            new DateTimeOffset(300,2,28,23,59,59,TimeSpan.Zero).AddTicks(1234560));
        Frozen(utcCalls, """{"selected":"2024-01-01 12:34:56.123456-000042"}""",
            new DateTimeOffset(2024,1,1,13,16,56,TimeSpan.Zero).AddTicks(1234560));
        Frozen(utcCalls, """{"selected":"2024-02-29T00:00:00+00:00:01"}""", new DateTimeOffset(2024,2,28,23,59,59,TimeSpan.Zero));
        Frozen(utcCalls, """{"selected":"2024-02-29T00:00:00.12-00:00:01"}""",
            new DateTimeOffset(2024,2,29,0,0,1,TimeSpan.Zero).AddMilliseconds(120));
        Frozen<TimeOnly>([NestedTemporalQueries.FrozenTimeValue, OriginalNestedTemporalQueries.FrozenTimeValue,
            NestedTemporalQueries.FrozenTimeQuery, OriginalNestedTemporalQueries.FrozenTimeQuery],
            """{"selected":"12:13:14"}""", new TimeOnly(12,13,14));
        Frozen<DateTime>([NestedTemporalQueries.FrozenStampValue, OriginalNestedTemporalQueries.FrozenStampValue,
            NestedTemporalQueries.FrozenStampQuery, OriginalNestedTemporalQueries.FrozenStampQuery],
            """{"selected":"0300-02-28T23:59:59.1"}""", new DateTime(300,2,28,23,59,59).AddMilliseconds(100));
        foreach (var read in utcCalls)
            Check(s => _ = read(s, () => Sql.Json("""{"selected":"2020-02-03 12:13:14.123456"}""")),
                "document.sqlite.json-path.temporal-session-zone");
        foreach (var (read, query) in new (Func<OrmSession,Func<JsonText?>,DateOnly?>,bool)[] {
            (NestedTemporalQueries.FrozenDateValue, false), (OriginalNestedTemporalQueries.FrozenDateValue, false),
            (NestedTemporalQueries.FrozenDateQuery, true), (OriginalNestedTemporalQueries.FrozenDateQuery, true) })
        {
            var errorDay = new DateOnly(1992,1,1);
            foreach (var (doc, expected) in new (string?,DateOnly?)[] {
                (null, null), ("{}", null), ("""{"selected":null}""", query ? errorDay : null),
                ("""{"other":"now","selected":"2024-02-29"}""", new DateOnly(2024,2,29)),
                ("""{"selected":"0300-02-29"}""", errorDay), ("""{"selected":"0400-02-29"}""", new DateOnly(400,2,29)),
                ("""{"selected":"2023-02-29"}""", errorDay) })
            {
                int captures = 0;
                if (read(owner, () => { captures++; return doc is null ? null : Sql.Json(doc); }) != expected || captures != 1)
                    throw new InvalidDataException("The frozen JSON date changed its value or read its document more than once.");
            }
            foreach (var (doc, reason) in new[] {
                ("""{"selected":"01/02/03"}""", "temporal-date-order"), ("""{"selected":"now"}""", "temporal-transaction-start") })
            {
                int captures = 0;
                Check(s => _ = read(s, () => { captures++; return Sql.Json(doc); }), "document.sqlite.json-path." + reason);
                if (captures != 1) throw new InvalidDataException("A rejected temporal input repeated its capture.");
            }
        }
CONTEXT_CALLS
        beforeOrm.CommandText = "INSERT INTO context_input VALUES (7) RETURNING v";
        if (!Equals(beforeOrm.ExecuteScalar(), 7L)) throw new InvalidDataException("Context detection lost the caller transaction.");
        transaction.Rollback();
    }
    TemporalCarrierChecks.Run(session, DatabaseFamily.Sqlite);
    void CheckTemporalItem<T>(Func<OrmSession, JsonText?, T?, T?, T?> compiled, Func<OrmSession, JsonText?, T?, T?, T?> ordinary,
        string rejected, T empty, T error) where T : struct
    {
        foreach (var read in new[] { compiled, ordinary })
        {
            var emptySequence = Sql.Json("""{"v":[]}""");
            if (read(session, null, empty, error) is not null || !Equals(read(session, emptySequence, empty, error), empty) ||
                !Equals(read(session, Sql.Json(rejected), empty, error), error))
                throw new InvalidDataException("Unexpected SQL NULL, empty sequence or temporal coercion outcome.");
            var invalid = Sql.Json("""{"v":[],"unused":1e131072}""");
            try
            {
                read(session, invalid, empty, error);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 1 && ex.Message.Contains("integer overflow", StringComparison.Ordinal))
            {
                continue;
            }
            throw new InvalidDataException("A temporal path hid an unselected out-of-range JSON number.");
        }
    }
    CheckTemporalItem<DateOnly>(NestedTemporalQueries.TypeDate, OriginalNestedTemporalQueries.TypeDate,
        """{"v":[20241204]}""", new(2000,1,2), new(2001,3,4));
    CheckTemporalItem<TimeOnly>(NestedTemporalQueries.BooleanTime, OriginalNestedTemporalQueries.BooleanTime,
        """{"v":[false,true]}""", new(1,2), new(3,4));
    CheckTemporalItem<DateTime>(NestedTemporalQueries.FilteredTimestamp, OriginalNestedTemporalQueries.FilteredTimestamp,
        """{"v":[false]}""", new(2000,1,2,3,4,5), new(2001,3,4,5,6,7));
    CheckTemporalItem<DateTimeOffset>(NestedTemporalQueries.StrictUtc, OriginalNestedTemporalQueries.StrictUtc,
        "{}", new(2000,1,2,3,4,5,TimeSpan.Zero), new(2001,3,4,5,6,7,TimeSpan.Zero));
    if (NestedTemporalQueries.MixedLiteralDateValue(session) != new DateOnly(2024,2,29) || OriginalNestedTemporalQueries.MixedLiteralDateValue(session) != new DateOnly(2024,2,29))
        throw new InvalidDataException("The fixed member in a mixed document changed its date.");
    if (NestedTemporalQueries.MixedLiteralDateQuery(session) != new DateOnly(2024,2,29) || OriginalNestedTemporalQueries.MixedLiteralDateQuery(session) != new DateOnly(2024,2,29))
        throw new InvalidDataException("The fixed member in a mixed document changed its date.");
    foreach (var read in new Func<OrmSession,Func<string>,TimeOnly?>[] { NestedTemporalQueries.LocalClockValue, OriginalNestedTemporalQueries.LocalClockValue })
    {
        foreach (var (path, expected) in new (string, TimeOnly?)[] {
            ("$[0]", new(12,34)), ("$[1]", new TimeOnly(12,34,56).Add(TimeSpan.FromTicks(10))), ("$[2]", null), ("$[3]", TimeOnly.MinValue),
            ("$[4]", new TimeOnly(13,23,45).Add(TimeSpan.FromTicks(1234000))), ("$[5]", new TimeOnly(4,5,6).Add(TimeSpan.FromTicks(10))),
            ("$[6]", new TimeOnly(4,5,6).Add(TimeSpan.FromTicks(1236000))), ("$[7]", new TimeOnly(4,5,6).Add(TimeSpan.FromTicks(10))),
            ("$[8]", new TimeOnly(23,59,58).Add(TimeSpan.FromTicks(6543210))),
            ("$.missing", null) })
        {
            int calls = 0;
            if (read(session,() => { calls++; return path; }) != expected || calls != 1)
                throw new InvalidDataException("SQLite shifted a time-of-day by an ignored offset or changed its capture count.");
        }
    }
    foreach (var read in new Func<OrmSession,Func<string>,DateTime?>[] { NestedTemporalQueries.LocalStampQuery, OriginalNestedTemporalQueries.LocalStampQuery })
        foreach (var path in new[] { "$", "$[0]", "$[0][0]" })
            if (read(session,() => path) != new DateTime(1999,12,31,23,59,59,999))
                throw new InvalidDataException("SQLite changed the local timestamp before precision rounding.");
    foreach (var read in new Func<OrmSession,Func<string>,DateTimeOffset?>[] { NestedTemporalQueries.ExplicitOffsetValue, OriginalNestedTemporalQueries.ExplicitOffsetValue })
    {
        foreach (var (path, expected) in new (string, DateTimeOffset?)[] {
            ("$[0]", new(1999,12,31,23,59,59,999,TimeSpan.Zero)), ("$[1]", new(2024,2,29,1,45,45,123,TimeSpan.Zero)),
            ("$[2]", null), ("$[3]", new(1999,12,31,8,0,1,TimeSpan.Zero)),
            ("$[4]", new(2000,1,1,2,30,0,TimeSpan.Zero)), ("$[5]", DateTimeOffset.MinValue), ("$.missing", null) })
        {
            int calls = 0;
            if (read(session,() => { calls++; return path; }) != expected || calls != 1)
                throw new InvalidDataException("SQLite changed a captured explicit-offset instant or path evaluation.");
        }
        foreach (var path in new[] { "$[6]", "$[7]" })
            ExpectOverflow(() => read(session,() => path));
    }
    foreach (var read in new Func<OrmSession,Func<string>,DateTimeOffset?>[] { NestedTemporalQueries.ExplicitOffsetQuery, OriginalNestedTemporalQueries.ExplicitOffsetQuery })
        foreach (var path in new[] { "$", "$[0]", "$[0][0]" })
            if (read(session,() => path) != new DateTimeOffset(1999,12,31,23,59,59,TimeSpan.Zero).AddTicks(9995000))
                throw new InvalidDataException("SQLite changed the instant in an explicitly offset nested singleton.");
    foreach (var read in new Func<OrmSession,int,Func<string>,DateTimeOffset?>[] { NestedTemporalQueries.LiteralChoiceValue, OriginalNestedTemporalQueries.LiteralChoiceValue,
                 NestedTemporalQueries.LiteralChoiceQuery, OriginalNestedTemporalQueries.LiteralChoiceQuery })
        foreach (var (pick, expected) in new[] { (1, new DateTimeOffset(2000,1,1,2,30,0,TimeSpan.Zero)),
                                                (2, new DateTimeOffset(1999,12,31,15,0,1,TimeSpan.Zero)) })
        {
            int calls = 0;
            if (read(session,pick,() => { calls++; return "$[0]"; }) != expected || calls != 1 ||
                read(session,pick,() => "$.absent") is not null)
                throw new InvalidDataException("The immutable temporal CASE selected a wrong result or repeated its path capture.");
        }
    foreach (var read in new Func<OrmSession,string,DateTimeOffset?>[] { NestedTemporalQueries.CheckedInstantQuery, OriginalNestedTemporalQueries.CheckedInstantQuery })
    {
        ExpectOverflow(() => read(session, "$[0]"));
        if (read(session, "$.missing") is not null) throw new InvalidDataException("An unselected instant affected an empty sequence.");
    }
    static void ExpectOverflow(Func<DateTimeOffset?> read)
    {
        try { _ = read(); }
        catch (SqliteException error) when (error.SqliteErrorCode == 1 && error.Message.Contains("integer overflow", StringComparison.Ordinal)) { return; }
        throw new InvalidDataException("An unrepresentable UTC instant did not fail its checked conversion.");
    }
    foreach (var read in new Func<OrmSession,Func<string>,DateOnly?,DateOnly?,DateOnly?>[] { NestedTemporalQueries.AbsoluteDateValue, OriginalNestedTemporalQueries.AbsoluteDateValue })
    {
        foreach (var (path, expected) in new (string, DateOnly?)[] { ("$[0]", DateOnly.MinValue),
            ("$[1]", new(2024,2,29)), ("$[2]", new(2024,1,1)), ("$[3]", new(2024,2,29)),
            ("$[4]", new(2024,2,29)), ("$[5]", DateOnly.MaxValue), ("$[6]", new(1970,1,1)),
            ("$[7]", new(2024,2,9)), ("$[8]", null), ("$.missing", new(1991,1,1)), ("strict $.missing", new(1992,1,1)) })
        {
            int calls = 0;
            if (read(session, () => { calls++; return path; }, new(1991,1,1), new(1992,1,1)) != expected || calls != 1)
                throw new InvalidDataException("An absolute JSON date changed its calendar value, outcome or capture count.");
        }
    }
    foreach (var read in new Func<OrmSession,Func<string>,DateOnly?,DateOnly?,DateOnly?>[] { NestedTemporalQueries.AbsoluteDateQuery, OriginalNestedTemporalQueries.AbsoluteDateQuery })
    {
        foreach (var path in new[] { "$", "$[0]", "$[0][0]" })
            if (read(session, () => path, null, null) != new DateOnly(2024,2,29))
                throw new InvalidDataException("A serialized singleton lost its absolute Julian date.");
    }
    void Static<T>(Func<OrmSession,Func<string>,T?> compiled,Func<OrmSession,Func<string>,T?> original,string path,T expected) where T : struct
    {
        foreach (var read in new[] { compiled, original })
        {
            int calls = 0;
            var value = read(session,() => { calls++; return path; });
            if (!EqualityComparer<T?>.Default.Equals(value,expected) || read(session,() => { calls++; return "$.absent"; }) is not null || calls != 2)
                throw new InvalidDataException($"Static temporal document returned {value} with {calls} path captures.");
        }
    }
    var combinedInstant = new DateTimeOffset(2000,3,1,4,15,54,124,TimeSpan.Zero);
    if (NestedTemporalQueries.ComponentInstant(session) != combinedInstant || OriginalNestedTemporalQueries.ComponentInstant(session) != combinedInstant)
        throw new InvalidOperationException("The date and offset clock did not produce the expected instant.");
    Static(NestedTemporalQueries.EscapedDateValue, OriginalNestedTemporalQueries.EscapedDateValue, "$[0]", new DateOnly(1970,1,1));
    Static(NestedTemporalQueries.EscapedDateQuery, OriginalNestedTemporalQueries.EscapedDateQuery, "$[0]", new DateOnly(1992,1,1));
    Static(NestedTemporalQueries.ShortDateValue, OriginalNestedTemporalQueries.ShortDateValue, "$[0]", new DateOnly(2001,1,1));
    Static(NestedTemporalQueries.ShortDateValue, OriginalNestedTemporalQueries.ShortDateValue, "$[1]", new DateOnly(2012,12,12));
    Static(NestedTemporalQueries.ShortDateQuery, OriginalNestedTemporalQueries.ShortDateQuery, "$[0]", new DateTime(2012,12,12,4,5,6,124));
    Static(NestedTemporalQueries.CalendarDateValue, OriginalNestedTemporalQueries.CalendarDateValue, "$[0]", DateOnly.MinValue);
    Static(NestedTemporalQueries.CalendarDateValue, OriginalNestedTemporalQueries.CalendarDateValue, "$[1]", new DateOnly(2024,2,29));
    Static(NestedTemporalQueries.CalendarClockQuery, OriginalNestedTemporalQueries.CalendarClockQuery, "$", new TimeOnly(16,5));
    Static(NestedTemporalQueries.CalendarUtcQuery, OriginalNestedTemporalQueries.CalendarUtcQuery, "$[0]", new DateTimeOffset(2024,2,28,22,20,6,123,TimeSpan.Zero));
    Static(NestedTemporalQueries.StaticDateValue, OriginalNestedTemporalQueries.StaticDateValue, "$.v[0]", new DateOnly(2024,2,29));
    Static(NestedTemporalQueries.StaticDateQuery, OriginalNestedTemporalQueries.StaticDateQuery, "$[0]", new DateOnly(2024,2,29));
    Static(NestedTemporalQueries.StaticTimeValue, OriginalNestedTemporalQueries.StaticTimeValue, "$.v[0]", new TimeOnly(12,13,14,124));
    Static(NestedTemporalQueries.StaticTimeQuery, OriginalNestedTemporalQueries.StaticTimeQuery, "$[0]", new TimeOnly(12,13,14,124));
    Static(NestedTemporalQueries.StaticTimestampValue, OriginalNestedTemporalQueries.StaticTimestampValue, "$.v[0]", new DateTime(1999,12,31,23,59,59,999));
    Static(NestedTemporalQueries.StaticTimestampQuery, OriginalNestedTemporalQueries.StaticTimestampQuery, "$[0]", new DateTime(1999,12,31,23,59,59,999));
    Static(NestedTemporalQueries.StaticTimestampTzValue, OriginalNestedTemporalQueries.StaticTimestampTzValue, "$.v[0]", new DateTimeOffset(2024,3,1,0,0,0,TimeSpan.Zero));
    Static(NestedTemporalQueries.StaticTimestampTzQuery, OriginalNestedTemporalQueries.StaticTimestampTzQuery, "$[0]", new DateTimeOffset(2024,3,1,0,0,0,TimeSpan.Zero));
    foreach (var read in new Func<OrmSession,DateTime?,DateTime?>[] { NestedTemporalQueries.LastTimestamp, OriginalNestedTemporalQueries.LastTimestamp })
        if (read(session, null) is not null || read(session, new DateTime(2024,2,29,23,59,59,999,999)) != new DateTime(2024,3,1))
            throw new InvalidDataException("Unexpected nested last timestamp.");
    foreach (var read in new Func<OrmSession,TimeOnly?,TimeOnly?>[] { NestedTemporalQueries.FirstTime, OriginalNestedTemporalQueries.FirstTime })
        if (read(session, null) is not null || read(session, new TimeOnly(9,10,11,555,555)) != new TimeOnly(9,10,11,560))
            throw new InvalidDataException("Unexpected nested first time.");
    void Captured<T>(Func<OrmSession,T?,string,T?> compiled, Func<OrmSession,T?,string,T?> original, T input, T expected, bool arrays = false) where T : struct
    {
        foreach (var read in new[] { compiled, original })
        {
            string leaf = arrays ? "$[0][0]" : "$.v[0]";
            if (!Equals(read(session,input,leaf),expected) || read(session,null,leaf) is not null ||
                read(session,input,"$.missing") is not null || !Equals(read(session,input,"$"),arrays ? (T?)expected : null) ||
                arrays && !Equals(read(session,input,"$[0]"),expected))
                throw new InvalidDataException("Unexpected temporal result for a captured SQLite path.");
            try
            {
                read(session,input,"$[*]");
                throw new InvalidDataException("SQLite accepted an unsupported captured temporal path.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "document.sqlite.json-path.path") { }
        }
    }
    Captured<DateOnly>(NestedTemporalQueries.CapturedDate, OriginalNestedTemporalQueries.CapturedDate, new(2024,2,29), new(2024,2,29));
    Captured<TimeOnly>(NestedTemporalQueries.CapturedTime, OriginalNestedTemporalQueries.CapturedTime, new(12,0,59,999,500), new(12,1,0));
    Captured<DateTime>(NestedTemporalQueries.CapturedTimestamp, OriginalNestedTemporalQueries.CapturedTimestamp,
        new(1999,12,31,23,59,59,999,500), new(1999,12,31,23,59,59,999));
    Captured<DateTimeOffset>(NestedTemporalQueries.CapturedUtc, OriginalNestedTemporalQueries.CapturedUtc,
        new DateTimeOffset(2024,2,29,23,59,59,999,TimeSpan.Zero).AddTicks(5000), new(2024,3,1,0,0,0,TimeSpan.Zero));
    Captured<DateOnly>(NestedTemporalQueries.QueriedDate, OriginalNestedTemporalQueries.QueriedDate, new(2024,2,29), new(2024,2,29), true);
    Captured<TimeOnly>(NestedTemporalQueries.QueriedTime, OriginalNestedTemporalQueries.QueriedTime, new(12,0,59,999,500), new(12,1,0), true);
    Captured<DateTime>(NestedTemporalQueries.QueriedTimestamp, OriginalNestedTemporalQueries.QueriedTimestamp,
        new(1999,12,31,23,59,59,999,500), new(1999,12,31,23,59,59,999), true);
    Captured<DateTimeOffset>(NestedTemporalQueries.QueriedUtc, OriginalNestedTemporalQueries.QueriedUtc,
        new DateTimeOffset(2024,2,29,23,59,59,999,TimeSpan.Zero).AddTicks(5000), new(2024,3,1,0,0,0,TimeSpan.Zero), true);
    var beforeEpoch = new DateTime(1999,12,31,23,59,59,999,500);
    var leapDay = new DateTime(2024,2,29,23,59,59,999,999);
    foreach (var read in new Func<OrmSession,DateTime?,DateTime?>[] { NestedTemporalQueries.LiteralQueryRoot, OriginalNestedTemporalQueries.LiteralQueryRoot })
        if (read(session, beforeEpoch) != new DateTime(1999,12,31,23,59,59,999) || read(session,null) is not null)
            throw new InvalidDataException("Unexpected timestamp from a literal JSON_QUERY root.");
    var sentinel = new DateTime(2018,4,1);
    foreach (var read in new Func<OrmSession,DateTime?,DateTime?,DateTime?>[] {
        NestedTemporalQueries.LiteralQueryMissing, OriginalNestedTemporalQueries.LiteralQueryMissing,
        NestedTemporalQueries.LiteralValueRoot, OriginalNestedTemporalQueries.LiteralValueRoot,
        NestedTemporalQueries.LiteralValueMissing, OriginalNestedTemporalQueries.LiteralValueMissing })
        if (read(session,leapDay,sentinel) != sentinel || read(session,beforeEpoch,null) is not null)
            throw new InvalidDataException("A literal temporal selector lost its appropriate outcome default.");
    foreach (var (read, coalescesField) in new (Func<OrmSession,int,Func<DateTime?>,Func<DateTime?>,DateTime?>, bool)[] {
        (NestedTemporalQueries.ChosenTimestamp,false), (OriginalNestedTemporalQueries.ChosenTimestamp,false),
        (NestedTemporalQueries.CoalescedTimestamp,false), (OriginalNestedTemporalQueries.CoalescedTimestamp,false),
        (NestedTemporalQueries.ChosenField,false), (OriginalNestedTemporalQueries.ChosenField,false),
        (NestedTemporalQueries.CoalescedField,true), (OriginalNestedTemporalQueries.CoalescedField,true) })
    {
        var first = coalescesField ? new DateTime(1999,12,31,23,59,59,990) : beforeEpoch;
        var second = coalescesField ? new DateTime(2024,2,29,23,59,59,980) : leapDay;
        var expectedFirst = coalescesField ? first : new DateTime(1999,12,31,23,59,59,999);
        var expectedSecond = coalescesField ? second : new DateTime(2024,3,1);
        foreach (var (pick, left, right, expected) in new (int,DateTime?,DateTime?,DateTime?)[] {
            (1, first, second, expectedFirst), (0, first, second, expectedSecond),
            (1, null, second, coalescesField ? expectedSecond : null), (0, first, null, null) })
        {
            var order = new List<string>();
            DateTime? Get(string role, DateTime? value) { order.Add(role); return value; }
            var actual = read(session,pick,() => Get("left",left),() => Get("right",right));
            if (actual != expected || !order.SequenceEqual(new[] { "left", "right" }))
                throw new InvalidDataException($"Conditional timestamp {pick} returned {actual:O} with calls {string.Join(",",order)}.");
        }
        if (coalescesField)
        {
            try
            {
                read(session, 0, () => beforeEpoch, () => second);
                throw new InvalidDataException("Accepted a timestamp exceeding the declared source precision.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        }
    }
}
'''.replace('CONTEXT_CALLS', calls))
    output = app / "publish"
    run("dotnet", "publish", project, "-c", "Release", "-o", output, env=env)
    run(output / "Consumer", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    sites = check_context_manifest(sites)
    primary = [s for s in sites if s["classification"] == "Compiled"]
    assert len(primary) == 106 and all("document.returning" in s["bindingIds"] and len(s["templates"]) == 1 for s in primary)
    assert len(sites) == 212 and sum(s["classification"] == "RuntimeExplicit" for s in sites) == 106
