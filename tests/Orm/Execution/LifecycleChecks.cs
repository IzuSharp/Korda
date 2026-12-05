using System.Data;
using System.Runtime.CompilerServices;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private readonly record struct Args(CapturedParameter<long> Count);

    private sealed class CountFactory(ProviderServices services, ParameterOccurrence occurrence)
        : CompiledArgumentFactory<Args>(services)
    {
        private readonly PreparedParameterWriter<long> writer = services.PrepareWriter(SqlTypes.Int64);
        public override void Validate(in Args args) => writer.Validate(args.Count, occurrence);
        protected override void Add(in ParameterTarget target, in Args args)
            => writer.Add(target, args.Count, occurrence);
    }

    private sealed class TextFactory(ProviderServices services, ParameterOccurrence occurrence)
        : CompiledArgumentFactory<CapturedParameter<string>>(services)
    {
        private readonly PreparedParameterWriter<string> writer = services.PrepareWriter(SqlTypes.Text);
        public override void Validate(in CapturedParameter<string> value) => writer.Validate(value, occurrence);
        protected override void Add(in ParameterTarget target, in CapturedParameter<string> value) =>
            writer.Add(target, value, occurrence);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<string> RunTextCapture(OrmSession session, CompiledQuery<CapturedParameter<string>, long> query)
    {
        string value = new('x', 4096);
        var captured = ParameterCapture.Capture(SqlTypes.Text, value);
        Require(query.Single(session, captured) == value.Length, "The query did not bind its captured text.");
        return new(value);
    }

    private sealed class NoArgsFactory(ProviderServices services) : CompiledArgumentFactory<Args>(services)
    {
        public override void Validate(in Args args) { }
        protected override void Add(in ParameterTarget target, in Args args) { }
    }

    private static async Task LifecycleAsync(SqliteConnection connection, TestServices services)
    {
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var profile = services.Profile;
        var metadataOnly = new SqlProfile(profile.Family, profile.MinimumVersion, profile.MaximumExclusive,
            profile.Placeholders, profile.Settings);
        var otherRules = RenderProfiles.Sqlite();
        Require(profile.Equals(otherRules) && OrmSession.MatchesCompiledProfile(session, profile with { }) &&
            !OrmSession.MatchesCompiledProfile(session, otherRules) &&
            !OrmSession.MatchesCompiledProfile(session, profile with { Settings = profile.Settings.SetItem("test", "other") }) &&
            !OrmSession.MatchesCompiledProfile(session, metadataOnly) && !OrmSession.MatchesCompiledProfile(null, profile),
            "Compiled profile dispatch must match both the immutable metadata and the provider rules.");
        await using (var metadataSession = OrmSession.Borrow(connection, metadataOnly, services))
        {
            Require(!OrmSession.MatchesCompiledProfile(metadataSession, metadataOnly) &&
                !OrmSession.MatchesCompiledProfile(metadataSession, profile), "A metadata-only session cannot select a compiled candidate.");
        }

        await OverlappingStreamAsync(session);
        var literal = Sql.Select(Sql.Literal(13L, SqlTypes.Int64).As("Value1"));
        Require(literal.First(session) == 13L && await literal.SingleAsync(session) == 13L,
            "Fluent cardinality did not execute the rendered projection.");
        var loose = Sql.Select(Sql.Value(Sql.Param("missing", SqlTypes.Int64)).As("Value1"));
        int renders = services.Lowerings;
        try { _ = loose.FirstAsync(session, new CancellationToken(true)); throw new InvalidDataException("Expected pre-cancel."); }
        catch (OperationCanceledException) { }
        var lazy = loose.StreamAsync(session);
        await lazy.GetAsyncEnumerator().DisposeAsync();
        Require(services.Lowerings == renders, "Pre-cancel or stream construction rendered the query.");
        Code("KORM-BIND-001", () => loose.ToList(session));
        var shape = ResultShape.Flat([new(0, "value", SqlTypes.Int64.Descriptor)]);
        var rows = SqlTemplates.Declare<long>("select 5 as value union all select 6", services.Profile, [], shape);
        var empty = SqlTemplates.Declare<long>("select 5 as unexpected where 0", services.Profile, [], shape);
        BoundCommand<long> Fresh() => rows.Bind(ParameterValues.Empty);

        var ids = Sql.ListParam("ids", SqlTypes.Int64);
        var none = SqlTemplates.Declare<long>("select 1 as value", services.Profile, [], [new(ids.Id, ids.ElementType.Descriptor, 0)], shape);
        Code("KORM-BIND-001", () => none.Bind(ParameterValues.Empty));
        Code("KORM-BIND-003", () => none.Bind(ParameterValues.Empty.WithList(ids, [1L])));
        Require(none.Bind(ParameterValues.Empty.WithList(ids, Array.Empty<long>())).Single(session) == 1, "An empty list acquired a parameter.");
        var score = SqlTemplates.Declare<long>("select @p0*100+@p1*10+@p2 as value", services.Profile,
            [new(ids.Id, 1, 0, "p0", ids.ElementType.Descriptor), new(ids.Id, 0, 1, "p1", ids.ElementType.Descriptor),
             new(ids.Id, 1, 2, "p2", ids.ElementType.Descriptor)], [new(ids.Id, ids.ElementType.Descriptor, 2)], shape);
        var original = new long[] { 1L, 7L };
        var frozen = ParameterValues.Empty.WithList(ids, original);
        original[1] = 9;
        Require(score.Bind(frozen).Single(session) == 717, "List parameters lost their frozen values or physical occurrences.");

        var binary = Sql.Param("payload", SqlTypes.Binary);
        var mutable = new byte[] { 1, 2, 255 };
        var captured = ParameterValues.Empty.With(binary, mutable);
        mutable[0] = 0;
        var binaryOccurrence = new ParameterOccurrence(binary.Id, -1, 0, "p0", binary.Type.Descriptor);
        var checkBlob = SqlTemplates.Declare<long>("select case when hex(@p0)='0102FF' then 1 else 0 end as value",
            services.Profile, [binaryOccurrence], shape);
        Require(checkBlob.Bind(captured).First(session) == 1, "Caller mutation changed a frozen binary parameter.");
        int sessionReads = 0;
        OrmSession ObserveSession() { sessionReads++; return session; }
        Code("KORM-BIND-001", () => checkBlob.Bind(ParameterValues.Empty).First(ObserveSession()));
        Require(sessionReads == 0, "Pure binding moved past evaluation of a later session argument.");

        var textSlot = Sql.Param("text", SqlTypes.Text);
        var optionalSlot = Sql.Param("optional", SqlTypes.NullableInt64);
        var mixed = SqlTemplates.Declare<long>("select length(@p0)+coalesce(@p1,30) as value", services.Profile,
            [new(textSlot.Id, -1, 0, "p0", textSlot.Type.Descriptor), new(optionalSlot.Id, -1, 1, "p1", optionalSlot.Type.Descriptor)], shape);
        Require(mixed.Bind(ParameterValues.Empty.With(textSlot, "four").With(optionalSlot, (long?)null)).Single(session) == 34,
            "Closed string/nullable parameter binding changed its physical value.");

        var one = Fresh();
        Require(await one.FirstAsync(session) == 5L, "FirstAsync returned the wrong row.");
        Code("KORM-EXEC-006", () => one.FirstAsync(session));
        bool tooMany = false;
        try { Fresh().Single(session); } catch (InvalidOperationException) { tooMany = true; }
        Require(tooMany, "Single accepted a second row.");
        Require(empty.Bind(ParameterValues.Empty).SingleOrDefault(session) == 0, "Empty result was tokenized.");
        var precancel = Fresh();
        try { _ = precancel.ToListAsync(session, new CancellationToken(true)); throw new InvalidDataException("Expected synchronous cancellation."); }
        catch (OperationCanceledException) { }
        Require(precancel.ToList(session).SequenceEqual([5L, 6L]), "Pre-cancel consumed the bound command.");

        var unused = Fresh();
        var neverMoved = unused.StreamAsync(session);
        await neverMoved.GetAsyncEnumerator().DisposeAsync();
        Require(unused.First(session) == 5L, "Disposal before first move consumed the invocation.");

        var streaming = Fresh();
        var stream = streaming.StreamAsync(session);
        var iter = stream.GetAsyncEnumerator();
        Code("KORM-EXEC-004", () => stream.GetAsyncEnumerator());
        Require(await iter.MoveNextAsync() && iter.Current == 5L, "First stream row differs.");
        var blocked = Fresh();
        Code("KORM-EXEC-002", () => blocked.FirstAsync(session));
        Code("KORM-EXEC-003", () => session.DisposeAsync());
        await iter.DisposeAsync();
        await iter.DisposeAsync();
        Code("KORM-EXEC-006", () => streaming.First(session));
        Require(blocked.First(session) == 5, "Busy preflight consumed its invocation.");
        var all = new List<long>();
        await foreach (var item in Fresh().StreamAsync(session)) all.Add(item);
        Require(all.SequenceEqual([5L, 6L]) && Fresh().First(session) == 5L, "Stream EOF lost rows or retained the lease.");

        var nullSql = "select NULL as value";
        var optionalShape = ResultShape.Flat([new(0, "value", SqlTypes.NullableInt64.Descriptor)]);
        Require(SqlTemplates.Declare<long?>(nullSql, services.Profile, [], optionalShape).Bind(ParameterValues.Empty)
            .Single(session) is null, "A nullable SQL value became a CLR default.");
        Code("KORM-MAP-003", () => SqlTemplates.Declare<long>(nullSql, services.Profile, [], shape)
            .Bind(ParameterValues.Empty).First(session));

        var noArgs = new BoundArguments(new("raw"), [], ParameterValues.Empty);
        Command<BoundArguments> Raw(string sql) => DapperAotExtensions.Command(connection, sql, CommandType.Text, -1, services.Commands);
        Require(Raw("select 42 as custom").QuerySingle(noArgs, Mapping<long>.Get().BindRaw(services)) == 42,
            "A raw scalar required a fixed alias.");
        Code("KORM-MAP-002", () => Raw("select 1 as a, 2 as b").QuerySingle(noArgs, Mapping<long>.Get().BindRaw(services)));
        var dynamicMapping = Mapping<DynamicRecord>.Get().BindRaw(services);
        var dynamicRows = Raw("select 7 as result union all select NULL").QueryBuffered(noArgs, dynamicMapping);
        Require(dynamicRows.Count == 2 && ReferenceEquals(dynamicRows[0].Shape, dynamicRows[1].Shape) &&
            dynamicRows[0].Get("result", SqlTypes.NullableInt64) == 7 && dynamicRows[1].Get("result", SqlTypes.NullableInt64) is null &&
            services.RawBindings == 1 && services.CellReads == 2, "Raw dynamic rows rebound or decoded their first cell twice.");
        Code("KORM-MAP-002", () => Raw("select 1 as x, 2 as X").QuerySingle(noArgs, dynamicMapping));
        Code("KORM-MAP-002", () => Raw("select 1 as x union all select 'different'").QueryBuffered(noArgs, dynamicMapping));

        var wrong = SqlTemplates.Declare<long>("select 0 as wrong", services.Profile, [], shape);
        Code("KORM-MAP-002", () => wrong.Bind(ParameterValues.Empty).First(session));
        Require(Fresh().First(session) == 5L, "A result-shape failure retained the lease.");

        using var transaction = connection.BeginTransaction();
        await using var borrowed = OrmSession.Borrow(connection, services.Profile, services, transaction);
        var create = SqlTemplates.DeclareMutation("create table lifecycle_fixture(x integer)", services.Profile, []);
        create.Bind(ParameterValues.Empty).Execute(borrowed);
        var insert = SqlTemplates.DeclareMutation("insert into lifecycle_fixture values (1), (2)", services.Profile, []);
        var once = insert.Bind(ParameterValues.Empty);
        Require(await once.ExecuteAsync(borrowed) == 2, "Affected count changed.");
        Code("KORM-EXEC-006", () => once.ExecuteAsync(borrowed));
        transaction.Rollback();
        using var check = connection.CreateCommand();
        check.CommandText = "select count(*) from sqlite_master where name='lifecycle_fixture'";
        Require((long)check.ExecuteScalar()! == 0L, "The transaction was not attached to the command.");

        var conversion = new KordaOrmException("KORM-TYPE-005", "Read", "Test conversion failed.", new OverflowException());
        services.BeforeRead = () => throw conversion;
        try { _ = await Fresh().ToListAsync(session); throw new InvalidDataException("A failing codec returned a row."); }
        catch (KordaOrmException error) when (ReferenceEquals(error, conversion)) { }
        finally { services.BeforeRead = null; }
        Require(Fresh().First(session) == 5L, "Conversion failure retained the session.");
        var missingTable = SqlTemplates.Declare<long>("select 1 as value from absent_reader_fixture", services.Profile, [], shape);
        try { missingTable.Bind(ParameterValues.Empty).First(session); throw new InvalidDataException("Reader creation should fail."); }
        catch (SqliteException error) when (error.SqliteErrorCode == 1) { }
        Require(Fresh().First(session) == 5L, "Reader acquisition failure retained the session.");

        int preparations = 0;
        var slot = Sql.Param("count", SqlTypes.Int64);
        var occurrence = new ParameterOccurrence(slot.Id, -1, 0, "p0", SqlTypes.Int64.Descriptor)
            { Constraint = ParameterValueConstraint.NonNegativeInt64 };
        var template = SqlTemplates.Declare<long>("select @p0 as value", services.Profile, [occurrence], shape);
        var compiled = new CompiledQuery<Args, long>(template,
            (in Args args) => ParameterCapture.Validate(args.Count, occurrence),
            provider => { preparations++; return new CountFactory(provider, occurrence); });
        Code("KORM-BIND-001", () => compiled.ToListAsync(session, default));
        Code("KORM-BIND-005", () => compiled.ToListAsync(session, new(ParameterCapture.Capture(SqlTypes.Int64, -1L))));
        Require(preparations == 0, "Invalid compiled arguments prepared a provider factory.");
        Args Capture(long n) => new(ParameterCapture.Capture(SqlTypes.Int64, n));
        Require(compiled.Single(session, Capture(12L)) == 12 && await compiled.SingleAsync(session, Capture(27L)) == 27,
            "Compiled execution retained a previous argument.");
        Require(preparations == 1, "The session prepared one immutable plan more than once.");
        var textParameter = new ParameterOccurrence(textSlot.Id, -1, 0, "p0", SqlTypes.Text.Descriptor);
        var length = SqlTemplates.Declare<long>("select length(@p0) as value", services.Profile, [textParameter], shape);
        var textQuery = new CompiledQuery<CapturedParameter<string>, long>(length,
            (in CapturedParameter<string> value) => ParameterCapture.Validate(value, textParameter),
            provider => new TextFactory(provider, textParameter));
        var observed = RunTextCapture(session, textQuery);
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
        Require(!observed.TryGetTarget(out _), "The live prepared plan retained text from a completed invocation.");
        GC.KeepAlive(textQuery);

        int renderedBeforeCompiled = services.Lowerings;
        var iterator = compiled.StreamAsync(session, Capture(54L)).GetAsyncEnumerator();
        using var reading = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        services.BeforeRead = () =>
        {
            reading.Set();
            if (!resume.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("The compiled reader was not released.");
        };
        var firstMove = Task.Run(async () => await iterator.MoveNextAsync());
        try
        {
            Require(reading.Wait(TimeSpan.FromSeconds(10)), "The compiled stream never entered its reader.");
            Code("KORM-EXEC-005", () => iterator.MoveNextAsync());
            Code("KORM-EXEC-005", () => iterator.DisposeAsync());
            Code("KORM-EXEC-002", () => compiled.First(session, Capture(3L)));
        }
        finally
        {
            resume.Set();
            services.BeforeRead = null;
        }
        Require(await firstMove && iterator.Current == 54, "Compiled stream did not read its frozen value.");
        await iterator.DisposeAsync();
        Require(compiled.First(session, Capture(4L)) == 4 && services.Lowerings == renderedBeforeCompiled,
            "Compiled execution rendered a runtime AST or failed to release its stream.");
        var otherTemplate = SqlTemplates.Declare<long>("select 100+@p0 as value", services.Profile, [occurrence], shape);
        var otherCompiled = new CompiledQuery<Args, long>(otherTemplate, (in Args a) => ParameterCapture.Validate(a.Count, occurrence),
            provider => { preparations++; return new CountFactory(provider, occurrence); });
        Require(otherCompiled.First(session, Capture(3L)) == 103L && preparations == 2, "Prepared metadata crossed compiled plans.");
        var incompatible = SqlTemplates.Declare<long>("select @p0 as value", services.Profile with
            { Settings = services.Profile.Settings.SetItem("settings-generation", "other") }, [occurrence], shape);
        var foreign = new CompiledQuery<Args, long>(incompatible, (in Args a) => ParameterCapture.Validate(a.Count, occurrence),
            _ => throw new InvalidOperationException("An incompatible profile prepared a factory."));
        Code("KORM-EXEC-001", () => foreign.First(session, Capture(1L)));
        var differentCatalog = new TestServices();
        await using var second = OrmSession.Borrow(connection, differentCatalog.Profile, differentCatalog);
        Require(compiled.Single(second, Capture(45L)) == 45 && preparations == 3, "Compiled metadata escaped its session.");

        var rebound = create.Bind(ParameterValues.Empty);
        var entry = rebound.AsCommand();
        Code("KORM-EXEC-006", () => rebound.AsCommand());
        Code("KORM-EXEC-006", () => rebound.Execute(session));
        try { _ = entry.ExecuteAsync(session, new CancellationToken(true)); throw new InvalidDataException("Expected cancellation."); }
        catch (OperationCanceledException) { }
        await entry.ExecuteAsync(session);
        Code("KORM-EXEC-006", () => entry.Execute(session));

        var compiledInsert = new CompiledCommand<Args>(
            SqlTemplates.DeclareMutation("insert into lifecycle_fixture values (@p0)", services.Profile, [occurrence]),
            (in Args args) => ParameterCapture.Validate(args.Count, occurrence), provider => new CountFactory(provider, occurrence));
        Code("KORM-BIND-001", () => compiledInsert.AsCommand(default));
        var insertEntry = compiledInsert.AsCommand(Capture(55L));
        Require(insertEntry.Execute(second) == 1 && await compiledInsert.ExecuteAsync(session, Capture(89L)) == 1,
            "Compiled nonquery lost the driver's affected count.");
        Require(SqlTemplates.Declare<long>("select sum(x) as value from lifecycle_fixture", services.Profile, [], shape)
            .Bind(ParameterValues.Empty).Single(session) == 144L, "The transferred/compiled commands lost their captured values.");

        var badSql = SqlTemplates.DeclareMutation("insert into missing_fixture values (1)", services.Profile, []);
        var failed = badSql.Bind(ParameterValues.Empty).AsCommand();
        Task<int> faulted = failed.ExecuteAsync(session);
        try { _ = await faulted; throw new InvalidDataException("Expected the original SQLite error."); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 1) { }
        Code("KORM-EXEC-006", () => failed.Execute(session));
        Require(Fresh().First(session) == 5, "A provider fault retained the lease.");

        var declared = Sql.Command(services.Profile, "update lifecycle_fixture set x=x+1 where x>0");
        Require(declared.Execute(session) == 2 && await declared.ExecuteAsync(session) == 2,
            "The declared nonquery reader lost the affected count.");
        var checkedTemplate = SqlRenderer.Render(declared, services.Profile);
        // A compiler or a driver can disagree with the declared row count. The extra result exists even with no rows.
        var unexpected = SqlTemplates.FromCompiledCommand(checkedTemplate.Id, "select 1 as surprise where 0",
            checkedTemplate.Profile, [], [], "0.4.0", checkedTemplate.SessionRequirement, checkedTemplate.AppliedRuleIds, true);
        Code("KORM-GRID-EXTRA", () => unexpected.Bind(ParameterValues.Empty).Execute(session));
        Code("KORM-GRID-EXTRA", () => unexpected.Bind(ParameterValues.Empty).AsCommand().Execute(session));
        var badCompiled = new CompiledCommand<Args>(unexpected, (in Args args) => { },
            provider => new NoArgsFactory(provider));
        try { _ = await badCompiled.ExecuteAsync(session, default); throw new InvalidDataException("Expected an extra result."); }
        catch (KordaOrmException error) when (error.Code == "KORM-GRID-EXTRA") { }
        Code("KORM-GRID-EXTRA", () => badCompiled.AsCommand(default).Execute(session));
        Require(Fresh().First(session) == 5, "A result protocol error retained the session.");

        Code("KORM-EXEC-001", () => Sql.Savepoint("recovery").Execute(session));
        Code("KORM-EXEC-001", () => Sql.Commit().Execute(session));
        using var control = connection.BeginTransaction();
        await using var caller = OrmSession.Borrow(connection, services.Profile, services, control);
        Sql.Savepoint("recovery").Execute(caller);
        declared.Execute(caller);
        Sql.Rollback().ToSavepoint("recovery").Execute(caller);
        await Sql.ReleaseSavepoint("recovery").ExecuteAsync(caller);
        control.Commit();
        using var nativeDdl = connection.CreateCommand();
        nativeDdl.CommandText = "create table driver_probe(x integer)";
        int expectedDdl = nativeDdl.ExecuteNonQuery();
        var ddl = Sql.CreateTable("typed_probe").Column("x", SqlTypes.Int64).ToCommand();
        Require(await DdlExecutionExtensions.ExecuteAsync(ddl, session) == expectedDdl, "Typed DDL changed the driver sentinel.");
        var table = Table.Define(new(["typed_probe"]));
        var col = table.Column("x", SqlTypes.Int64);
        using (var recoveryTx = connection.BeginTransaction())
        {
            await using var recoverySession = OrmSession.Borrow(connection, services.Profile, services, recoveryTx);
            void Add(long x) => Sql.InsertInto(table, col).Values(Sql.Value(x, SqlTypes.Int64)).Execute(recoverySession);
            Add(1L);
            SqlStatementExecutionExtensions.Execute(Sql.Savepoint("retry_point"), recoverySession);
            Add(99L);
            Sql.Rollback().ToSavepoint("retry_point").Execute(recoverySession);
            Add(2L);
            Sql.ReleaseSavepoint("retry_point").Execute(recoverySession);
            recoveryTx.Commit();
        }
        Require(Sql.Select(col).From(table).OrderBy(col.Asc()).ToList(session).SequenceEqual([1L, 2L]),
            "The savepoint did not restore the [1,2] recovery vector.");
        var insertRow = Sql.InsertInto(table, col).Values(Sql.Value(31L, SqlTypes.Int64));
        Require(insertRow.Execute(session) == 1, "Fluent mutation did not use the driver's nonquery path.");
        var returning = insertRow.Returning(Sql.Project<long>(col.As("value")));
        Require(await returning.SingleAsync(session) == 31L, "RETURNING lost the user's projection or returned an affected count.");
        Require(SqlTemplates.Declare<long>("select sum(x) as value from lifecycle_fixture", services.Profile, [], shape)
            .Bind(ParameterValues.Empty).Single(session) == 148L, "The driver transaction or savepoint was bypassed.");
    }
}
