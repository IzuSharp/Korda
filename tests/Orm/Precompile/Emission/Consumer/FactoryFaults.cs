using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;

internal static partial class Program
{
    private sealed class FaultWriter(Exception primary) : IProviderWriteCodec<int>
    {
        internal int Adds;
        public void ValidateType(SqlTypeDescriptor type) { }
        public void ValidateValue(SqlType<int> type, int value, ParameterOccurrence occurrence) { }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public DbParameter Create(in ParameterTarget target, SqlType<int> type, int value, ParameterOccurrence occurrence)
        {
            Adds++;
            throw primary;
        }
    }

    private static void CheckExplicitValidation(OrmSession session, int limit)
    {
        foreach (bool original in new[] { true, false })
        {
            Events.Clear();
            foreach (bool missing in new[] { false, true })
            foreach (bool withItem in new[] { false, true })
            {
                Events.Clear();
                CapturedParameter<int> Token() => ParameterCapture.Capture(SqlTypes.Define<int>(SqlTypes.Int32.Descriptor,
                    n => Read(n + 1, "snapshot")), 0);
                try
                {
                    bool? result = withItem
                        ? (original ? OriginalReplayFrozenItem(session, missing, Token) : ReplayFrozenItem(session, missing, Token))
                        : (original ? OriginalReplayFrozenChoice(session, missing) : ReplayFrozenChoice(session, missing));
                    if (missing || result != true) throw new InvalidOperationException("Invalid or altered frozen list.");
                }
                catch (KordaOrmException e) when (missing && e.Code == "KORM-BIND-001" && e.Operation == "Bind") { }
                string expected = missing ? "choice" : withItem ? "choice,snapshot,session" : "choice,session";
                if (string.Join(",", Events) != expected) throw new InvalidOperationException("The frozen list choice or token moved across dispatch.");
            }
            Events.Clear();
            int snapshots = 0;
            int Copy(int n) { snapshots++; return Read(n + 1, "copy"); }
            ParameterValues Scalar(Param<int> slot)
            {
                if (slot.Id.Value <= 1) throw new InvalidOperationException("This case needs a runtime handle different from layout slot one.");
                return Read(ParameterValues.Empty.With(slot, 16), "bound");
            }
            int value = original ? OriginalFrozenExplicitScalar(session, limit, Copy, Scalar) : FrozenExplicitScalar(session, limit, Copy, Scalar);
            if (value != 17 || snapshots != 1 || string.Join(",", Events) != "copy,bound,session")
                throw new InvalidOperationException("An explicit scalar lost the original handle or repeated its snapshot.");
            Events.Clear();
            snapshots = 0;
            ParameterValues List(ListParam<int> slot)
            {
                if (slot.Id.Value <= 1) throw new InvalidOperationException("The list needs an independent runtime handle.");
                return Read(ParameterValues.Empty.WithList(slot, new[] { 8, 0 }), "bound");
            }
            bool? member = original ? OriginalFrozenExplicitList(session, limit, Copy, List) : FrozenExplicitList(session, limit, Copy, List);
            if (member != true || snapshots != 2 || string.Join(",", Events) != "copy,copy,bound,session")
                throw new InvalidOperationException("An explicit list lost a captured element or captured it twice.");

            for (int mode = 0; mode < 3; mode++)
            {
                Events.Clear();
                ParameterValues Bind(ListParam<int> list) => Read(mode switch {
                    0 => ParameterValues.Empty.WithList(list, Array.Empty<int>()),
                    1 => ParameterValues.Empty, _ => ParameterValues.Empty.WithList(list, new[] { 1 }) }, "bind");
                try
                {
                    bool? result = original ? OriginalEmptyMembership(session, limit, Bind) : EmptyMembership(session, limit, Bind);
                    if (mode != 0 || result != true) throw new InvalidOperationException("An invalid or unmatched empty binding succeeded.");
                }
                catch (KordaOrmException e) when (mode != 0 && e.Operation == "Bind" && e.Code == (mode == 1 ? "KORM-BIND-001" : "KORM-BIND-003")) { }
                if (string.Join(",", Events) != (mode == 0 ? "bind,session" : "bind"))
                    throw new InvalidOperationException("A zero-list validation moved across the session getter.");
            }
        }
        using var tracked = new TrackedConnection();
        tracked.Open();
        var profile = SqliteProfile.Create(limit);
        var trackedSession = OrmSession.Borrow(tracked, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
        foreach (bool original in new[] { true, false })
        {
            Events.Clear();
            int[] physical = [];
            tracked.ObserveParameters = collection => physical = System.Linq.Enumerable.ToArray(
                System.Linq.Enumerable.Select(System.Linq.Enumerable.Cast<DbParameter>(collection), p => Convert.ToInt32(p.Value)));
            int Left(int value) => Read(value + 3, "left");
            int Right(int value) => Read(value * 2, "right");
            ParameterValues Inputs(Param<int> left, Param<int> right)
            {
                if (left.Id == right.Id) throw new InvalidOperationException("Same labels collapsed distinct handles.");
                return Read(ParameterValues.Empty.With(right, 6).With(left, 31), "bound");
            }
            int observed = original ? OriginalDistinctExplicitScalars(trackedSession, limit, Left, Right, Inputs)
                : DistinctExplicitScalars(trackedSession, limit, Left, Right, Inputs);
            if (observed != (34 ^ 12) || string.Join(",", Events) != "right,left,bound,session" ||
                !System.Linq.Enumerable.SequenceEqual(physical, new[] { 34, 12, 34, 12 }))
                throw new InvalidOperationException("Same-label handle traces or physical parameters changed: " +
                    string.Join(",", Events) + " / " + string.Join(",", physical));
            Events.Clear();
            int commands = tracked.Created;
            ParameterValues Missing(Param<int> left, Param<int> right) => Read(ParameterValues.Empty.With(left, 31), "missing");
            try
            {
                _ = original ? OriginalDistinctExplicitScalars(trackedSession, limit, Left, Right, Missing)
                    : DistinctExplicitScalars(trackedSession, limit, Left, Right, Missing);
                throw new InvalidOperationException("The other same-label parameter satisfied a missing handle.");
            }
            catch (KordaOrmException e) when (e.Code == "KORM-BIND-001") { }
            if (string.Join(",", Events) != "left,missing" || commands != tracked.Created)
                throw new InvalidOperationException("A missing handle reached the session or command factory.");
        }
        tracked.ObserveParameters = null;
        var emptyCodecs = new ProviderCodecCatalogBuilder().Build();
        var faulty = OrmSession.Borrow(tracked, profile, new SqliteServices(profile, emptyCodecs));
        var canceled = new CancellationToken(canceled: true);
        int before = tracked.Created;
        foreach (bool original in new[] { true, false })
        foreach (bool missing in new[] { false, true })
        foreach (var token in new[] { CancellationToken.None, canceled })
        {
            Events.Clear();
            ParameterValues Values(Param<int> p) => Read(missing ? ParameterValues.Empty : ParameterValues.Empty.With(p, 17), "bind");
            try
            {
                var pending = original ? OriginalExplicitPrecedence(faulty, limit, Values, token) : ExplicitPrecedence(faulty, limit, Values, token);
                pending.GetAwaiter().GetResult();
                throw new InvalidOperationException("Invalid binding, cancellation or codec admission disappeared.");
            }
            catch (KordaOrmException e) when (missing && e.Code == "KORM-BIND-001" && e.Operation == "Bind") { }
            catch (OperationCanceledException e) when (!missing && token.IsCancellationRequested && e.CancellationToken == token) { }
            catch (KordaOrmException e) when (!missing && !token.IsCancellationRequested && e.Code == "KORM-BIND-005" && e.Operation == "Bind") { }
            if (string.Join(",", Events) != (missing ? "bind" : "bind,session,token") || before != tracked.Created)
                throw new InvalidOperationException("Explicit binding precedence changed caller effects or reached the driver.");
        }
        faulty.DisposeAsync().GetAwaiter().GetResult();
    }

    private static void CheckFactoryFaults()
    {
        using var connection = new TrackedConnection();
        connection.Open();
        var profile = SqliteProfile.Create();
        var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
        int before = connection.Created;
        foreach (var (read, code) in new (Func<OrmSession, int>, string)[] {
            (DefaultToken, "KORM-BIND-001"), (CrossedToken, "KORM-BIND-002") })
        {
            Events.Clear();
            try { read(session); throw new InvalidOperationException("An invalid token reached the provider."); }
            catch (KordaOrmException error) when (error.Code == code && error.Operation == "Bind") { }
            if (connection.Created != before || string.Join(",", Events) != "value,session")
                throw new InvalidOperationException("The pure validator changed caller effects or created a command.");
        }
        Events.Clear();
        try { InvalidEmptyMembership(session); throw new InvalidOperationException("An unvalidated empty binding reached the provider."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-001" && error.Operation == "Bind") { }
        if (connection.Created != before || string.Join(",", Events) != "session")
            throw new InvalidOperationException("Default empty args did not fail before driver admission.");
        var primary = new FormatException("injected write");
        var cleanup = new ApplicationException("injected release");
        var writer = new FaultWriter(primary);
        var codecs = new ProviderCodecCatalogBuilder().AddWrite(SqlTypes.Int32.Descriptor.Id, writer).Build();
        var faulty = OrmSession.Borrow(connection, profile, new SqliteServices(profile, codecs));
        int disposed = connection.Released;
        connection.DisposeFailure = cleanup;
        try { WriterFault(faulty); throw new InvalidOperationException("The generated parameter writer did not fail."); }
        catch (FormatException error) when (ReferenceEquals(error, primary))
        {
            if (!ReferenceEquals(error.Data["KordaCleanupException"], cleanup) ||
                error.StackTrace?.Contains(nameof(FaultWriter), StringComparison.Ordinal) != true)
                throw new InvalidOperationException("Cleanup replaced the writer's failure or stack.", error);
        }
        finally { connection.DisposeFailure = null; }
        if (writer.Adds != 1 || connection.Created != before + 1 || connection.Released != disposed + 1)
            throw new InvalidOperationException("A partial command was retried, leaked or released twice.");
        faulty.DisposeAsync().GetAwaiter().GetResult();
        session.DisposeAsync().GetAwaiter().GetResult();
    }
}
