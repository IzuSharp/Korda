using System.Data;
using System.Data.Common;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

internal sealed record MappedEntry(long Id, long? Score);
internal readonly record struct EntryKey(long Id);
internal readonly record struct CompiledKey(long Id);

internal static class MappedExecution
{
    internal static async Task VerifyAsync(SqliteConnection connection)
    {
        var services = new LifecycleServices();
        using (var setup = connection.CreateCommand())
        {
            setup.CommandText = "create table entries(id integer, score integer); insert into entries values (1,NULL),(2,9);";
            setup.ExecuteNonQuery();
        }
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var table = Table.Define(new(["entries"]));
        var id = table.Column("id", SqlTypes.Int64);
        var score = table.Column("score", SqlTypes.NullableInt64);
        var query = Sql.Select(Sql.Project<MappedEntry>(score.As("Score"), id.As("Id"))).From(table).OrderBy(id.Asc());
        if (!(await query.ToListAsync(session)).SequenceEqual([new MappedEntry(1, null), new(2, 9)]))
            throw new Exception("Generated DTO did not materialize the ordered Fluent result.");

        var list = Sql.ListParam("ids", SqlTypes.Int64);
        var filter = Sql.Select(Sql.Project<EntryKey>(id.As("Id"))).From(table).Where(id.In(list)).OrderBy(id.Asc());
        async Task<List<EntryKey>> Keys(params long[] values) =>
            await SqlRenderer.RenderAndBind(filter, services.Profile, ParameterValues.Empty.WithList(list, values)).ToListAsync(session);
        if (!(await Keys(2, 1)).SequenceEqual([new EntryKey(1), new(2)]) || (await Keys()).Count != 0 ||
            !(await Keys(2)).SequenceEqual([new EntryKey(2)]))
            throw new Exception("Expanded, empty and changed lists failed a generated struct mapping.");

        var compiledTemplate = SqlTemplates.Declare<CompiledKey>("select id as Id from entries order by id",
            services.Profile, [], ResultShape.Flat([new(0, "Id", SqlTypes.Int64.Descriptor)]));
        var compiled = new CompiledQuery<int, CompiledKey>(compiledTemplate, static (in int _) => { },
            static provider => new EmptyArguments(provider));
        if (!(await compiled.ToListAsync(session, 0)).SequenceEqual([new CompiledKey(1), new(2)]))
            throw new Exception("The real compiled terminal failed to discover or execute its generated row mapper.");

        var stream = query.StreamAsync(session).GetAsyncEnumerator();
        try
        {
            if (!await stream.MoveNextAsync() || stream.Current != new MappedEntry(1, null))
                throw new Exception("Unexpected first stream row.");
            try { await query.FirstAsync(session); throw new Exception("Expected concurrent operation rejection."); }
            catch (KordaOrmException error) when (error.Code == "KORM-EXEC-002") { }
        }
        finally { await stream.DisposeAsync(); }
        try { await query.FirstAsync(session, new CancellationToken(true)); throw new Exception("Expected pre-cancellation."); }
        catch (OperationCanceledException) { }

        var template = SqlRenderer.Render(query, services.Profile);
        var wrong = SqlTemplates.Declare<MappedEntry>("select 1 as wrong, 2 as Id", services.Profile, [], template.Result);
        try { await wrong.Bind(ParameterValues.Empty).FirstAsync(session); throw new Exception("Expected first-row shape rejection."); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        var empty = SqlTemplates.Declare<MappedEntry>("select 1 as wrong, 2 as Id where 0", services.Profile, [], template.Result);
        if ((await empty.Bind(ParameterValues.Empty).ToListAsync(session)).Count != 0 ||
            await query.FirstAsync(session) != new MappedEntry(1, null))
            throw new Exception("Empty result or post-error connection reuse failed.");

        using var tx = connection.BeginTransaction();
        await using (var borrowed = OrmSession.Borrow(connection, services.Profile, services, tx))
        {
            var insert = SqlTemplates.DeclareMutation("insert into entries values (3,4)", services.Profile, []);
            await insert.Bind(ParameterValues.Empty).ExecuteAsync(borrowed);
            if ((await query.ToListAsync(borrowed)).Last() != new MappedEntry(3, 4))
                throw new Exception("Borrowed transaction did not see the inserted row.");
        }
        tx.Rollback();
        if ((await query.ToListAsync(session)).Count != 2) throw new Exception("Borrowed transaction rollback failed.");
    }
}

internal sealed class LifecycleServices : MappingServices
{
    public override SqlProfile Profile { get; } = RenderProfiles.Sqlite();
    internal LifecycleServices() => Commands = new LayoutCommandFactory(Parameters, this);
    public override ProviderCapabilities Capabilities => new(false, false, true);
    public override CommandFactory<BoundArguments> Commands { get; }
    public override ParameterEncoder Parameters { get; } = new Encoder();

    private sealed class Encoder : ParameterEncoder
    {
        public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            var parameter = target.CreateParameter();
            parameter.ParameterName = occurrence.Name;
            parameter.Value = value is null ? DBNull.Value : value;
            return parameter;
        }

        public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type, ParameterDirection direction,
            T input, ParameterOccurrence occurrence) => throw new NotSupportedException();
    }
    public override void ValidateConnection(DbConnection connection, DbTransaction? transaction)
    {
        if (transaction is not null && transaction.Connection != connection)
            throw new InvalidOperationException("The transaction belongs to another connection.");
    }
    public override void ValidateParameter(SqlTypeDescriptor type)
    {
        if (type.ClrType != typeof(long)) throw new InvalidOperationException("Unexpected fixture parameter type.");
    }
    public override void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) => ValidateParameter(type.Descriptor);
    public override int GetDefaultCommandTimeout(DbConnection connection) => 30;
}

internal sealed class EmptyArguments(ProviderServices services) : CompiledArgumentFactory<int>(services)
{
    public override void Validate(in int args) { }
    protected override void Add(in ParameterTarget target, in int args) { }
}
