using System;
using Korda.Orm;
using Korda.Orm.Execution;

internal static partial class Program
{
    private static void CheckSnapshotPolicies(OrmSession session)
    {
        foreach (bool ordinary in new[] { true, false })
        {
            int Capture(Func<int, int> copy) => ordinary ? OriginalCustomCapture(session, copy) : CustomCapture(session, copy);
            Events.Clear();
            var failure = new FormatException("copy failed");
            try { Capture(_ => { Events.Add("snapshot"); throw failure; }); throw new InvalidOperationException("The snapshot exception disappeared."); }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-005" && ReferenceEquals(error.InnerException, failure)) { }
            if (string.Join(",", Events) != "value,snapshot")
                throw new InvalidOperationException("The later limit or session ran after the first snapshot failed.");
            Events.Clear();
            if (Capture(n => Read(n + 10, "snapshot")) != 17 || string.Join(",", Events) != "value,snapshot,limit,session")
                throw new InvalidOperationException("A successful snapshot changed value or order.");
            foreach (bool nullInput in new[] { true, false })
            {
                Events.Clear();
                string Null(string value) => Read<string>(null!, "snapshot");
                string value = nullInput ? null! : "ready";
                try
                {
                    _ = ordinary ? OriginalRequiredPolicy(session, value, Null) : RequiredPolicy(session, value, Null);
                    throw new InvalidOperationException("A required NULL reached execution.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-BIND-004" && error.Operation == "Capture") { }
                if (string.Join(",", Events) != (nullInput ? "value" : "value,snapshot"))
                    throw new InvalidOperationException("A required input or snapshot output failed at the wrong point.");
            }
            Events.Clear();
            try
            {
                _ = ordinary ? OriginalMissingTimePolicy(session) : MissingTimePolicy(session);
                throw new InvalidOperationException("An absent copy policy was silently substituted.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-005" && error.Operation == "Capture" && error.InnerException is null) { }
            if (string.Join(",", Events) != "value") throw new InvalidOperationException("A missing policy reached session evaluation.");
            Events.Clear();
            var bytes = new byte[] { 7, 19 };
            byte[] Copy(byte[] raw) => Read((byte[])raw.Clone(), "snapshot");
            var saved = ordinary ? OriginalOwnedBinary(session, bytes, Copy) : OwnedBinary(session, bytes, Copy);
            if (bytes[0] != 3 || !saved.AsSpan().SequenceEqual(new byte[] { 7, 19 }) || string.Join(",", Events) != "value,snapshot,session")
                throw new InvalidOperationException("The query lost its owned token or snapshotted twice.");
        }
    }
}
