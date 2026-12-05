using Korda.Orm.Compiler.Hosting;
using Korda.Orm.Precompile.Protocol;

if (args is not ["--request", var requestPath, "--result", var resultPath] ||
    !Path.IsPathFullyQualified(requestPath) || !Path.IsPathFullyQualified(resultPath))
{
    Console.Error.WriteLine("ORMPC019: expected --request and --result with absolute paths.");
    return 64;
}
using var cancellation = new CancellationTokenSource();
_ = Task.Run(async () =>
{
    while (await Console.In.ReadLineAsync() is { } line)
        if (line == "cancel") { cancellation.Cancel(); break; }
});
CompilerRequest? trusted = null;
try
{
    var request = CompilerProtocol.ReadRequest(requestPath);
    ProtocolPaths.Validate(request, requestPath, resultPath);
    trusted = request;
    var response = CompilerHost.Run(request, cancellation.Token);
    cancellation.Token.ThrowIfCancellationRequested();
    int exit = response.Outcome == CompilerOutcome.Completed ? 0 : 1;
    CompilerProtocol.ValidateResult(request, response, exit);
    CompilerProtocol.WriteResult(resultPath, response);
    return exit;
}
catch (Exception error)
{
    int exit = error is OperationCanceledException ? 130 : 2;
    string code = error switch
    {
        ProtocolException protocol => protocol.Code,
        InvalidDataException data when data.Message.StartsWith("ORMPC018:", StringComparison.Ordinal) => "ORMPC018",
        InvalidDataException data when data.Message.StartsWith("ORMPC001:", StringComparison.Ordinal) => "ORMPC001",
        InvalidDataException data when data.Message.StartsWith("ORMPC007:", StringComparison.Ordinal) => "ORMPC007",
        InvalidDataException data when data.Message.StartsWith("ORMPC006:", StringComparison.Ordinal) => "ORMPC006",
        InvalidOperationException op when op.Message.StartsWith("ORMPC017:", StringComparison.Ordinal) => "ORMPC017",
        Korda.Orm.KordaOrmException semantic => semantic.Code,
        IOException or UnauthorizedAccessException or OperationCanceledException => "ORMPC019",
        _ => "ORMPC025"
    };
    // The result cannot authorize replacements on any failed or cancelled path.
    var diagnostic = new CompilerDiagnostic(code, ProtocolSeverity.Error,
        exit == 130 ? "Compiler invocation cancelled." : "Compiler input, compilation or output verification failed.", null, null, null);
    if (trusted is not null)
    {
        var outcome = exit == 130 ? CompilerOutcome.Cancelled : CompilerOutcome.Failed;
        if (code is "ORMPC006" or "ORMPC007" or "ORMPC023") { outcome = CompilerOutcome.Rejected; exit = 1; }
        try { CompilerProtocol.WriteResult(resultPath, CompilerHost.Empty(trusted, outcome, diagnostics: [diagnostic])); }
        catch (Exception io) when (io is IOException or UnauthorizedAccessException) { return 2; }
    }
    Console.Error.WriteLine(code + ": " + diagnostic.Message);
    return exit;
}
