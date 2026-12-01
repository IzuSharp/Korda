using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// Closed grammar metadata can supply structural literal text without executing application code.
internal sealed record ConnectiveText(string Text, ImmutableArray<MethodBinding> Bindings)
{
    internal static ConnectiveText? Read(Microsoft.CodeAnalysis.IOperation value, KnownMethodMatcher matcher, out string? diagnostic)
    {
        diagnostic = null;
        if (value is IInvocationOperation escaped && matcher.Match(escaped.TargetMethod).Binding is { OperationId: "atom.a06.escape.value" } binding)
        {
            var text = escaped.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value.ConstantValue;
            var escape = escaped.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value.ConstantValue;
            if (!text.HasValue || !escape.HasValue) { diagnostic = "ORMPC004"; return null; }
            if (text.Value is not string input || escape.Value is not char character) { diagnostic = "ORMPC008"; return null; }
            try { return new(Sql.Escape(input, character), [binding]); }
            catch (KordaOrmException) { diagnostic = "ORMPC008"; return null; }
        }
        var getter = value as IPropertyReferenceOperation;
        var call = (getter?.Instance ?? value) as IInvocationOperation;
        if (call is null || call.TargetMethod.ContainingType.ToDisplayString() != "Korda.Orm.OperatorMetadata" ||
            call.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Language" ||
            call.TargetMethod.Name != (getter is null ? "ToSql" : "ToKeyword") ||
            call.TargetMethod.Parameters is not [{ Type: var receiver }] || receiver.ToDisplayString() != "Korda.Orm.ConditionOperator")
            return null;
        var (operation, error) = matcher.Match(call.TargetMethod);
        string expected = getter is null ? "model.a04.operatormetadata.tosql.connective" : "model.a04.operatormetadata.tokeyword.connective";
        if (error is not null || operation?.OperationId != expected || operation.ReplayRecipeId is null)
        {
            diagnostic = error ?? "ORMPC026";
            return null;
        }
        MethodBinding? spelling = null;
        if (getter is not null)
        {
            if (getter.Property.GetMethod is not { } accessor) return null;
            (spelling, error) = matcher.Match(accessor);
            if (error is not null || spelling?.OperationId != "model.a04.keyword.text" || spelling.ReplayRecipeId is null)
            {
                diagnostic = error ?? "ORMPC026";
                return null;
            }
        }
        if (call.Arguments.Single().Value.ConstantValue is not { HasValue: true, Value: int raw })
        {
            diagnostic = "ORMPC004";
            return null;
        }
        var connective = (ConditionOperator)raw;
        if (!Enum.IsDefined(connective))
        {
            diagnostic = "ORMPC008";
            return null;
        }
        return spelling is null ? new(connective.ToSql(), [operation]) : new(connective.ToKeyword().Text, [operation, spelling]);
    }
}
