using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Korda.Orm.Precompile.Protocol;
using Microsoft.Build.Framework;
using AsyncTask = System.Threading.Tasks.Task;

namespace Korda.Orm.Precompile.Build;

/// <summary>Runs the package-owned compiler and verifies the response to the current build invocation.</summary>
public sealed class PrecompileTask : Microsoft.Build.Utilities.Task, ICancelableTask
{
    private readonly CancellationTokenSource cancellation = new();

    /// <summary>Absolute path to the selected SDK's .NET host.</summary>
    [Required] public string DotNetHostPath { get; set; } = "";
    /// <summary>Absolute path to the private compiler assembly.</summary>
    [Required] public string CompilerPath { get; set; } = "";
    /// <summary>Absolute invocation-specific path of the versioned request.</summary>
    [Required] public string RequestPath { get; set; } = "";
    /// <summary>Absolute invocation-specific path for the host response.</summary>
    [Required] public string ResultPath { get; set; } = "";

    /// <inheritdoc/>
    public void Cancel() => cancellation.Cancel();

    /// <inheritdoc/>
    public override bool Execute()
    {
        try
        {
            if (!Path.IsPathFullyQualified(DotNetHostPath) || !Path.IsPathFullyQualified(CompilerPath))
                throw CompilerProtocol.Failure("Expected absolute paths for the private compiler and SDK host.");
            var request = CompilerProtocol.ReadRequest(RequestPath);
            ProtocolPaths.Validate(request, RequestPath, ResultPath);
            VerifyTool(CompilerPath, request.Tool.Host);
            VerifyTool(typeof(PrecompileTask).Assembly.Location, request.Tool.BuildTask);
            ProtocolInputs.Verify(request);
            if (File.Exists(ResultPath))
                throw new ProtocolException("ORMPC018", "The invocation result path already exists.");
            var exit = RunHostAsync(cancellation.Token).GetAwaiter().GetResult();
            cancellation.Token.ThrowIfCancellationRequested();
            if (!File.Exists(ResultPath)) throw CompilerProtocol.Failure($"Compiler exited {exit} without a response.");
            var result = CompilerProtocol.ReadResult(ResultPath);
            CompilerProtocol.ValidateResult(request, result, exit);
            foreach (var diagnostic in result.Diagnostics.Concat(result.Sites.SelectMany(s => s.Diagnostics)).Distinct())
                Report(diagnostic);
            if (exit != 0 && !Log.HasLoggedErrors)
                throw CompilerProtocol.Failure($"The private compiler returned {result.Outcome}.");
            if (exit == 0) ProtocolInputs.Verify(request);
            cancellation.Token.ThrowIfCancellationRequested();
            return exit == 0 && !Log.HasLoggedErrors;
        }
        catch (ProtocolException e) { return Error(e.Code, e.Message); }
        catch (OperationCanceledException) { return Error("ORMPC019", "The private compiler was cancelled."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or
            InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return Error("ORMPC019", $"Cannot complete the private compiler invocation ({e.GetType().Name}).");
        }
    }

    private static void VerifyTool(string path, VersionedTool tool)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (Convert.ToHexStringLower(SHA256.HashData(stream)) == tool.Sha256) return;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ProtocolException("ORMPC001", $"Cannot read the private {tool.Name} tool.");
        }
        throw new ProtocolException("ORMPC001", $"The private {tool.Name} tool differs from the captured SDK request.");
    }

    private async Task<int> RunHostAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(DotNetHostPath)
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardInputEncoding = new UTF8Encoding(false)
        };
        foreach (var argument in new[] { CompilerPath, "--request", RequestPath, "--result", ResultPath })
            start.ArgumentList.Add(argument);
        using var child = Process.Start(start) ?? throw CompilerProtocol.Failure("Cannot start the private compiler.");
        // Manifests carry diagnostics. Drain even large logs without holding them in the MSBuild node.
        using var pipeTimeout = new CancellationTokenSource();
        var drain = AsyncTask.WhenAll(
            child.StandardOutput.BaseStream.CopyToAsync(Stream.Null, pipeTimeout.Token),
            child.StandardError.BaseStream.CopyToAsync(Stream.Null, pipeTimeout.Token));
        try
        {
            await child.WaitForExitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (!child.HasExited)
            {
                try
                {
                    await child.StandardInput.WriteAsync("cancel\n").ConfigureAwait(false);
                    await child.StandardInput.FlushAsync().ConfigureAwait(false);
                }
                catch (IOException) { /* The child may already have closed its input. */ }
                using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                try { await child.WaitForExitAsync(grace.Token).ConfigureAwait(false); }
                catch (OperationCanceledException)
                {
                    if (!child.HasExited)
                    {
                        try { child.Kill(entireProcessTree: true); }
                        catch (InvalidOperationException) when (child.HasExited) { }
                    }
                    await child.WaitForExitAsync().ConfigureAwait(false);
                }
            }
            throw;
        }
        finally
        {
            pipeTimeout.CancelAfter(TimeSpan.FromSeconds(5));
            await drain.ConfigureAwait(false);
        }
        return child.ExitCode;
    }

    private void Report(CompilerDiagnostic diagnostic)
    {
        var range = diagnostic.Source;
        // SourceRange carries a zero-based UTF-16 offset and one-based diagnostic lines and columns.
        var line = range?.StartLine ?? 0;
        var column = range?.StartColumn ?? 0;
        var endLine = range?.EndLine ?? 0;
        var endColumn = range?.EndColumn ?? 0;
        switch (diagnostic.Severity)
        {
            case ProtocolSeverity.Error:
                Log.LogError(null, diagnostic.Code, null, range?.LogicalPath, line, column, endLine, endColumn, diagnostic.Message);
                break;
            case ProtocolSeverity.Warning:
                Log.LogWarning(null, diagnostic.Code, null, range?.LogicalPath, line, column, endLine, endColumn, diagnostic.Message);
                break;
            default:
                Log.LogMessage(MessageImportance.Low, "{0}: {1}", diagnostic.Code, diagnostic.Message);
                break;
        }
    }

    private bool Error(string code, string message)
    {
        Log.LogError(null, code, null, null, 0, 0, 0, 0, message);
        return false;
    }
}
