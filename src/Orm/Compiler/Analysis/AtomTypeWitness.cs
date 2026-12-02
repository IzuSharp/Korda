using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record AtomTypeWitness(SqlTypeDescriptor Descriptor, ImmutableArray<MethodBinding> Bindings);

internal static partial class NameInspectionLiteral
{
    // The caller evaluates the entire field expression. Only its result descriptor is needed to
    // choose a template; any callbacks, parameter snapshots and exceptions stay in their source.
    internal static AtomTypeWitness? ReadAtomWitness(IOperation input, ScalarValueType carrier, KnownMethodMatcher matcher)
    {
        var used = ImmutableArray.CreateBuilder<MethodBinding>();
        using var ids = new RelationId.AllocationScope();
        try
        {
            SqlTypeDescriptor descriptor;
            if (input is IInvocationOperation call && matcher.Match(call.TargetMethod).Binding is
                { OperationId: "atom.a02.value" or "atom.a02.literal", ParameterRoles: [var first, ..] } inner &&
                first.Role is ArgumentRole.RuntimeValue or ArgumentRole.StructuralConstant)
            {
                var argument = call.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 1);
                if (argument is null)
                    descriptor = ScalarValueType.UsesInferredReference(inner, call.TargetMethod) ? carrier.InferredDescriptor : carrier.Descriptor;
                else if (argument.Parameter!.Type.Name == "SqlType")
                    descriptor = ClosedDescriptor(argument.Value, matcher, used);
                else
                    return null;
                used.Add(inner);
            }
            else descriptor = ClosedField(input, matcher, used).TypeDescriptor;
            return descriptor.ClrIdentity == carrier.Descriptor.ClrIdentity && descriptor.Id == carrier.Descriptor.Id
                ? new(descriptor, used.ToImmutable()) : null;
        }
        catch (Exception e) when (e is UnprovenOperand or KordaOrmException or ArgumentException) { return null; }
    }
}
