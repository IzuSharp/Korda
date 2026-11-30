namespace Korda.Orm.Execution;

/// <summary>The timeout in seconds. Null preserves the provider default and zero requests no limit.</summary>
public sealed record CommandOptions(int? TimeoutSeconds = null)
{
    /// <summary>Gets the timeout for a newly created command.</summary>
    public int? TimeoutSeconds
    {
        get;
        init => field = Checked(value);
    } = Checked(TimeoutSeconds);

    private static int? Checked(int? value) => value < 0
        ? throw Diagnostics.Range("KORM-EXEC-001", nameof(TimeoutSeconds),
            "Execution profile, provider, transaction, or timeout is incompatible with this invocation.")
        : value;
}
