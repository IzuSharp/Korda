using System;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private sealed class EntryMapping : CompiledMapping<int>
    {
        internal int BindCount { get; private set; }
        internal EntryMapping() : base(Mapping<int>.Get().Members) { }

        public override Dapper.RowFactory<int> Bind(ResultShape shape, ProviderServices services)
        {
            BindCount++;
            return Mapping<int>.Get().Bind(shape, services);
        }

        public override Dapper.RowFactory<int> BindRaw(ProviderServices services) =>
            throw new InvalidOperationException("The typed entry lost its declared result.");
    }

    private static ParameterValues EntryValues(Param<int> slot, int value, bool missing)
    {
        Events.Add("parameters");
        return missing ? ParameterValues.Empty : ParameterValues.Empty.With(slot, value);
    }

    private static void CheckBoundEntries(SqliteConnection connection, OrmSession session, int limit)
    {
        using var sql = connection.CreateCommand();
        sql.CommandText = "CREATE TABLE IF NOT EXISTS entry_transfer (v INTEGER NOT NULL)";
        sql.ExecuteNonQuery();
        var options = new CommandOptions(11);
        foreach (bool original in new[] { true, false })
        {
            var mapping = new EntryMapping();
            sql.CommandText = "DELETE FROM entry_transfer; INSERT INTO entry_transfer VALUES(1)";
            sql.ExecuteNonQuery();
            Events.Clear();
            var row = original ? OriginalBoundEntryRow(limit, 29, false, options, mapping) :
                BoundEntryRow(limit, 29, false, options, mapping);
            if (mapping.BindCount != 0 || row.DeclaredResult is null || !ReferenceEquals(row.Options, options) ||
                string.Join(",", Events) != "profile,parameters,mapping,options")
                throw new InvalidOperationException("Creating the query entry changed mapping, options or evaluation order.");
            using (var reader = row.QueryMultiple(session))
            {
                if (reader.ReadSingle<int>() != 29 || mapping.BindCount == 0)
                    throw new InvalidOperationException("The explicit result mapping lost the bound row.");
                reader.Complete();
            }
            Consumed(() => row.QueryMultiple(session));
            Events.Clear();
            var combined = original ? OriginalCombinedEntryRow(limit, 47, false, options, mapping) :
                CombinedEntryRow(limit, 47, false, options, mapping);
            if (string.Join(",", Events) != "profile,parameters,mapping,options")
                throw new InvalidOperationException("RenderAndBind reordered its values or entry options.");
            using (var reader = combined.QueryMultiple(session))
            {
                if (reader.ReadSingle<int>() != 47) throw new InvalidOperationException("The combined bind lost its frozen input.");
                reader.Complete();
            }
            Events.Clear();
            var write = original ? OriginalBoundEntryMutation(limit, 37, false, options) :
                BoundEntryMutation(limit, 37, false, options);
            sql.CommandText = "SELECT v FROM entry_transfer";
            if ((long)sql.ExecuteScalar()! != 1 || write.DeclaredResult is not null || !ReferenceEquals(write.Options, options) ||
                string.Join(",", Events) != "profile,parameters,options")
                throw new InvalidOperationException("Creating the mutation entry executed or changed its options.");
            if (write.Execute(session) != 1 || (long)sql.ExecuteScalar()! != 37)
                throw new InvalidOperationException("The transferred mutation lost its frozen parameters.");
            Consumed(() => write.Execute(session));
            var deferred = original ? OriginalBoundEntryMutation(limit, 83, false, options) :
                BoundEntryMutation(limit, 83, false, options);
            var profile = SqliteProfile.Create(limit);
            var noWriters = OrmSession.Borrow(connection, profile,
                new SqliteServices(profile, new ProviderCodecCatalogBuilder().Build()));
            try
            {
                deferred.Execute(noWriters);
                throw new InvalidOperationException("An entry with no provider writer was admitted.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-005" && error.Operation == "Bind") { }
            if ((long)sql.ExecuteScalar()! != 37 || deferred.Execute(session) != 1 || (long)sql.ExecuteScalar()! != 83)
                throw new InvalidOperationException("A preflight failure claimed the entry or changed the database.");
            noWriters.DisposeAsync().AsTask().GetAwaiter().GetResult();
            foreach (bool mutation in new[] { false, true })
            {
                Events.Clear();
                try
                {
                    _ = mutation
                        ? (original ? OriginalBoundEntryMutation(limit, 0, true, options) : BoundEntryMutation(limit, 0, true, options))
                        : (original ? OriginalBoundEntryRow(limit, 0, true, options, mapping) : BoundEntryRow(limit, 0, true, options, mapping));
                    throw new InvalidOperationException("Missing input reached the entry.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-BIND-001") { }
                if (string.Join(",", Events) != "profile,parameters" || (long)sql.ExecuteScalar()! != 83)
                    throw new InvalidOperationException("The failed bind reached later arguments or the database.");
            }
        }
        var slot = Sql.Param("input", SqlTypes.Int32);
        var bound = SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(limit)).Bind(ParameterValues.Empty.With(slot, 7));
        var first = bound.AsCommand();
        Consumed(() => bound.AsCommand());
        using var owned = first.QueryMultiple(session);
        if (owned.ReadSingle<int>() != 7) throw new InvalidOperationException("The original bound command lost ownership.");
        owned.Complete();
        var table = Table.Define(Sql.Name("entry_transfer"));
        var boundWrite = SqlRenderer.RenderAndBind(Sql.Update(table).Set(table.Column("v", SqlTypes.Int32), slot).AllRows(),
            SqliteProfile.Create(limit), ParameterValues.Empty.With(slot, 91));
        Events.Clear();
        var ownedWrite = boundWrite.AsCommand(Read(options, "first"));
        Consumed(() => boundWrite.AsCommand(Read(options, "second")));
        if (string.Join(",", Events) != "first,second" || ownedWrite.Execute(session) != 1 || (long)sql.ExecuteScalar()! != 91)
            throw new InvalidOperationException("An escaped mutation changed ownership or options evaluation.");
    }

    private static void Consumed(Action reuse)
    {
        try { reuse(); }
        catch (KordaOrmException error) when (error.Code == "KORM-EXEC-006") { return; }
        throw new InvalidOperationException("The command could be transferred or executed twice.");
    }
}
