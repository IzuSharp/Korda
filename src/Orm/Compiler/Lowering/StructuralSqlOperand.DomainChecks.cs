using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadDomainChecks(IOperation input, out object? value)
    {
        value = null;
        if (input is IInvocationOperation { TargetMethod.TypeArguments: [var carrier] } factory &&
            matcher.Match(factory.TargetMethod).Binding is { ReplayRecipeId: "Korda.Orm.Sql.Domain", OperationId: "metadata.dsl.domain" } start)
        {
            var arguments = new object?[factory.Arguments.Length];
            foreach (var argument in factory.Arguments) arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            var name = arguments[0] switch { string text => Sql.Name(text), SqlName qualified => qualified, _ => null };
            var type = arguments.Length == 2 ? arguments[1] as SqlTypeDescriptor : ScalarValueType.Find(carrier)?.InferredDescriptor;
            if (name is null || type is null) throw new Unproved(input, "ORMPC004", "The domain requires its declared SQL name and descriptor.");
            value = new SqlDomain(name, type, []);
            recipes.Add(start.ReplayRecipeId);
            return true;
        }
        if (input is IInvocationOperation { Instance: { } owner, Arguments: [var checks] } replacement &&
            matcher.Match(replacement.TargetMethod).Binding is { ResultRuleId: "domain.closed-checks" } binding)
        {
            if (Read(owner, owner.Type!) is not SqlDomain source || Read(checks.Value, checks.Parameter!.Type) is not SqlConstraint[] constraints)
                throw new Unproved(input, "ORMPC004", "A typed domain needs a frozen ordered list of declared checks.");
            value = new SqlDomain(source.Name, source.BaseType, constraints);
            RecordReceiverOperation(binding, input, DomainCheckUse(input));
            recipes.Add(binding.ReplayRecipeId!);
            return true;
        }
        var (method, receiver) = input switch
        {
            IInvocationOperation { Arguments.Length: 0 } call => (call.TargetMethod, call.Instance),
            IPropertyReferenceOperation property => (property.Property.GetMethod, property.Instance),
            _ => (null, null)
        };
        if (method is null || receiver?.Type is not INamedTypeSymbol { OriginalDefinition.Name: "SqlDomain" } domainType ||
            domainType.ContainingAssembly.Identity.GetDisplayName() != typeof(SqlDomain).Assembly.FullName ||
            matcher.Match(method).Binding is not { ReplayRecipeId: "Korda.Orm.SqlDomain.GetChecks" or "Korda.Orm.SqlDomain.get_BaseType" or
                "Korda.Orm.SqlNamedDeclaration.get_Name" or "Korda.Orm.SqlNamedDeclaration.GetName" or "Korda.Orm.SqlNamedDeclaration.GetQualifiedName" } member)
            return false;
        if (Read(receiver, domainType) is not SqlDomain domain)
            throw new Unproved(input, "ORMPC004", "The domain metadata requires a structural domain declaration.");
        value = method.Name switch { "GetChecks" => domain.GetChecks(), "get_BaseType" => domain.BaseType,
            "GetName" => domain.GetName(), _ => domain.Name };
        recipes.Add(member.ReplayRecipeId);
        return true;
    }

    private string DomainCheckUse(IOperation source)
    {
        for (var use = source.Parent; use is not null; use = use.Parent)
        {
            if (use is IConversionOperation { OperatorMethod: null } or IArgumentOperation) continue;
            if (use is IInvocationOperation consumer)
            {
                var parent = matcher.Match(consumer.TargetMethod).Binding;
                if (parent?.ReplayRecipeId == "Korda.Orm.SqlDomain.GetChecks" || parent?.ResultRuleId == "domain.closed-checks") continue;
                if (parent?.OperationId?.StartsWith("d03.", StringComparison.Ordinal) == true) return "ddl";
            }
            break;
        }
        return "metadata";
    }
}
