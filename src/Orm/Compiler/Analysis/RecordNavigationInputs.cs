using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static StructuralInputQuery? NavigationInputs(IInvocationOperation root, IInvocationOperation call, MethodBinding method,
        KnownMethodMatcher matcher, SemanticModel model, out ScalarProblem? problem)
    {
        problem = null;
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        var captures = ImmutableArray.CreateBuilder<RecordNavigationCell>();
        var records = new Dictionary<ILocalSymbol, SqlTableRecord<DynamicRecord>>(SymbolEqualityComparer.Default);
        var locals = ImmutableArray.CreateBuilder<ILocalReferenceOperation>();
        using var relations = new RelationId.AllocationScope();
        try
        {
            bool extension = call.Instance is null;
            var keySource = Strip(extension ? Arg(call, 1) : call.Instance!);
            IInvocationOperation declare;
            if (keySource is ILocalReferenceOperation keyRead && UnchangedLocalInitializer(keyRead) is IInvocationOperation retained)
            {
                declare = retained;
                locals.Add(keyRead);
            }
            else if (keySource is IInvocationOperation inline && inline.Arguments.All(a => Strip(a.Value) is ILocalReferenceOperation))
            {
                declare = inline;
                locals.AddRange(inline.Arguments.Select(a => (ILocalReferenceOperation)Strip(a.Value)));
            }
            else throw new UnprovenOperand();
            var declaration = Bound(declare, "reference.declare");
            var constraint = Declaration(Arg(declare, 0), matcher, bindings) as SqlConstraint ?? throw new UnprovenOperand();
            var key = constraint.RecordReference(Row(Arg(declare, 1)), Row(Arg(declare, 2)));
            bool parents = method.OperationId == "reference.parents";
            var keyColumns = parents ? constraint.Node.SourceFields : constraint.Node.TargetFields;
            bindings.Add(declaration);
            var argument = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var source = Strip(argument.Value);
            var parameterType = argument.Parameter!.Type;
            var elementType = parameterType switch
            {
                IArrayTypeSymbol array => array.ElementType,
                INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T, TypeArguments: [var element] } => element,
                _ => null
            };
            bool single = elementType is null;
            var input = elementType is null ? [Record(source, argument, keyColumns)] : Elements(source, elementType.ToDisplayString())
                .Select(read => Record(read, argument, keyColumns)).ToArray();
            bool sequence = argument.Parameter.Type is not IArrayTypeSymbol && !single;
            DerivedTable<DynamicRecord> relation = (extension, parents, single, sequence) switch
            {
                (true, true, true, _) => input[0].Parent(key), (true, true, false, _) => input.Parents(key),
                (true, false, true, _) => input[0].Children(key), (true, false, false, _) => input.Children(key),
                (false, true, true, _) => key.Parent(input[0]), (false, true, false, true) => key.Parents((IEnumerable<SqlTableRecord<DynamicRecord>>)input),
                (false, true, false, false) => key.Parents(input), (false, false, true, _) => key.Children(input[0]),
                (false, false, false, true) => key.Children((IEnumerable<SqlTableRecord<DynamicRecord>>)input), _ => key.Children(input)
            };
            var recipes = ImmutableArray.CreateBuilder<string>();
            recipes.AddRange(bindings.Select(b => b.ReplayRecipeId ?? throw new UnprovenOperand()));
            var reader = new StructuralSqlOperand(matcher, recipes) { Navigation = (call, relation, method) };
            int navigationRelations = relations.Used;
            if (reader.Read(root, root.Type!) is not Query<object> query || !reader.ReadNavigation ||
                relations.Used != navigationRelations || !ReferenceEquals(query.Captured, ParameterValues.Empty)) throw new UnprovenOperand();
            // The replay closure retains every application local it reads. Opaque runtime
            // operands outside this navigation need their own evaluation group.
            var outside = root.Descendants().Where(o => !call.Syntax.Span.Contains(o.Syntax.Span)).ToArray();
            if (outside.Any(o => o is IParameterReferenceOperation || o is ILocalReferenceOperation local && !local.Local.IsConst &&
                !reader.TableReads.Any(t => t.Syntax.Span == local.Syntax.Span))) throw new UnprovenOperand();
            locals.AddRange(reader.TableReads);
            return new(root, call, method, [.. call.Arguments], slots.ToImmutable(), query, recipes.ToImmutable())
            { RelationCount = relations.Used, SurroundingTables = locals.ToImmutable(), NavigationCells = captures.ToImmutable(),
                ReceiverOperations = reader.ReceiverOperations.ToImmutable() };
        }
        catch (StructuralSqlOperand.Unproved error) { problem = error.Problem; }
        catch (UnprovenOperand) { problem = new(call, "ORMPC004", "Navigation requires a retained completed foreign key, fixed record inputs and a proved physical row projection."); }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { problem = new(call, "ORMPC008", error.Message); }
        return null;

        SqlTableRecord<DynamicRecord> Record(IOperation source, IArgumentOperation argument, ImmutableArray<ColumnNode?> keyColumns)
        {
            if (source is not ILocalReferenceOperation read || UnchangedLocalInitializer(read) is not IInvocationOperation { Instance: { } owner, Arguments.Length: 1 } construct ||
                matcher.Match(construct.TargetMethod).Binding is not { OperationId: "row.record", ReplayRecipeId: "Korda.Orm.SqlTableRow`1.Record" } binding)
                throw new UnprovenOperand();
            locals.Add(read);
            if (records.TryGetValue(read.Local, out var existing)) return existing;
            bindings.Add(binding);
            var table = Row(owner);
            var projected = table.Query().Projection;
            var values = new List<IField>();
            foreach (var column in projected.Shape.Columns)
            {
                var projectedField = projected.Fields[column.Ordinal];
                var physical = SqlSemanticBuilder.Unalias(QueryProjection.Payload(projectedField).Node) as ColumnNode ?? throw new UnprovenOperand();
                if (!keyColumns.Any(key => key?.Relation == physical.Relation && key.Name.Segments.SequenceEqual(physical.Name.Segments)))
                {
                    // Only key cells participate in the ordinary navigation predicate.
                    values.Add(projectedField);
                    continue;
                }
                (ITypeSymbol type, string member) = ColumnType(column.Type);
                int index = slots.Count;
                var node = SqlSemanticBuilder.Parameter(new SlotId(index + 1L), column.Type);
                values.Add((IField)StructuralArrayModel.RecoverField(new SqlFieldOperand(node, ParameterValues.Empty, column.Type), column.Type, source));
                captures.Add(new(read, column.Ordinal, member));
                slots.Add(new(index, argument, column.Type, StructuralInputType.ReceiverType) { ConvertedCarrier = type });
            }
            var result = new SqlTableRecord<DynamicRecord>(table.Relation, new(Sql.Row(projected.Fields), Sql.Row(values.ToArray())));
            records.Add(read.Local, result);
            return result;
        }

        (ITypeSymbol, string) ColumnType(SqlTypeDescriptor type)
        {
            var scalar = type.ClrType == typeof(int) || type.ClrType == typeof(int?) ? SpecialType.System_Int32 :
                type.ClrType == typeof(long) || type.ClrType == typeof(long?) ? SpecialType.System_Int64 :
                type.ClrType == typeof(bool) || type.ClrType == typeof(bool?) ? SpecialType.System_Boolean :
                type.ClrType == typeof(string) ? SpecialType.System_String : throw new UnprovenOperand();
            ITypeSymbol symbol = model.Compilation.GetSpecialType(scalar);
            if (type.Nullability == SqlNullability.Nullable) symbol = scalar == SpecialType.System_String ? symbol.WithNullableAnnotation(NullableAnnotation.Annotated) :
                model.Compilation.GetSpecialType(SpecialType.System_Nullable_T).Construct(symbol);
            var value = ScalarValueType.Find(symbol) ?? throw new UnprovenOperand();
            if (type != value.Descriptor && type != SqlTypes.NullableText.Descriptor) throw new UnprovenOperand();
            return (symbol, type == SqlTypes.NullableText.Descriptor ? nameof(SqlTypes.NullableText) : value.DescriptorMember(type));
        }
        SqlTableRow<DynamicRecord> Row(IOperation input) => Declaration(input, matcher, bindings) as SqlTableRow<DynamicRecord> ?? throw new UnprovenOperand();
        MethodBinding Bound(IInvocationOperation op, string id) => matcher.Match(op.TargetMethod).Binding is { ReplayRecipeId: not null } binding && binding.OperationId == id ? binding : throw new UnprovenOperand();
        static IOperation Arg(IInvocationOperation op, int ordinal) => op.Arguments.Single(a => a.Parameter!.Ordinal == ordinal).Value;
        static IOperation Strip(IOperation op) => op is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true } refCast ? refCast.Operand : op;
    }
}
