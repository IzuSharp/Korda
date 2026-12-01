using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object AssignmentStage(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var method = call.TargetMethod;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var receiver = Declaration(call.Instance ?? args[0], matcher, bindings);
        if (call.Instance is null) args = args[1..];
        var name = method.Name;
        var target = receiver is InsertBuilder fresh && name is nameof(DmlOperations.NewRecord) or nameof(DmlOperations.Set) or
            nameof(DmlOperations.AddRecord) or nameof(DmlOperations.SetReference) or nameof(DmlOperations.SetNull)
            ? fresh.NewRecord() : receiver;

        object result = target switch
        {
            InsertSetRows set => name switch
            {
                nameof(InsertSetRows.NewRecord) => set.NewRecord(),
                nameof(InsertSetRows.AsInsert) => set.AsInsert(),
                nameof(InsertSetRows.AddRecord) => set.AddRecord(Record(args[0])),
                nameof(InsertSetRows.OnConflict) => set.OnConflict(Fields(args[0])),
                nameof(InsertSetRows.OnAnyUniqueKey) => set.OnAnyUniqueKey(),
                nameof(InsertSetRows.Set) when args.Length == 1 && args[0].Type?.Name == nameof(InsertRecord) => set.Set(Record(args[0])),
                nameof(InsertSetRows.Set) when args.Length == 1 => set.Set(Records(args[0])),
                nameof(InsertSetRows.Set) or nameof(DmlOperations.SetReference) or nameof(DmlOperations.SetNull) => set.Set(Touched()),
                _ => throw new UnprovenOperand()
            },
            InsertBuilder insert => name switch
            {
                nameof(DmlOperations.OnConflictDoNothing) => insert.OnConflictDoNothing(),
                nameof(DmlOperations.OnDuplicateKeyIgnore) => insert.OnDuplicateKeyIgnore(),
                nameof(DmlOperations.OnDuplicateKeyUpdate) => insert.OnDuplicateKeyUpdate(),
                nameof(DmlOperations.OnConflictUniqueConstraint) => insert.OnConflictUniqueConstraint(Unique(args[0])),
                nameof(DmlOperations.SetSelect) => insert.SetSelect(Fields(args[0]), ClosedProjection(args[1], matcher, bindings, allowScalarFields: true)),
                _ => throw new UnprovenOperand()
            },
            ConflictBuilder conflict when name == nameof(DmlOperations.BeginUpdate) => conflict.BeginUpdate(),
            InsertConflictUpdate update => name switch
            {
                nameof(InsertConflictUpdate.AsInsert) => update.AsInsert(),
                nameof(InsertConflictUpdate.Where) => update.Where(ClosedCondition(args[0], matcher, bindings)),
                nameof(InsertConflictUpdate.SetAllToExcluded) => update.SetAllToExcluded(),
                nameof(InsertConflictUpdate.SetNonConflictingKeyToExcluded) => update.SetNonConflictingKeyToExcluded(),
                nameof(InsertConflictUpdate.SetNonKeyToExcluded) => update.SetNonKeyToExcluded(),
                nameof(InsertConflictUpdate.SetNonPrimaryKeyToExcluded) => update.SetNonPrimaryKeyToExcluded(),
                nameof(InsertConflictUpdate.Set) when args.Length == 1 && args[0].Type?.Name == nameof(InsertRecord) => update.Set(Record(args[0])),
                nameof(InsertConflictUpdate.Set) or nameof(DmlOperations.SetReference) or nameof(DmlOperations.SetNull) => update.Set(Touched()),
                _ => throw new UnprovenOperand()
            },
            InsertConflictOptions options when name == nameof(InsertConflictOptions.AddValueForUpdate) => options.SetRecordForUpdate(Touched()),
            InsertConflictOptions options when name == nameof(InsertConflictOptions.SetRecordForUpdate) => options.SetRecordForUpdate(Record(args[0])),
            MergeAssignmentStep step => step.Set(Touched().Cells.ToArray()),
            MergeAssigned assigned => assigned.Set(Touched().Cells.ToArray()),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return result;

        IField[] Fields(IOperation source) => [.. Elements(source, "Korda.Orm.IField").Select(v => ClosedField(v, matcher, bindings))];
        InsertUniqueConstraint Unique(IOperation source)
        {
            if (source is not IObjectCreationOperation { Constructor.ContainingType: { Name: nameof(InsertUniqueConstraint), ContainingAssembly.Name: "Korda.Orm.Language" },
                Arguments.Length: 2, Initializer: null } creation) throw new UnprovenOperand();
            var parts = creation.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            return new(Declaration(parts[0].Value, matcher, bindings) as Table ?? throw new UnprovenOperand(),
                Name(parts[1].Value, matcher, bindings) ?? throw new UnprovenOperand());
        }
        InsertRecord[] Records(IOperation source) => [.. Elements(source, "Korda.Orm.InsertRecord").Select(Record)];
        InsertRecord Record(IOperation source)
        {
            if (source is not IObjectCreationOperation { Constructor.ContainingType: { Name: nameof(InsertRecord), ContainingAssembly.Name: "Korda.Orm.Language" },
                Initializer: null, Arguments: [var cells] }) throw new UnprovenOperand();
            return new([.. Elements(cells.Value, "Korda.Orm.Assignment").Select(v => Declaration(v, matcher, bindings) as Assignment ?? throw new UnprovenOperand())]);
        }

        InsertRecord Touched()
        {
            var column = ClosedField(args[0], matcher, bindings);
            if (name == nameof(DmlOperations.SetNull)) return new(MutationAssignments.Null(column));
            if (args[1].Type is INamedTypeSymbol { Name: "Query", TypeArguments: [var carrier] })
            {
                var query = ClosedProjection(args[1], matcher, bindings, allowScalarFields: true);
                Query<T> Typed<T>() => new(new(query.Projection.Shape, query.Projection.Fields), query.Node, query.Captured);
                IField scalar = carrier switch
                {
                    { SpecialType: SpecialType.System_Int32 } => Sql.Scalar(Typed<int>()),
                    { SpecialType: SpecialType.System_Int64 } => Sql.Scalar(Typed<long>()),
                    { SpecialType: SpecialType.System_Boolean } => Sql.Scalar(Typed<bool>()),
                    { SpecialType: SpecialType.System_String } => Sql.ScalarReference(Typed<string>()),
                    INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var inner] } => inner.SpecialType switch
                    {
                        SpecialType.System_Int32 => Sql.Scalar(Typed<int?>()),
                        SpecialType.System_Int64 => Sql.Scalar(Typed<long?>()),
                        SpecialType.System_Boolean => Sql.Scalar(Typed<bool?>()),
                        _ => throw new UnprovenOperand()
                    },
                    _ => throw new UnprovenOperand()
                };
                return new(Sql.AssignField(column, scalar));
            }
            return new(Sql.AssignField(column, ClosedField(args[1], matcher, bindings)));
        }
    }
}
