using Korda.Orm.Execution;

internal static class AnonymousBindingChecks
{
    internal static void Run(OrmSession session)
    {
        const string calculate = "SELECT @left * 10 + @right";
        if (session.QuerySingle<long>(calculate, new { left = 2, right = 3 }) != 23 ||
            session.QuerySingle<long>(calculate, new { right = 4, left = 5 }) != 54 ||
            session.QuerySingle<long>(calculate, new { left = 3_000_000_000L, right = 6 }) != 30_000_000_006L ||
            session.QuerySingle<long>("SELECT @left + @other", new { left = 7, other = 9 }) != 16)
            throw new InvalidOperationException("Incorrect values from distinct anonymous parameter shapes.");

        // Program.cs binds the same CLR shape with a non-nullable string at a different source location.
        string? optionalText = null;
        if (session.QuerySingle<string?>("SELECT @sharedText", new { sharedText = optionalText }) != null)
            throw new InvalidOperationException("The shared anonymous string binder lost SQL NULL.");
    }
}
