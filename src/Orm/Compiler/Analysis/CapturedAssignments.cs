using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed class AssignmentWriteInputs(IInvocationOperation root)
{
    internal IInvocationOperation Root { get; } = root;
    internal List<AssignmentWriteGroup> Groups { get; } = [];
    internal HashSet<IPropertyReferenceOperation> MapSetters { get; } = [];
    internal int SlotCount { get; set; }
}

internal static partial class NameInspectionLiteral
{
    private static object CapturedAssignment(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var proof = matcher.WriteInputs ?? throw new UnprovenOperand();
        if (proof.Root.Syntax.SyntaxTree != call.Syntax.SyntaxTree || !proof.Root.Syntax.Span.Contains(call.Syntax.Span))
            throw new UnprovenOperand();
        var input = call.Arguments.OrderBy(arg => arg.Parameter!.Ordinal).ToArray();
        bool singleAssignment = call.TargetMethod.ContainingType.Name == nameof(Sql);
        var receiver = singleAssignment ? null : Declaration(call.Instance ?? input[0].Value, matcher, bindings);
        var last = input[^1];
        var cells = ImmutableArray.CreateBuilder<AssignmentWriteCell>();
        var fields = new List<Assignment>();
        var columns = new HashSet<(RelationId, string)>();
        if (last.Parameter!.Type is INamedTypeSymbol { Name: "IReadOnlyDictionary" })
        {
            var map = last.Value;
            while (map is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true } cast) map = cast.Operand;
            if (map is not IObjectCreationOperation { Arguments.Length: 0, Initializer: { } init, Type: INamedTypeSymbol concrete } ||
                !SymbolEqualityComparer.Default.Equals(concrete.OriginalDefinition,
                    call.SemanticModel?.Compilation.GetTypeByMetadataName("System.Collections.Generic.Dictionary`2")))
                throw new UnprovenOperand();
            foreach (var entry in init.Initializers)
            {
                switch (entry)
                {
                    case IInvocationOperation { TargetMethod.Name: "Add", Arguments: [var key, var value] }:
                        Add(key.Value, value.Value, boxed: true);
                        break;
                    case ISimpleAssignmentOperation { Target: IPropertyReferenceOperation { Property.IsIndexer: true, Arguments: [var index] } target } set:
                        proof.MapSetters.Add(target);
                        Add(index.Value, set.Value, boxed: true);
                        break;
                    default: throw new UnprovenOperand();
                }
            }
        }
        else Add(input[^2].Value, last.Value, boxed: false);
        if (fields.Count == 0) throw new UnprovenOperand();
        if (cells.Count != 0)
        {
            proof.Groups.Add(new(call, binding, cells.ToImmutable()));
            proof.SlotCount += cells.Count;
        }
        bindings.Add(binding);
        var assignments = fields.ToArray();
        if (singleAssignment) return assignments.Single();
        var record = new InsertRecord(assignments);
        return receiver switch
        {
            InsertBuilder insert => insert.Set(record),
            InsertSetRows set => set.Set(record),
            InsertConflictUpdate update => update.Set(record),
            InsertConflictOptions options => options.SetRecordForUpdate(record),
            UpdateBuilder update => update.Set(assignments),
            MergeAssignmentStep step => step.Set(assignments),
            MergeAssigned merge => merge.Set(assignments),
            _ => throw new UnprovenOperand()
        };

        void Add(IOperation key, IOperation value, bool boxed)
        {
            var field = ClosedField(key, matcher, bindings);
            var column = DmlValidator.Column(field, "Set");
            // Duplicate dictionary keys can invoke Add's exception or the indexer's overwrite semantics.
            if (!columns.Add((column.Relation, column.Name.Segments[0]))) throw new UnprovenOperand();
            if (boxed)
            {
                while (value is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Object } box)
                    value = box.Operand;
                if (value.Type is INamedTypeSymbol { Name: "Field" })
                {
                    fields.Add(Sql.AssignField(field, ClosedField(value, matcher, bindings)));
                    return;
                }
            }
            var carrier = boxed ? value.Type : last.Parameter.Type;
            // A boxed T is the same runtime input as a non-null Nullable<T> for a nullable column.
            if (boxed && carrier is { IsValueType: true } && call.SemanticModel is { } model &&
                Nullable.GetUnderlyingType(field.TypeDescriptor.ClrType) is { } underlying &&
                ScalarValueType.Find(carrier)?.Descriptor.ClrType == underlying)
                carrier = model.Compilation.GetSpecialType(SpecialType.System_Nullable_T).Construct(carrier);
            var scalar = carrier is null ? null : ScalarValueType.Find(carrier);
            if (scalar is null || (scalar.Descriptor != field.TypeDescriptor && scalar.InferredDescriptor != field.TypeDescriptor) ||
                value.Syntax is not ExpressionSyntax) throw new UnprovenOperand();
            var slot = new SlotId(proof.SlotCount + cells.Count + 1L);
            var parameter = QueryProjection.Payload(field).WithExpression(SqlSemanticBuilder.Parameter(slot, field.TypeDescriptor), ParameterValues.Empty);
            fields.Add(Sql.AssignField(field, parameter));
            // The snapshot uses the column descriptor's nullable reference carrier even when a map supplies a non-null literal.
            var snapshotType = carrier!.IsReferenceType && field.TypeDescriptor.Nullability == SqlNullability.Nullable
                ? carrier.WithNullableAnnotation(NullableAnnotation.Annotated) : carrier;
            cells.Add(new(value, snapshotType, field.TypeDescriptor, last.Parameter.Ordinal));
        }
    }
}
