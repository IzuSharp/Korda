using System.ComponentModel;
using System.Diagnostics.Metrics;

namespace Korda.Orm.Execution;

/// <summary>Reports a generated SQL site's selected execution path through the Korda.Orm meter.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class CompiledDispatchMetrics
{
    private static readonly Meter Meter = new("Korda.Orm");
    private static readonly Counter<long> Dispatches = Meter.CreateCounter<long>("korda.orm.precompile.dispatches", "{dispatch}");

    /// <summary>Counts a selected static template before command preparation.</summary>
    public static void RecordHit() => Record("CompiledHit");

    /// <summary>Counts replay of frozen values for an unmatched actual profile, including rejected capabilities.</summary>
    public static void RecordProfileMiss() => Record("RuntimeProfileMiss");

    private static void Record(string disposition)
    {
        if (!Dispatches.Enabled) return;
        try
        {
            Dispatches.Add(1, new KeyValuePair<string, object?>("korda.orm.precompile.disposition", disposition));
        }
        catch (Exception)
        {
            // A consumer's MeterListener runs synchronously. Its failure cannot suppress a query or trigger replay.
        }
    }
}
