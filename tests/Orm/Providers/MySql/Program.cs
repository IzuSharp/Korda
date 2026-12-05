using System.Data;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.MySql;
using Korda.Orm.Schema;
using MySqlConnector;

if (RuntimeFeature.IsDynamicCodeSupported != (args.ElementAtOrDefault(3) == "managed"))
    throw new Exception("Unexpected dynamic code capability for the selected consumer.");
var family = args[0] == "MySql" ? DatabaseFamily.MySql : DatabaseFamily.MariaDb;
var endpoint = Environment.GetEnvironmentVariable(args[1]) ?? throw new Exception("Missing test endpoint.");
await using var db = new MySqlConnection(endpoint);
await db.OpenAsync();
await using var session = await MySqlSession.BorrowAsync(db, family);
var profile = family == DatabaseFamily.MySql ? MySqlProfile.Create(0) : MariaDbProfile.Create(0);
await using (var settings = db.CreateCommand())
{
    settings.CommandText = "SELECT @@lower_case_table_names,@@session.group_concat_max_len,@@have_compress,@@block_encryption_mode /*M! ,@@old_passwords */";
    await using var reader = await settings.ExecuteReaderAsync();
    Check(await reader.ReadAsync(), "server observations");
    profile = family == DatabaseFamily.MySql ? MySqlProfile.Create(reader.GetInt32(0)) : MariaDbProfile.Create(reader.GetInt32(0));
    profile = profile with { Settings = profile.Settings.Add("have_compress",reader.GetString(2)).Add("block_encryption_mode",reader.GetString(3)) };
    if (family == DatabaseFamily.MariaDb) profile = profile with { Settings = profile.Settings.Add("old_passwords",reader.GetInt32(4).ToString(System.Globalization.CultureInfo.InvariantCulture)).Add("group_concat_max_len",
        reader.GetUInt64(1).ToString(System.Globalization.CultureInfo.InvariantCulture)) };
}
var services = new MySqlServices(profile,MySqlServices.DefaultCodecs(family));
await JsonSingleTests.Run(session, family);
JsonSequenceColumnTests.Prepare(db);
JsonSequenceColumnTests.Run(session);
if (family == DatabaseFamily.MariaDb)
{
    await JsonDecimalTests.Run(session);
    await MariaJsonTemporalTests.Run(session);
    await MariaStoredJsonIntegerTests.Run(session, db);
    await MariaFrozenRowDateTests.Run(session, db, profile);
}
else
{
    await JsonTemporalTests.Run(session);
    await MySqlJsonDecimalTests.Run(session, db);
}
await JsonTemporalPrecisionTests.Run(session, db, profile);
JsonFrozenTemporalTests.Run(session, profile);
JsonFrozenUtcTests.StoredTypeNames(db, session, profile);
JsonIntervalItemTests.Run(db, session, profile);
await JsonIntegerTests.Run(session, family);
await JsonRequiredNumberTests.Run(session);
JsonChoiceResultTests.Run(session);
JsonPathExactNumberTests.Run(session);
var other = family == DatabaseFamily.MySql ? DatabaseFamily.MariaDb : DatabaseFamily.MySql;
await Error("KORM-EXEC-001", async () => { await using var wrong = await MySqlSession.BorrowAsync(db,other); });
await Error("KORM-EXEC-001", () => { _ = new MySqlServices(profile,MySqlServices.DefaultCodecs(other)); return Task.CompletedTask; });
var wrongClient = new MySqlConnectionStringBuilder(endpoint) { NoBackslashEscapes = false };
await using (var wrong = new MySqlConnection(wrongClient.ConnectionString))
{
    await wrong.OpenAsync();
    await Error("KORM-EXEC-001",async () => { await using var rejected = await MySqlSession.BorrowAsync(wrong,family); });
}
await IntegerValueCases.Run(session, db, services);
await IntegerValuesTableTests.Run(session, db, services.Profile);
await BooleanResultTests.Run(session, db, services);
await BooleanValuesTests.Run(session, db, services.Profile);
await JsonValuesTests.Run(session, db, services.Profile);
await UuidValuesTests.Run(session, db, services);
await DurationCases.Run(db, services);
await DurationCases.CheckFluent(session, services.Profile);
await ScalarTests.Run(db,services);
await CompiledWriterCases.Run(db, services);
await ScalarTests.SignedIntegerLiterals(session, profile);
await ScalarTests.NullParameterResults(session, db, services);
await ScalarTests.FloatingFunctions(session);
await ScalarTests.WidthBuckets(session);
await ScalarTests.GeneratedSeries(session);
await ScalarTests.TemporalScalars(session);
await ScalarTests.ScalarMeasures(session, services.Profile);
await ScalarTests.NullableTextFunctions(session);
await ScalarTests.PromotedIntegerResults(session, profile, db, services);
await ScalarTests.WindowIntegerResults(session, profile, db, services);
await ProjectedOrderTests.Run(session, profile, db);
await CurrentInstantTests.Run(session, db, services);
await OffsetDateTimeTests.Run(session, services);
await TemporalValuesTests.Run(session, db, services);
await ScalarValuesTests.Run(session);
RowMappings<long, string?, byte[]?>.EnsureRegistered();
MixedValuesTests.Run(session);
await AdvancedTests.RoundTrip(db,services);
await SignedBitTests.Run(session);
await ConditionalIntegerTests.Run(session, profile);
await FloatingValuesTests.Run(session);
await ScalarTests.VendorBinary(session,family);
await SessionTests.CallerTransaction(db, services, session);
var caps = services.GetExecutionCapabilities(db);
Check(caps == new ProviderExecutionCapabilities(true,true,true,true,true,false), "transport capabilities");
Check(services.GetDefaultCommandTimeout(db) == new MySqlConnectionStringBuilder(endpoint).DefaultCommandTimeout, "command timeout");
await using var cmd = db.CreateCommand();
const string hostile = "O'Reilly\\path\0end🙂";
var bytes = new byte[]{0,255,39,92};
cmd.CommandText = "SELECT @text,@bin,@nil,@large";
Add(SqlTypes.Text,hostile,"text");
Add(SqlTypes.Binary,bytes,"bin");
Add(SqlTypes.NullableInt32,(int?)null,"nil");
Add(SqlTypes.UInt64,ulong.MaxValue,"large");
await using (var reader = await cmd.ExecuteReaderAsync())
{
    Check(await reader.ReadAsync() && reader.GetString(0)==hostile && reader.GetFieldValue<byte[]>(1).SequenceEqual(bytes) &&
        reader.IsDBNull(2) && reader.GetUInt64(3)==ulong.MaxValue,"parameter order, exact bytes, typed SQL NULL and unsigned maximum");
}
cmd.Parameters.Clear();
cmd.CommandText = """
    SELECT CAST(1.2300 AS DECIMAL(10,4)) d, CAST(0.123456789012345678901234567891 AS DECIMAL(31,30)) loss,
           CAST(32767 AS SIGNED) hi, CAST(32768 AS SIGNED) excess, CAST(NULL AS SIGNED) n,
           CAST(2147483647 AS SIGNED) hi32, CAST(2147483648 AS SIGNED) excess32,
           CAST(-32768 AS SIGNED) lo, CAST(-2147483648 AS SIGNED) lo32, CAST('0000-00-00 00:00:00' AS DATETIME) zero_stamp
    """;
