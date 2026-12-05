using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal static bool IsReturningCommand(IOperation source) =>
        source.Type is INamedTypeSymbol { Name: nameof(ReturningMutation<object>), Arity: 1, ContainingAssembly.Name: "Korda.Orm.Contracts" };

    private bool TryReadReturningModel(IInvocationOperation call, out object? value)
    {
        value = null;
        if (matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "mutation.returning-model" } binding) return false;
        Mutation? staged = null;
        if (call.Instance is IInvocationOperation receiver && call.TargetMethod.ContainingType.Name is nameof(InsertConflictUpdate) or nameof(InsertSetRows))
        {
            var proof = NameInspectionLiteral.ReadClosedMutationCommand(receiver, matcher, out var diagnostic, completeInsertStage: true);
            if (proof is not { Values: null, AssignmentGroups.IsEmpty: true, Mutation: InsertBuilder }) throw new Unproved(receiver, diagnostic, "The INSERT stage must have a closed declaration.");
            recipes.AddRange(proof.Recipes);
            TableReads.AddRange(proof.Reads);
            staged = proof.Mutation;
        }
        bool store = false;
        var args = new object?[call.TargetMethod.Parameters.Length];
        foreach (var argument in call.Arguments)
        {
            var input = argument.Value;
            if (argument.Parameter!.Ordinal == 0 && input is IConversionOperation { IsImplicit: false, OperatorMethod: null, Conversion.IsReference: true,
                Type.Name: nameof(Mutation) } cast && cast.Type!.ContainingAssembly.Name == "Korda.Orm.Contracts")
            {
                // A source-level upcast retains the shared store API for INSERT and UPDATE.
                store = true;
                input = cast.Operand;
            }
            if (argument.Parameter.Ordinal == 0 && TryReadBoundMutation(input, out var command))
            {
                args[0] = command;
                continue;
            }
            if (argument.Parameter.Type is INamedTypeSymbol { Name: nameof(TableIdentity<int>), ContainingAssembly.Name: "Korda.Orm.Language" })
            {
                var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
                var identity = NameInspectionLiteral.ReadTableIdentity(input, matcher, bindings)
                    ?? throw new Unproved(input, "ORMPC004", "The identity must be declared by an unchanged physical table.");
                TableReads.AddRange(input.DescendantsAndSelf().OfType<ILocalReferenceOperation>());
                recipes.AddRange(bindings.Select(entry => entry.ReplayRecipeId!));
                args[argument.Parameter.Ordinal] = identity;
            }
            else args[argument.Parameter.Ordinal] = Read(input, argument.Parameter.Type);
        }
        object? root = staged ?? args.FirstOrDefault();
        if (!binding.ReceiverOperations.IsEmpty)
        {
            var node = root switch { Mutation m => m.Node, ReturningMutation<object> m => m.Node, _ => null };
            var kind = node switch
            {
                InsertNode or UpdateNode when store && binding.ReceiverOperations.Any(route => route.ReceiverKind == "store") => "store",
                InsertNode => "insert", UpdateNode => "update", DeleteNode => "delete",
                MergeNode when binding.ReceiverOperations.Any(route => route.ReceiverKind == "merge") => "merge", _ => null
            };
            if (kind is null) return false;
            RecordReceiverOperation(binding, call, kind);
        }
        value = (call.TargetMethod.Name, staged, args) switch
        {
            (nameof(DmlOperations.Returning), InsertBuilder insert, [Projection<object> p]) => insert.Returning(p),
            (nameof(DmlOperations.Returning), null, [Mutation m, Projection<object> p]) => m.Returning(p),
            (nameof(DmlOperations.Returning), null, [Mutation m, ITableIdentity identity]) =>
                StructuralFieldDispatch.Visit(identity.Field, new ReturningIdentity(m, identity), call),
            (nameof(DmlOperations.Returning), null, [Mutation m]) => Erase(m.Returning()),
            (nameof(DmlOperations.Returning), null, [Mutation m, IEnumerable<IFieldOrAsterisk> fields]) => Erase(m.Returning(fields)),
            (nameof(DmlOperations.ReturningResult), null, [Mutation m, IEnumerable<IFieldOrAsterisk> fields]) => Erase(m.ReturningResult(fields)),
            (nameof(MutationModel.GetMerge), _, [ReturningMutation<object> m]) => m.GetMerge(),
            (nameof(MutationModel.WithMerge), _, [ReturningMutation<object> m, MergeBuilder replacement]) => m.WithMerge(replacement),
            (nameof(MutationModel.GetReturning), _, [ReturningMutation<object> m]) => m.GetReturning(),
            (nameof(MutationModel.WithReturning), _, [ReturningMutation<object> m, Projection<object> p]) => m.WithReturning(p),
            _ => null
        };
        if (value is null) return false;
        recipes.Add(binding.ReplayRecipeId!);
        IncludesStructuralQuery = true;
        return true;
    }

    private bool TryReadBoundMutation(IOperation input, out Mutation? command)
    {
        command = null;
        if (input is IConversionOperation { IsImplicit: true, Conversion.IsReference: true, OperatorMethod: null } conversion)
            input = conversion.Operand;
        if (input is not IInvocationOperation call || windowHandles is not { Count: > 0 } ||
            !call.Descendants().OfType<ILocalReferenceOperation>().Any(read => windowHandles.ContainsKey(read.Local))) return false;
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        command = NameInspectionLiteral.ExplicitMutation(call, windowHandles, matcher, bindings);
        if (command is null) return false;
        recipes.AddRange(bindings.Select(method => method.ReplayRecipeId!));
        TableReads.AddRange(call.Descendants().OfType<ILocalReferenceOperation>().Where(read => !windowHandles.ContainsKey(read.Local)));
        return true;
    }

    private sealed record ReturningIdentity(Mutation Command, ITableIdentity Identity) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Erase(Command.Returning((TableIdentity<T>)Identity));
    }

    private static ReturningMutation<object> Erase<T>(ReturningMutation<T> command) =>
        new(command.Node, command.Captured, command.Projection.WithCarrier<object>());
}
