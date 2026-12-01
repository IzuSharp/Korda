using System.Diagnostics;
using System.Reflection;
using Korda.Orm.Precompile.Protocol;

internal static class HostOutcomes
{
    internal static void Verify(CompilerRequest request)
    {
        var pairs = new Dictionary<CompilerOutcome, (int Exit, string? Error)>
        {
            [CompilerOutcome.Completed] = (0, null),
            [CompilerOutcome.Rejected] = (1, "ORMPC002"),
            [CompilerOutcome.Failed] = (2, "ORMPC025"),
            [CompilerOutcome.Cancelled] = (130, "ORMPC019")
        };
        foreach (var (outcome, expected) in pairs)
        {
            var result = new CompilerResult(1, "0.4.0", outcome, request.Output.InvocationId, request.Output.InputHash,
                [], [], [], [], expected.Error is null ? [] : [new(expected.Error, ProtocolSeverity.Error, "Fixture", null, null, null)],
                [], [], []);
            foreach (var exit in new[] { 0, 1, 2, 64, 130, 137 })
            {
                try { CompilerProtocol.ValidateResult(request, result, exit); }
                catch (ProtocolException e) when (e.Code == "ORMPC019" && exit != expected.Exit) { continue; }
                if (exit != expected.Exit) throw new InvalidOperationException($"Unexpected valid response {exit} / {outcome}.");
            }
        }
    }

    internal static async Task<Process> StartLockHolder(string path)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!, "dotnet"))
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true
        };
        info.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        info.ArgumentList.Add("--hold");
        info.ArgumentList.Add(path);
        var process = Process.Start(info)!;
        if (await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15)) != "locked")
            throw new InvalidOperationException("The fixture child did not acquire its lock.");
        return process;
    }

    internal static async Task<int> Hold(string path)
    {
        using var handle = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        Console.WriteLine("locked");
        await Console.In.ReadLineAsync();
        return 0;
    }
}
