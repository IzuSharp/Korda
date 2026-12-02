using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object CteMutation(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var method = call.TargetMethod;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        object result;
        if (method.ContainingType.Name == nameof(WithClause))
        {
            if (call.Instance is not { } receiver ||
                Declaration(receiver, matcher, bindings) is not WithClause prefix ||
                Declaration(args[0], matcher, bindings) is not Table target) throw new UnprovenOperand();
            switch (method.Name)
            {
                case nameof(WithClause.InsertInto) when args.Length == 1: result = prefix.InsertInto(target); break;
                case nameof(WithClause.InsertInto): result = prefix.InsertInto(target, Fields(1)).AsInsert(); break;
                case nameof(WithClause.MergeInto) when args.Length == 1: result = prefix.MergeInto(target); break;
                case nameof(WithClause.MergeInto) when args.Length > 1: result = prefix.MergeInto(target, Fields(1)); break;
                case nameof(WithClause.Update): result = prefix.Update(target); break;
                case nameof(WithClause.DeleteFrom): result = prefix.DeleteFrom(target); break;
                default: throw new UnprovenOperand();
            }
        }
        else if (method.ContainingType.Name == nameof(Sql) && method.Name == nameof(Sql.MergeInto) &&
            Declaration(args[0], matcher, bindings) is Table plainTarget)
            result = args.Length == 1 ? Sql.MergeInto(plainTarget) : Sql.MergeInto(plainTarget, Fields(1));
        else if (method.ContainingType.Name == nameof(KeyedMergeOperations) && method.Name == nameof(KeyedMergeOperations.Columns) &&
            Declaration(args[0], matcher, bindings) is MergeTarget command)
            result = command.Columns(Fields(1));
        else if (method.ContainingType.Name == nameof(KeyedMergeOperations) &&
            Declaration(args[0], matcher, bindings) is KeyedMergeColumnsN state)
        {
            result = method.Name switch
            {
                nameof(KeyedMergeOperations.Key) => state.Key(Fields(1)),
                nameof(KeyedMergeOperations.Values) => state.Values(Fields(1)),
                nameof(KeyedMergeOperations.Select) => state.Select(ClosedProjection(args[1], matcher, bindings, allowSourceAlias: true, allowScalarFields: true)),
                _ => throw new UnprovenOperand()
            };
        }
        else if (method.Name == nameof(MutationModel.GetWith) && Declaration(args[0], matcher, bindings) is Mutation mutation)
        {
            string kind = mutation.Node switch
            {
                DeleteNode => "delete",
                InsertNode => "insert",
                MergeNode or KeyedMergeNode => "merge",
                UpdateNode => "update",
                _ => throw new UnprovenOperand()
            };
            var route = binding.ReceiverOperations.SingleOrDefault(entry => entry.ReceiverKind == kind) ?? throw new UnprovenOperand();
            binding = binding with { OperationId = route.OperationId, AvailabilityId = route.AvailabilityId };
            result = (object?)mutation.GetWith() ?? MissingMetadataMember.Value;
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result;

        IField[] Fields(int start)
        {
            var type = method.Parameters[start].Type;
            if (type is IArrayTypeSymbol || type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T })
                return [.. Elements(args[start], "Korda.Orm.IField").Select(v => ClosedField(v, matcher, bindings))];
            return [.. args.Skip(start).Select(v => ClosedField(v, matcher, bindings))];
        }
    }
}