await using (var reader = await cmd.ExecuteReaderAsync())
{
    Check(await reader.ReadAsync(),"decimal row");
    Check(Read<decimal>("d",0)==1.23m && Read<short>("hi",2,"cast.int16.checked")==short.MaxValue &&
        Read<int?>("n",4,"cast.int32.checked")==null,"exact decimal, narrowing and NULL");
    await Error("KORM-TYPE-005",() => Task.FromResult(Read<decimal>("loss",1)));
    await Error("KORM-TYPE-005",() => Task.FromResult(Read<short>("excess",3,"cast.int16.checked")));
    await Error("KORM-MAP-002",() => Task.FromResult(Read<short>("hi",2)));
    var checkedColumn = new ResultColumn(5, "hi32", SqlTypes.Int32.Descriptor, "cast.int32.checked");
    var member = new RowMember(0, "hi32", typeof(int), false);
    services.ValidateResult(checkedColumn, member);
    services.ValidateReaderColumn(reader, 5, checkedColumn, member);
    Check(Read<int>("hi32", 5, "cast.int32.checked") == int.MaxValue &&
        Read<short>("lo", 7, "cast.int16.checked") == short.MinValue &&
        Read<int>("lo32", 8, "cast.int32.checked") == int.MinValue, "checked signed extrema");
    await Error("KORM-TYPE-005", () => Task.FromResult(Read<int>("excess32", 6, "cast.int32.checked")));
    await Error("KORM-MAP-002", () => { services.ValidateResult(checkedColumn, member with { ConversionId = "cast.int16.checked" }); return Task.CompletedTask; });
    await Error("KORM-MAP-003", () => Task.FromResult(Read<int>("n", 4, "cast.int32.checked")));
    await Error("KORM-TYPE-005", () => Task.FromResult(Read<DateTime>("zero_stamp", 9)));
    T Read<T>(string alias,int ordinal,string? conversion=null) =>
        services.BindRawReader<T>(reader,ordinal,new(0,alias,typeof(T),default(T) is null,conversion))(reader,ordinal);
}
await using (var tx = await db.BeginTransactionAsync())
{
    await using (var borrowed = await MySqlSession.BorrowAsync(db,family,tx)) { }
    await tx.RollbackAsync();
}
cmd.CommandText = await File.ReadAllTextAsync(args[2]);
await cmd.ExecuteNonQueryAsync();
try
{
    cmd.CommandText = "INSERT INTO korda_driver_parent VALUES (1,1)";
    await cmd.ExecuteNonQueryAsync();
    ScalarTests.PhysicalIntegerColumns(session);
    var reader = new MySqlCatalogReader();
    var catalogOptions = new SchemaReadOptions(profile,[new("*",db.Database,"korda_driver_*")],[],
        new("Demo.Rows",true,true),[],UnresolvedTypePolicy.Record);
    var snapshot = await reader.ReadAsync(db,catalogOptions);
    await CatalogTests.CheckTemporaryTables(db, catalogOptions);
    await CatalogTests.CheckCoherence(db,endpoint,catalogOptions);
    try
    {
        await reader.ReadAsync(db,catalogOptions with { UnresolvedTypes = UnresolvedTypePolicy.Error });
        throw new Exception("Expected an unresolved MySQL enum to require an explicit codec.");
    }
    catch (SchemaValidationException error) when (error.Diagnostics.Any(d => d.Code == "ORMSCHEMA007")) { }
    var table = snapshot.Relations.Single(t => t.Name.Name == "korda_driver_values");
    var byName = table.Columns.ToDictionary(c => c.Name);
    Check(table.ForeignKeys.Single().SourceColumns.SequenceEqual(new[]{byName["a"].Id,byName["b"].Id}),"foreign key order");
    Check(byName["hidden_sum"].Hidden && byName["doubled"].Generation.Kind == SchemaColumnGenerationKind.ComputedStored,"generated columns");
    Check(byName["amount"].Generation.Expression == "NULL" && byName["text_value"].Generation.Kind == SchemaColumnGenerationKind.None,"effective default vs absence");
    Check(byName["unsigned_value"].Facets.Unsigned == true && byName["amount"].Facets is { Precision:5, Scale:2 } &&
        byName["local_time"].Facets.FractionalSeconds == 6,"facets");
    Check(snapshot.Types.Single(t => t.Id == byName["json_value"].TypeId).Binding?.ClrTypeName == "Korda.Orm.JsonText" &&
        snapshot.Types.Single(t => t.Id == byName["plain_text"].TypeId).Binding?.ClrTypeName == "System.String","JSON versus ordinary text");
    Check(snapshot.Types.Single(t => t.Id == byName["mood"].TypeId).EnumLabels.SequenceEqual(new[]{"sad","ok","happy"}),"enum label order");
    var choicesType = snapshot.Types.Single(t => t.Id == byName["choices"].TypeId);
    Check(choicesType.StoreName.Name.StartsWith("set(",StringComparison.OrdinalIgnoreCase) &&
        choicesType.Id != byName["mood"].TypeId && choicesType.EnumLabels.SequenceEqual(new[]{"sad","ok","happy"}),"distinct SET physical type");
    var moodCodec = new SchemaTypeBinding("System.String","Korda.Orm.SqlTypes.NullableText","fixture.mysql.mood");
    var setCodec = moodCodec with { CodecId = "fixture.mysql.choices" };
    var strict = await reader.ReadAsync(db,catalogOptions with {
        UnresolvedTypes = UnresolvedTypePolicy.Error,
        Overrides = [new(byName["mood"].Id, TypeBinding:moodCodec), new(choicesType.Id, TypeBinding:setCodec)]
    });
    Check(SchemaBindingResolver.Resolve(strict,byName["mood"].Id) == moodCodec &&
        SchemaBindingResolver.Resolve(strict,byName["choices"].Id) == setCodec,"explicit enum and set bindings");
    var shape = ResultShape.Flat([new(0, "a", SqlTypes.Int32.Descriptor)]);
    var wait = SqlTemplates.Declare<int>("SELECT a FROM korda_driver_parent WHERE SLEEP(10)=0 ORDER BY a", profile, [], shape);
    var fresh = SqlTemplates.Declare<int>("SELECT a FROM korda_driver_parent ORDER BY a", profile, [], shape);
    await using var timed = await MySqlSession.BorrowAsync(db, family, options: new(TimeoutSeconds: 1));
    using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
    var watch = System.Diagnostics.Stopwatch.StartNew();
    try
    {
        await wait.Bind(ParameterValues.Empty).SingleAsync(timed, cancellation.Token);
        throw new InvalidOperationException("The running query ignored cancellation.");
    }
    catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    Check(watch.Elapsed < TimeSpan.FromSeconds(5), "in-flight cancellation");
    Check(await fresh.Bind(ParameterValues.Empty).SingleAsync(timed) == 1, "reused after cancellation");
    try
    {
        await wait.Bind(ParameterValues.Empty).SingleAsync(timed);
        throw new InvalidOperationException("The session ignored its one-second timeout.");
    }
    catch (MySqlException error) when (error.ErrorCode == MySqlErrorCode.CommandTimeoutExpired) { }
    Check(await fresh.Bind(ParameterValues.Empty).SingleAsync(timed) == 1, "reused after timeout");
}
finally
{
    cmd.CommandText = "DROP TABLE korda_driver_values; DROP TABLE korda_driver_parent";
    await cmd.ExecuteNonQueryAsync();
}

void Add<T>(SqlType<T> type,T value,string name)
{
    int i = cmd.Parameters.Count;
    var occurrence = new ParameterOccurrence(new(i+1),0,i,name,type.Descriptor);
    cmd.Parameters.Add(services.Parameters.Create(cmd,type,value,occurrence));
}

static void Check(bool ok,string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

static async Task Error(string code,Func<Task> run)
{
    try { await run(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
    throw new Exception("Expected " + code);
}
