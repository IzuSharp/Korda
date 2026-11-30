using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class QueryLocator
{
    private static readonly HashSet<string> Names = new(StringComparer.Ordinal)
    {
        "First", "FirstAsync", "FirstOrDefault", "FirstOrDefaultAsync",
        "Single", "SingleAsync", "SingleOrDefault", "SingleOrDefaultAsync",
        "ToList", "ToListAsync", "StreamAsync", "Execute", "ExecuteAsync", "AsCommand",
    };

    private static readonly string[] Containers = [
        "QueryExecutionExtensions", "MutationExecutionExtensions", "ExecutionCommandExtensions",
        "DdlExecutionExtensions", "SqlStatementExecutionExtensions"
    ];

    internal static IEnumerable<IInvocationOperation> Find(SemanticModel model, CancellationToken token)
    {
        var owners = model.Compilation.SourceModule.ReferencedAssemblySymbols
            .Where(a => a.Name == "Korda.Orm.Execution")
            .SelectMany(a => Containers.Select(name => a.GetTypeByMetadataName("Korda.Orm.Execution." + name)))
            .Where(s => s is not null).ToHashSet(SymbolEqualityComparer.Default);

        foreach (var call in model.SyntaxTree.GetRoot(token).DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            token.ThrowIfCancellationRequested();
            var name = call.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Name,
                MemberBindingExpressionSyntax conditional => conditional.Name,
                SimpleNameSyntax simple => simple,
                _ => null,
            };
            if (name is null || !Names.Contains(name.Identifier.ValueText)) continue;
            if (model.GetOperation(call, token) is IInvocationOperation invocation &&
                owners.Contains(KnownMethodMatcher.Definition(invocation.TargetMethod).ContainingType))
                yield return invocation;
        }
    }
}
