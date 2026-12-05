using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// Candidate-name filtering followed by inspection of the actual bound invocation follows EF Core
// QueryLocator (9e685c7a52d1a344d133a3d370e458db97417b3f). The terminal inventory is Korda-owned.
internal static class QueryLocator
{
    private static readonly HashSet<string> Names = new(StringComparer.Ordinal)
    {
        "First", "FirstAsync", "FirstOrDefault", "FirstOrDefaultAsync",
        "Single", "SingleAsync", "SingleOrDefault", "SingleOrDefaultAsync",
        "ToList", "ToListAsync", "StreamAsync", "Execute", "ExecuteAsync", "AsCommand", "Render", "Bind", "RenderAndBind",
    };

    private static readonly Dictionary<string, string[]> Containers = new(StringComparer.Ordinal)
    {
        ["Korda.Orm.Execution"] = [
            "Korda.Orm.Execution.QueryExecutionExtensions", "Korda.Orm.Execution.MutationExecutionExtensions",
            "Korda.Orm.Execution.ExecutionCommandExtensions", "Korda.Orm.Execution.DdlExecutionExtensions",
            "Korda.Orm.Execution.SqlStatementExecutionExtensions"
        ],
        ["Korda.Orm.Rendering"] = ["Korda.Orm.SqlRenderer", "Korda.Orm.TemplateBindingExtensions"],
        ["Korda.Orm.Contracts"] = ["Korda.Orm.RenderedMutationTemplate"],
    };

    internal static IEnumerable<IInvocationOperation> Find(SemanticModel model, CancellationToken token)
    {
        var owners = model.Compilation.SourceModule.ReferencedAssemblySymbols
            .Where(a => Containers.ContainsKey(a.Name))
            .SelectMany(a => Containers[a.Name].Select(a.GetTypeByMetadataName))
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
            if (model.GetOperation(call, token) is not IInvocationOperation invocation) continue;
            var method = KnownMethodMatcher.Definition(invocation.TargetMethod);
            if (!owners.Contains(method.ContainingType)) continue;
            // AsCommand constructs an entry; dispatch of that already-bound entry belongs to C09.
            if (method is { ContainingType.Name: "ExecutionCommandExtensions", Name: "Execute" or "ExecuteAsync" })
                continue;
            yield return invocation;
        }
    }
}
