using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

internal sealed class BatchTargetProbe(bool creates) : DbBatchCommand
{
    private readonly SqliteCommand parameters = new();
    internal int LocalCreations;
    [AllowNull] public override string CommandText { get; set; } = "";
    public override CommandType CommandType { get; set; }
    public override int RecordsAffected => 0;
    protected override DbParameterCollection DbParameterCollection => parameters.Parameters;
    public override bool CanCreateParameter => creates;
    public override DbParameter CreateParameter()
    {
        LocalCreations++;
        return creates ? new SqliteParameter() : throw new InvalidOperationException("Missing local parameter factory.");
    }
}

internal static partial class Program
{
    private static void BatchTargetChecks(TestServices services)
    {
        var local = new BatchTargetProbe(true);
        var fallback = new BatchTargetProbe(false);
        var input = Sql.Param("n", SqlTypes.NullableInt64);
        var occurrence = new ParameterOccurrence(input.Id, -1, 0, "p0", input.Type.Descriptor);
        var args = new BoundArguments(new("batch-target"), [occurrence], ParameterValues.Empty.With(input, (long?)null));
        var runtime = new RuntimeExecutionArguments(args);
        runtime.Bind(ParameterTarget.For(local, services), services);
        runtime.Bind(ParameterTarget.For(fallback, services), services);
        Require(local.LocalCreations == 1 && fallback.LocalCreations == 0 && services.BatchFallbacks == 1,
            "A parameter target selected the wrong creation route.");
        Require(local.Parameters.Count == 1 && fallback.Parameters.Count == 1 && local.Parameters[0].Value is DBNull &&
                !ReferenceEquals(local.Parameters[0], fallback.Parameters[0]), "A target reused an attached parameter or lost SQL NULL.");

        var nullableOutput = new OutputValue<long?>();
        var pending = new PendingOutputValues();
        Require(((IOutputSlot)nullableOutput).TryClaim(), "A fresh output could not be claimed.");
        pending.AddClaim(nullableOutput);
        pending.Stage(nullableOutput, (long?)null);
        Require(!nullableOutput.TryGetValue(out _), "An output NULL was visible before publication.");
        pending.Publish();
        Require(nullableOutput.TryGetValue(out var result) && result is null,
            "A published nullable output was mistaken for an unavailable value.");
    }
}
