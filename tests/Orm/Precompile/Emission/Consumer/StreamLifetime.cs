using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private sealed class TrackedConnection() : SqliteConnection("Data Source=:memory:")
    {
        internal int Created;
        internal int Released;
        internal Action? OnCreate;
        internal Action<DbParameterCollection>? ObserveParameters;
        internal Exception? DisposeFailure;

        protected override DbCommand CreateDbCommand()
        {
            Created++;
            OnCreate?.Invoke();
            return new TrackedCommand(this);
        }

        private sealed class TrackedCommand(TrackedConnection owner) : SqliteCommand("", owner)
        {
            protected override DbDataReader ExecuteDbDataReader(System.Data.CommandBehavior behavior)
            {
                owner.ObserveParameters?.Invoke(Parameters);
                return base.ExecuteDbDataReader(behavior);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) owner.Released++;
                base.Dispose(disposing);
                if (disposing && owner.DisposeFailure is { } failure) throw failure;
            }
        }
    }

    private static void CheckStreamLifetime()
    {
        using var connection = new TrackedConnection();
        connection.Open();
        foreach (int limit in new[] { 32766, 41 })
        {
            var profile = SqliteProfile.Create(limit);
            var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
            foreach (bool original in new[] { true, false })
            foreach (bool bound in new[] { true, false })
            {
                IAsyncEnumerable<int> Open(CancellationToken token) => (original, bound) switch
                {
                    (true, true) => OriginalBoundStreamRows(session, limit, 31, token),
                    (false, true) => BoundStreamRows(session, limit, 31, token),
                    (true, false) => OriginalStreamRows(session, 31, token),
                    _ => StreamRows(session, 31, token)
                };
                string expected = bound ? "profile,parameters,session,token" : "value,session,token";
                Events.Clear();
                int created = connection.Created, disposed = connection.Released;
                var stream = Open(default);
                var iterator = stream.GetAsyncEnumerator();
                if (string.Join(",", Events) != expected || connection.Created != created)
                    throw new InvalidOperationException("Constructing a stream changed evaluation order or opened a driver command.");
                RejectStream("KORM-EXEC-004", () => stream.GetAsyncEnumerator());
                using var entered = new ManualResetEventSlim();
                using var resume = new ManualResetEventSlim();
                connection.OnCreate = () =>
                {
                    entered.Set();
                    if (!resume.Wait(TimeSpan.FromSeconds(20))) throw new TimeoutException("The stream command never resumed.");
                };
                var move = Task.Run(async () => await iterator.MoveNextAsync());
                try
                {
                    if (!entered.Wait(TimeSpan.FromSeconds(20))) throw new TimeoutException("The stream never reached the driver.");
                    RejectStream("KORM-EXEC-005", () => iterator.MoveNextAsync());
                    RejectStream("KORM-EXEC-005", () => iterator.DisposeAsync());
                }
                finally { connection.OnCreate = null; resume.Set(); }
                if (!move.GetAwaiter().GetResult() || iterator.Current != 31)
                    throw new InvalidOperationException("The admitted stream lost its row.");
                iterator.DisposeAsync().GetAwaiter().GetResult();
                iterator.DisposeAsync().GetAwaiter().GetResult();
                if (connection.Created != created + 1 || connection.Released != disposed + 1 || string.Join(",", Events) != expected)
                    throw new InvalidOperationException("Early disposal released a stream more than once or reevaluated an input.");
                Events.Clear();
                var cancelled = Open(new CancellationToken(true)).GetAsyncEnumerator();
                try { cancelled.MoveNextAsync().GetAwaiter().GetResult(); throw new InvalidOperationException("Pre-cancelled stream ran."); }
                catch (OperationCanceledException) { }
                cancelled.DisposeAsync().GetAwaiter().GetResult();
                if (connection.Created != created + 1 || string.Join(",", Events) != expected)
                    throw new InvalidOperationException("Cancelled admission opened a command or changed caller effects.");
            }
            session.DisposeAsync().GetAwaiter().GetResult();
        }
    }

    private static void RejectStream(string code, Action run)
    {
        try { run(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
