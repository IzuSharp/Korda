using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private readonly Dictionary<IParameterSymbol, CteReference<object>> recursiveReferences = new(SymbolEqualityComparer.Default);

    private sealed record ReferenceColumn(CteReference<object> Reference, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Reference.Column(Name, type);
    }

    private bool TryReadRecursiveCte(IOperation input, out object? result)
    {
        result = null;
        if (input is IParameterReferenceOperation reference && recursiveReferences.TryGetValue(reference.Parameter, out var declared))
        {
            result = declared;
            return true;
        }
        if (input is not IInvocationOperation call) return false;
        var method = call.TargetMethod;
        if (method.ContainingAssembly.Identity.GetDisplayName() == typeof(CteReference<>).Assembly.FullName &&
            method.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.CteReference`1.Column``1(System.String,Korda.Orm.SqlType{``0})" &&
            call.Instance is { } owner && Read(owner, owner.Type!) is CteReference<object> self)
        {
            var values = new object?[2];
            foreach (var arg in call.Arguments) values[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
            if (values is not [string name, SqlTypeDescriptor type]) return false;
            result = StructuralDocumentConstructor.WithType(type, new ReferenceColumn(self, name), call);
            return true;
        }
        var binding = matcher.Match(method).Binding;
        if (binding is { OperationId: "set.unionall", ReplayRecipeId: "Korda.Orm.QueryOperations.UnionAll" }
            or { OperationId: "set.union", ReplayRecipeId: "Korda.Orm.QueryOperations.Union" })
        {
            var terms = new Query<object>?[2];
            foreach (var arg in call.Arguments) terms[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type) as Query<object>;
            if (terms is not [Query<object> anchor, Query<object> term]) return false;
            result = binding.OperationId == "set.unionall" ? anchor.UnionAll(term) : anchor.Union(term);
        }
        else if (binding is { OperationId: "cte.recursive-definition", ReplayRecipeId: "Korda.Orm.Sql.RecursiveCte" })
        {
            string? name = null;
            ResultShape? columns = null;
            IAnonymousFunctionOperation? builder = null;
            foreach (var arg in call.Arguments)
            {
                switch (arg.Parameter!.Ordinal)
                {
                    case 0: name = Read(arg.Value, arg.Parameter.Type) as string; break;
                    case 1: columns = Read(arg.Value, arg.Parameter.Type) as ResultShape; break;
                    case 2 when arg.Value is IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda }:
                        builder = lambda;
                        break;
                }
            }
            if (builder is null || builder.Symbol.IsAsync || builder.Syntax is not LambdaExpressionSyntax { Body: ExpressionSyntax } ||
                builder.Symbol.Parameters is not [{ RefKind: RefKind.None } parameter] ||
                builder.Body.Operations is not [IReturnOperation { ReturnedValue: { } body }] ||
                body.DescendantsAndSelf().Any(part => part is IInstanceReferenceOperation or ILocalReferenceOperation { Local.IsConst: false }))
                throw new Unproved(call, "ORMPC004", "The recursive term requires a closed expression over its declared self-reference.");
            result = Sql.RecursiveCte<object>(name!, columns!, self =>
            {
                recursiveReferences.Add(parameter, self);
                try
                {
                    return Read(body, builder.Symbol.ReturnType) as Query<object>
                        ?? throw new Unproved(body, "ORMPC004", "The recursive callback must produce a query.");
                }
                finally { recursiveReferences.Remove(parameter); }
            });
        }
        else return false;
        IncludesStructuralQuery = true;
        recipes.Add(binding!.ReplayRecipeId!);
        return true;
    }
}
