using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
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
