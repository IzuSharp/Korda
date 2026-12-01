using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class FixedRowComparison
{
    internal static bool IsOperation(string? id) => id is "row.constructor" or "row.overlaps" or "model.operator-converse" or "row.compare" or "row.null-test" or "row.range" or "row.membership" or "row.components" or "row.record" or "model.n01.record.read-field" or "row.subquery-compare" or "row.quantified" or "comparison.quantified";

    internal static bool PositionalAggregate(IMethodSymbol method) => method.ContainingType.Name == nameof(Sql) &&
        method.Name is nameof(Sql.MultisetAgg) or nameof(Sql.MultisetAggDistinct) &&
        method.Arity is >= 1 and <= 22 && method.Parameters.Length == method.Arity &&
        method.Parameters.All(parameter => parameter.Type is INamedTypeSymbol { Name: "Field", Arity: 1 });

    internal static bool IsComponent(string? id) => id is "row.components" or "model.n01.record.read-field";

    internal static bool IsInstanceRangeEnd(IMethodSymbol method) => !method.IsStatic &&
        method.ContainingType is { Name: "RowBetweenAnd", Arity: 1 } && method.Name == nameof(RowBetweenAnd<object>.And);

    private static bool ScalarCarriers(INamedTypeSymbol row) => row.Name == "RowExpression" && row.Arity > 0 &&
        row.TypeArguments.All(t => t.SpecialType != SpecialType.None && ScalarValueType.Find(t) is not null);

    internal static bool IsRecord(ITypeSymbol type) => type is INamedTypeSymbol
        { Name: "Row", Arity: > 0, ContainingAssembly.Name: "Korda.Orm.Contracts", ContainingNamespace.Name: "Orm" };

    internal static INamedTypeSymbol? SequenceElement(ITypeSymbol type)
    {
        var element = type switch
        {
            IArrayTypeSymbol { Rank: 1, ElementType: INamedTypeSymbol row } => row,
            INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T,
                TypeArguments: [INamedTypeSymbol row] } => row,
            _ => null
        };
        return element;
    }

    internal static INamedTypeSymbol? RecordSequence(ITypeSymbol type) =>
        SequenceElement(type) is { } row && IsRecord(row) ? row : null;

    internal static bool IsVariableRow(ITypeSymbol type) => type is INamedTypeSymbol
        { Name: "RowExpressionN", Arity: 0, ContainingAssembly.Name: "Korda.Orm.Contracts", ContainingNamespace.Name: "Orm" };

    internal static INamedTypeSymbol? SqlRowSequence(ITypeSymbol type) =>
        SequenceElement(type) is { } row && (ScalarCarriers(row) || IsVariableRow(row)) && row.ContainingAssembly.Name == "Korda.Orm.Contracts" ? row : null;

    internal static INamedTypeSymbol? FieldSequence(ITypeSymbol type) => SequenceElement(type) is
        { Name: nameof(IField), ContainingAssembly.Name: "Korda.Orm.Contracts" } field ? field : null;

    internal static bool IsDynamicRecord(ITypeSymbol type) => type is INamedTypeSymbol
        { Name: nameof(DynamicRecord), Arity: 0, ContainingAssembly.Name: "Korda.Orm.Contracts", ContainingNamespace.Name: "Orm" };

    internal static bool DynamicRecordSequence(ITypeSymbol type) => SequenceElement(type) is { } element && IsDynamicRecord(element);

    internal static bool ObjectSequence(ITypeSymbol type) => SequenceElement(type)?.SpecialType == SpecialType.System_Object;

    internal static ImmutableArray<ITypeSymbol>? ObjectCarriers(IOperation input)
    {
        if (SequenceElements(input) is not { } elements) return null;
        var carriers = ImmutableArray.CreateBuilder<ITypeSymbol>(elements.Length);
        foreach (var item in elements)
        {
            IOperation value = item;
            while (value is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Object } box)
                value = box.Operand;
            if (value.Type is not { } type || ScalarValueType.Find(type) is null) return null;
            carriers.Add(type);
        }
        return carriers.MoveToImmutable();
    }

    internal static IOperation UnwrapField(IOperation value)
    {
        while (value is IConversionOperation { OperatorMethod: null } c &&
            (c.Conversion.IsIdentity || c.IsImplicit && c.Conversion.IsReference)) value = c.Operand;
        return value;
    }

    internal static bool FieldAccessor(IMethodSymbol method) => method.Name == "Fields" && RowAccessor(method);

    internal static bool DegreeAccessor(IMethodSymbol method) => method.Name == "Size" &&
        method.ReturnType.SpecialType == SpecialType.System_Int32 && RowAccessor(method);

    private static bool RowAccessor(IMethodSymbol method) =>
        method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Parameters is [var p] &&
        p.Type is INamedTypeSymbol row && (ScalarCarriers(row) || IsVariableRow(row));

    private static bool SupportsVariable(MethodBinding binding, IMethodSymbol method)
    {
        if (method.ContainingType.Name == nameof(Sql))
            return binding.OperationId == "row.constructor" && method.Parameters is [var list] &&
                (method.Name == nameof(Sql.Row) && FieldSequence(list.Type) is not null ||
                 method.Name == nameof(Sql.RowValues) && ObjectSequence(list.Type));
        if (method.ContainingType.Name != nameof(ExtendedRowOperations)) return false;
        if (RowSubqueryKind(method.Parameters[^1].Type) is { } subquery)
            return subquery == "Query" ? binding.OperationId is "row.membership" or "row.subquery-compare" : binding.OperationId == "row.quantified";
        return binding.OperationId switch
        {
            "row.components" => FieldAccessor(method) || DegreeAccessor(method),
            "row.null-test" => method.Parameters.Length == 1 && method.Name is "IsNull" or "IsNotNull",
            "row.membership" => method.Name is "In" or "NotIn" && (method.Parameters.Length == 1 ||
                method.Parameters is [_, var sequence] && (SqlRowSequence(sequence.Type) is not null || DynamicRecordSequence(sequence.Type))),
            "row.compare" => method.Parameters.Length == (method.Name == "Compare" ? 3 : 2) &&
                (IsVariableRow(method.Parameters[^1].Type) || FieldSequence(method.Parameters[^1].Type) is not null || ObjectSequence(method.Parameters[^1].Type) || IsDynamicRecord(method.Parameters[^1].Type)),
            "row.range" => method.Parameters.Length is 2 or 3 && (IsVariableRow(method.Parameters[^1].Type) ||
                FieldSequence(method.Parameters[^1].Type) is not null || ObjectSequence(method.Parameters[^1].Type) || IsDynamicRecord(method.Parameters[^1].Type)),
            _ => false
        };
    }

    internal static ImmutableArray<IOperation>? SequenceElements(IOperation expression)
    {
        while (expression is IConversionOperation { OperatorMethod: null } convert &&
            (convert.Conversion.IsIdentity || convert.Operand.Type is IArrayTypeSymbol array && convert.Type is { } target &&
                SymbolEqualityComparer.Default.Equals(array.ElementType, SequenceElement(target))))
            expression = convert.Operand;
        return expression switch
        {
            IArrayCreationOperation { Initializer: { } list } => list.ElementValues,
            ICollectionExpressionOperation { Type: IArrayTypeSymbol, Elements: var elements }
                when !elements.Any(e => e is ISpreadOperation) => elements,
            _ => null
        };
    }

    internal static int? RecordSequenceLength(IOperation expression) => SequenceElements(expression)?.Length;

    private static bool RecordMatches(ITypeSymbol type, IMethodSymbol method) =>
        type is INamedTypeSymbol record && IsRecord(record) &&
        Enumerable.SequenceEqual<ITypeSymbol>(record.TypeArguments, method.TypeArguments, SymbolEqualityComparer.Default);

    private static bool RecordOperand(IMethodSymbol method) =>
        method.Parameters.Length == (method.Name == nameof(ExtendedRowOperations.Compare) ? 3 : 2) &&
        RecordMatches(method.Parameters[^1].Type, method);

    internal static bool Supports(MethodBinding binding, IMethodSymbol method)
    {
        if (binding.OperationId == "model.operator-converse")
            return method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Name == nameof(ExtendedRowOperations.Converse);
        if (binding.OperationId == "comparison.quantified")
            return method.ContainingType.Name == nameof(Sql) && method.Name is nameof(Sql.Any) or nameof(Sql.All) &&
                method.Parameters is [var argument] && RowSubqueryKind(argument.Type) == "Query";
        if (binding.OperationId == "row.components" && (FieldAccessor(method) || DegreeAccessor(method))) return true;
        if (IsInstanceRangeEnd(method))
            return binding.OperationId == "row.range" && method.Parameters is [var upper] &&
                upper.Type is INamedTypeSymbol endpoint && (ScalarCarriers(endpoint) || IsVariableRow(endpoint)) &&
                SymbolEqualityComparer.Default.Equals(endpoint, method.ContainingType.TypeArguments[0]);
        if (method.Arity == 0 && method.Parameters.Length > 0 && (IsVariableRow(method.ReturnType) ||
            IsVariableRow(method.Parameters[0].Type) || method.Parameters[0].Type is INamedTypeSymbol { Name: "RowBetweenAnd", TypeArguments: [var t] } && IsVariableRow(t)))
            return SupportsVariable(binding, method);
        if (method.Parameters.IsEmpty || method.TypeArguments.IsEmpty ||
            method.TypeArguments.Any(t => t.SpecialType == SpecialType.None || ScalarValueType.Find(t) is null)) return false;
        if (binding.OperationId == "model.n01.record.read-field")
            return method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Parameters is [var source] &&
                source.Type is INamedTypeSymbol { Name: "SqlRowRecord", TypeArguments: [INamedTypeSymbol fields] } &&
                ScalarCarriers(fields) && Enumerable.SequenceEqual<ITypeSymbol>(fields.TypeArguments, method.TypeArguments, SymbolEqualityComparer.Default) &&
                ComponentOrdinal(method) is int ordinal && method.Name == $"Field{ordinal + 1}";
        if (binding.OperationId == "row.constructor" && method.Name == nameof(Sql.RowValues))
            return method.Parameters.Length == method.Arity && method.Parameters.Select(p => p.Type)
                .SequenceEqual(method.TypeArguments, SymbolEqualityComparer.Default);
        if (binding.OperationId == "row.constructor")
            return method.Parameters.Length == method.Arity && method.Parameters.All(p =>
                p.Type is INamedTypeSymbol { MetadataName: "Field`1", ContainingNamespace.Name: "Orm" });
        if (binding.OperationId == "row.range" && method.Name == "And" && method.ContainingType.Name == nameof(ExtendedRowOperations))
            return method.Parameters[0].Type is INamedTypeSymbol { Name: "RowBetweenAnd", TypeArguments: [INamedTypeSymbol value] } &&
                ScalarCarriers(value) && (FieldArguments(method) || RawArguments(method) || RecordOperand(method));
        if (method.Parameters[0].Type is not INamedTypeSymbol { Name: "RowExpression" } row ||
            row.Arity != method.Arity) return false;
        if (binding.OperationId == "row.overlaps")
            return method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Name == nameof(ExtendedRowOperations.Overlaps) &&
                row.Arity == 2 && (method.Parameters.Length == 2 && SymbolEqualityComparer.Default.Equals(row, method.Parameters[1].Type) ||
                    FieldArguments(method) || RawArguments(method));
        if (binding.OperationId == "row.membership" && method.Parameters is [_, var list] && RecordSequence(list.Type) is { } record)
            return method.Name is "In" or "NotIn" && RecordMatches(record, method);
        if (binding.OperationId == "row.membership" && method.Parameters is [_, var operand] && SqlRowSequence(operand.Type) is { } element)
            return method.Name is "In" or "NotIn" && SymbolEqualityComparer.Default.Equals(element, row);
        if (RowSubqueryKind(method.Parameters[^1].Type) is { } subquery)
        {
            if (binding.OperationId == "row.membership")
                return subquery == "Query" && method.Parameters.Length == 2 && method.Name is "In" or "NotIn";
            if (binding.OperationId == "row.subquery-compare" && subquery == "Query" ||
                binding.OperationId == "row.quantified" && subquery == "QuantifiedQuery")
                return method.Name == "Compare" ? method.Parameters.Length == 3 :
                    method.Parameters.Length == 2 && method.Name is "Eq" or "Ne" or "Lt" or "Le" or "Gt" or "Ge" or "IsDistinctFrom" or "IsNotDistinctFrom";
            return false;
        }
        if (binding.OperationId == "row.record")
            return method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Name == "Record" && RecordOperand(method);
        if (binding.OperationId == "row.range" && method.ReturnType is INamedTypeSymbol { Name: "RowBetweenAnd" } &&
            method.ContainingType.Name == nameof(ExtendedRowOperations))
            return method.Name is "Between" or "NotBetween" or "BetweenSymmetric" or "NotBetweenSymmetric" &&
                (method.Parameters.Length == 2 && SymbolEqualityComparer.Default.Equals(row, method.Parameters[1].Type) ||
                 FieldArguments(method) || RawArguments(method) || RecordOperand(method));
        if (binding.OperationId == "row.range" && method.Parameters.Length == 3 &&
            RecordMatches(method.Parameters[1].Type, method) && RecordMatches(method.Parameters[2].Type, method))
            return method.ContainingType.Name == nameof(ExtendedRowOperations) &&
                method.Name is "Between" or "NotBetween" or "BetweenSymmetric" or "NotBetweenSymmetric";
        if (binding.OperationId == "row.compare" && method.Name == nameof(ExtendedRowOperations.Compare))
            return method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Parameters.Length >= 3 &&
                method.Parameters[1].Type is INamedTypeSymbol { Name: nameof(ComparisonKind), TypeKind: TypeKind.Enum } &&
                (method.Parameters.Length == 3 && SymbolEqualityComparer.Default.Equals(row, method.Parameters[2].Type) ||
                 FieldArguments(method) || RawArguments(method) || RecordOperand(method));
        if (binding.OperationId == "row.compare" && RecordOperand(method))
            return method.ContainingType.Name == nameof(RowOperations) && method.Name is "Eq" or "Ne" or "Lt" or "Le" or "Gt" or "Ge" ||
                method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Name is "IsDistinctFrom" or "IsNotDistinctFrom";
        if (binding.OperationId == "row.compare" && (FieldArguments(method) || RawArguments(method)))
            return method.ContainingType.Name == nameof(ExtendedRowOperations) &&
                method.Name is "Eq" or "Ne" or "Lt" or "Le" or "Gt" or "Ge" or "IsDistinctFrom" or "IsNotDistinctFrom";
        if (!method.Parameters.All(p => SymbolEqualityComparer.Default.Equals(row, p.Type))) return false;
        return binding.OperationId switch
        {
            "row.compare" when method.Parameters.Length == 2 => method.ContainingType.Name switch
            {
                nameof(RowOperations) => method.Name is "Eq" or "Ne" or "Lt" or "Le" or "Gt" or "Ge",
                nameof(ExtendedRowOperations) => method.Name is "IsDistinctFrom" or "IsNotDistinctFrom",
                _ => false
            },
            "row.components" => method.Parameters.Length == 1 && method.ContainingType.Name == nameof(ExtendedRowOperations) &&
                ComponentOrdinal(method) is int index && method.Name == $"Field{index + 1}",
            "row.membership" => method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Parameters.Length == 1 &&
                method.Name is "In" or "NotIn",
            "row.null-test" => method.ContainingType.Name == nameof(RowOperations) && method.Parameters.Length == 1 &&
                method.Name is "IsNull" or "IsNotNull",
            "row.range" => method.ContainingType.Name == nameof(ExtendedRowOperations) && method.Parameters.Length == 3 &&
                method.Name is "Between" or "NotBetween" or "BetweenSymmetric" or "NotBetweenSymmetric",
            _ => false
        };
    }

    internal static string? RowSubqueryKind(ITypeSymbol type) => type is INamedTypeSymbol
        { Name: "Query" or "QuantifiedQuery", TypeArguments: [INamedTypeSymbol result] } query &&
        (ScalarValueType.Find(result) is not null || IsRecord(result) && result.Arity >= 1 && result.TypeArguments.All(t => ScalarValueType.Find(t) is not null) ||
         result is { Name: nameof(DynamicRecord), Arity: 0, ContainingAssembly.Name: "Korda.Orm.Contracts" })
        ? query.Name : null;

    private static bool RawArguments(IMethodSymbol method)
    {
        int start = method.Name == nameof(ExtendedRowOperations.Compare) ? 2 : 1;
        return method.Parameters.Length == method.Arity + start && method.Parameters.Skip(start).Select(p => p.Type)
            .SequenceEqual(method.TypeArguments, SymbolEqualityComparer.Default);
    }

    internal static bool FieldArguments(IMethodSymbol method)
    {
        int start = method.Name == nameof(ExtendedRowOperations.Compare) ? 2 : 1;
        if (method.Arity == 0 || method.Parameters.Length != method.Arity + start) return false;
        for (int i = 0; i < method.Arity; i++)
        {
            if (method.Parameters[i + start].Type is not INamedTypeSymbol
                { MetadataName: "Field`1", TypeArguments: [var carrier], ContainingNamespace.Name: "Orm" } ||
                !SymbolEqualityComparer.Default.Equals(carrier, method.TypeArguments[i])) return false;
        }
        return true;
    }

    internal static int? ComponentOrdinal(IMethodSymbol method) => method.OriginalDefinition.ReturnType is
        INamedTypeSymbol { Name: "Field", TypeArguments: [ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method } component] }
        ? component.Ordinal : null;
}

internal sealed partial class ScalarFieldCompiler
{
    private Condition RowComparison(ScalarExpressionPlan expression)
    {
        var name = expression.Invocation.TargetMethod.Name;
        var operands = expression.Operands;
        bool staged = expression.Binding.OperationId == "row.range" && name == "And";
        var lowerStage = staged ? operands[0] : expression;
        var left = Row(lowerStage.Operands[0]);
        var empty = ParameterValues.Empty;
        try
        {
            if (FixedRowComparison.RowSubqueryKind(expression.Invocation.TargetMethod.Parameters[^1].Type) is { } subquery)
            {
                var operand = operands[1];
                var query = Subquery(subquery == "QuantifiedQuery" ? operand.Operands.Single() : operand);
                if (expression.Binding.OperationId == "row.membership")
                    return RowSemantics.In(left, empty, query, name == "NotIn");
                var comparison = RowComparisonKind(expression);
                if (subquery == "Query") return ExtendedRowOperations.RowQuery(left, empty, comparison, query);
                var quantified = operand.Invocation.TargetMethod.Name == nameof(Sql.Any) ? Sql.Any(query) : Sql.All(query);
                return ExtendedRowOperations.Quantified(comparison, left, left.Types, left.ConversionIds, empty, quantified);
            }
            if (expression.Binding.OperationId == "row.membership")
            {
                if (expression.Invocation.TargetMethod.Parameters.Length == 1) return name == "NotIn" ? Sql.True() : Sql.False();
                if (operands.Length == 2 && operands[1].Collector is { } collector)
                {
                    var child = operands[1];
                    var collected = child.RawOperands.Chunk(collector.Selectors.Length).Select(row =>
                    {
                        var types = collector.Selectors.Select(selector => selector.Descriptor).ToImmutableArray();
                        var items = row.Select((slot, column) => (SqlNode)Captured(slot.CaptureOrdinal, types[column])).ToImmutableArray();
                        return (SqlSemanticBuilder.RowValue(items, types, [.. items.Select(SqlSemanticBuilder.EffectiveConversion)]), empty);
                    });
                    return ExtendedRowOperations.RowList(left, empty, collected, name == "NotIn");
                }
                if (FixedRowComparison.SqlRowSequence(expression.Invocation.TargetMethod.Parameters[1].Type) is not null)
                    return ExtendedRowOperations.RowList(left, empty, operands.Skip(1).Select(child => (Row(child), empty)), name == "NotIn");
                var rows = expression.RawOperands.Chunk(left.Types.Length).Select(slots =>
                {
                    var fields = slots.Select((s, i) => (SqlNode)Captured(s.CaptureOrdinal, left.Types[i])).ToImmutableArray();
                    return (SqlSemanticBuilder.RowValue(fields, left.Types, [.. fields.Select(SqlSemanticBuilder.EffectiveConversion)]), empty);
                });
                return ExtendedRowOperations.RowList(left, empty, rows, name == "NotIn");
            }
            if (expression.Binding.OperationId == "row.null-test")
                return RowSemantics.NullTest(left, empty, name == "IsNotNull");
            var right = RightRow(lowerStage, left);
            if (expression.Binding.OperationId == "row.overlaps")
                return ExtendedRowOperations.RowOverlap(left, empty, right, empty);
            if (expression.Binding.OperationId == "row.range")
            {
                string range = lowerStage.Invocation.TargetMethod.Name;
                var upper = staged ? RightRow(expression, left) : RightRow(expression, left, operand: 2);
                return ExtendedRowOperations.RowRange(left, empty, right, empty, upper, empty,
                    range is "BetweenSymmetric" or "NotBetweenSymmetric", range is "NotBetween" or "NotBetweenSymmetric");
            }
            return RowSemantics.Compare(left, empty, RowComparisonKind(expression), right, empty);
        }
        catch (KordaOrmException error) when (error.Code is "KORM-QUERY-002" or "KORM-TYPE-001" or "KORM-TYPE-003" or "KORM-TYPE-004")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    private static ComparisonKind RowComparisonKind(ScalarExpressionPlan expression) =>
        expression.ConstantValue is ComparisonKind token ? token : expression.Invocation.TargetMethod.Name switch
            {
                "Eq" => ComparisonKind.Eq, "Ne" => ComparisonKind.Ne,
                "Lt" => ComparisonKind.Lt, "Le" => ComparisonKind.Le,
                "Gt" => ComparisonKind.Gt, "Ge" => ComparisonKind.Ge,
                "IsDistinctFrom" => ComparisonKind.IsDistinctFrom, "IsNotDistinctFrom" => ComparisonKind.IsNotDistinctFrom,
                _ => throw new InvalidOperationException("Unknown row comparison binding.")
            };

    internal Query<DynamicRecord> Subquery(ScalarExpressionPlan expression)
    {
        try
        {
            if (expression.Binding.OperationId == "model.n01.multisetsource.read-query")
            {
                var original = expression.Operands[0].Operands.Single();
                var bag = SourceBag(original);
                var projection = Sql.Project<DynamicRecord>([.. expression.Operands[1].Operands.Select(Field)]);
                return bag.GetMultisetSource().AsQuery(projection);
            }
            if (QueryOrderProof.Set(expression.Binding.OperationId))
            {
                var left = Subquery(expression.Operands[0]);
                var right = Subquery(expression.Operands[1]);
                return expression.Binding.OperationId switch
                {
                    "set.union" => left.Union(right),
                    "set.unionall" => left.UnionAll(right),
                    "set.intersect" => left.Intersect(right),
                    "set.intersectall" => left.IntersectAll(right),
                    "set.except" => left.Except(right),
                    "set.exceptall" => left.ExceptAll(right),
                    _ => throw new InvalidOperationException("Unknown compound query operation.")
                };
            }
            if (expression.Binding.OperationId == "query.seek" && QueryOrderProof.Cursor(expression.Invocation.TargetMethod))
                return Cursor(expression);
            if (expression.Binding.OperationId == "query.order" && QueryOrderProof.Supported(expression.Invocation.TargetMethod))
            {
                var source = Subquery(expression.Operands[0]);
                bool append = expression.Invocation.TargetMethod.Name == nameof(OrderFields.AddOrderBy);
                if (expression.Invocation.TargetMethod.Parameters.Length == 1) return append ? source.AddOrderBy() : source.OrderBy();
                if (expression.ConstantValue is ImmutableArray<int> positions)
                    return append ? OrderFields.AddOrderBy(source, positions.ToArray()) : OrderFields.OrderBy(source, positions.ToArray());
                SortField[] keys = [.. expression.Operands.Skip(1).Select(SortKey)];
                if (append) return QueryOrderModel.AddOrderBy(source, keys);
                return expression.Invocation.TargetMethod.ContainingType.Name == nameof(QueryOperations) ?
                    QueryOperations.OrderBy(source, keys) : source.WithOrderBy(keys);
            }
            if (expression.Binding.OperationId == "select.where")
                return Subquery(expression.Operands[0]).Where(Predicate(expression.Operands[1]));
            if (expression.Binding.OperationId is "select.projection" or "select.distinct-projection" &&
                expression.Binding.ResultRuleId == "projection.scalar" && expression.Operands is [var field])
            {
                var scalar = Sql.Select(QueryProjection.Create<DynamicRecord>([Field(field)], ordinalAliases: false));
                return expression.Binding.OperationId == "select.distinct-projection" ? scalar.Distinct() : scalar;
            }
            if (expression.Binding.OperationId == "select.projection" && expression.Invocation.TargetMethod.Name == nameof(Sql.SelectDynamic))
                return Sql.SelectDynamic([.. expression.Operands.Select(Field)]);
            if (expression.Binding.OperationId == "select.projection" && expression.Operands is [var shape] &&
                shape.Binding.OperationId == "select.projection-shape")
                return Sql.Select(QueryProjection.Create<DynamicRecord>([.. shape.Operands.Select(Field)], ordinalAliases: false));
            if (expression.Binding.OperationId is not ("select.projection" or "select.distinct-projection") ||
                expression.Binding.ResultRuleId != "projection.row")
                throw new InvalidOperationException("A fixed row subquery requires a proved typed SELECT.");
            var query = Sql.Select(QueryProjection.Create<DynamicRecord>([.. expression.Operands.Select(Field)], ordinalAliases: true));
            return expression.Binding.OperationId == "select.distinct-projection" ? query.Distinct() : query;
        }
        catch (Exception error) when (error is KordaOrmException || error is ArgumentException && error.Data["KordaCode"] is string)
        { throw new ScalarValidationException(expression.Invocation, error); }
    }

    private RowValueNode RightRow(ScalarExpressionPlan expression, RowValueNode left, int operand = 1)
    {
        var method = expression.Invocation.TargetMethod;
        if (expression.RawOperands.IsEmpty)
            return FixedRowComparison.FieldArguments(method) || FixedRowComparison.FieldSequence(method.Parameters[^1].Type) is not null
                ? RowSemantics.Row([.. expression.Operands.Skip(1).Select(Field)]) : Row(expression.Operands[operand]);
        // A direct range has two record arguments. Each group of frozen components forms a distinct SQL row.
        var captures = method.Name is "Between" or "NotBetween" or "BetweenSymmetric" or "NotBetweenSymmetric" &&
            method.Parameters.Length == 3 && (FixedRowComparison.IsRecord(method.Parameters[1].Type) || FixedRowComparison.IsDynamicRecord(method.Parameters[1].Type))
            ? expression.RawOperands.Where(raw => raw.ParameterOrdinal == operand) : expression.RawOperands;
        var items = captures.Select((raw, index) =>
            (SqlNode)Captured(raw.CaptureOrdinal, left.Types[index])).ToImmutableArray();
        return SqlSemanticBuilder.RowValue(items, left.Types, [.. items.Select(SqlSemanticBuilder.EffectiveConversion)]);
    }

    internal RowValueNode Row(ScalarExpressionPlan expression)
    {
        try { return RowSemantics.Row(RowFields(expression)); }
        catch (Exception error) when (error is KordaOrmException { Code: "KORM-TYPE-003" or "KORM-TYPE-004" or "KORM-QUERY-002" } ||
            error is ArgumentException && error.Data["KordaCode"] is string)
        { throw new ScalarValidationException(expression.Invocation, error); }
    }

    private Field<T> Component<T>(ScalarExpressionPlan expression)
    {
        if (OperandRead(expression.Invocation.TargetMethod)) return ReadOperandField<T>(expression);
        var receiver = expression.Operands.Single();
        var fields = RowFields(receiver.Binding.OperationId == "row.record" ? receiver.Operands.Single() : receiver);
        // Construct every component before selecting one, just as the public row constructor does.
        _ = RowSemantics.Row(fields);
        int index = FixedRowComparison.ComponentOrdinal(expression.Invocation.TargetMethod)
            ?? throw new InvalidOperationException("A typed row accessor must return its declared component.");
        return (Field<T>)fields[index];
    }

    private IField[] RowFields(ScalarExpressionPlan expression)
    {
        if (expression.Binding.OperationId != "row.constructor")
            throw new InvalidOperationException("A fixed row requires a proved constructor.");
        if (expression.Operands is [var fields] && FixedRowComparison.FieldAccessor(fields.Invocation.TargetMethod))
            return RowFields(fields.Operands.Single());
        if (expression.RawOperands.IsEmpty) return [.. expression.Operands.Select(Field)];
        try
        {
            return [.. expression.RawOperands.Select(raw =>
                RawRowField(captures[raw.CaptureOrdinal].ValueType.SpecialType, raw.CaptureOrdinal))];
        }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-004")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    private IField RawRowField(SpecialType carrier, int slot, SqlTypeDescriptor? declared = null) => carrier switch
    {
        SpecialType.System_SByte => RawRowField<sbyte>(slot, declared),
        SpecialType.System_Byte => RawRowField<byte>(slot, declared),
        SpecialType.System_Int16 => RawRowField<short>(slot, declared),
        SpecialType.System_UInt16 => RawRowField<ushort>(slot, declared),
        SpecialType.System_UInt32 => RawRowField<uint>(slot, declared),
        SpecialType.System_Int32 => RawRowField<int>(slot, declared),
        SpecialType.System_Int64 => RawRowField<long>(slot, declared),
        SpecialType.System_String => RawRowField<string>(slot, declared),
        SpecialType.System_Boolean => RawRowField<bool>(slot, declared),
        SpecialType.System_Double => RawRowField<double>(slot, declared),
        SpecialType.System_Decimal => RawRowField<decimal>(slot, declared),
        _ => throw new InvalidOperationException("Expected a proved scalar row carrier.")
    };

    private Field<T> RawRowField<T>(int slot, SqlTypeDescriptor? declared)
    {
        // A Roslyn descriptor carries the portable CLR identity without loading its assembly.
        // This compiler path already proved the builtin T and needs a typed semantic field.
        var type = declared is null ? RowValueType<T>.Type() :
            SqlTypes.Define<T>(new(declared.Id, typeof(T), declared.Nullability, declared.Facets));
        return new(type, Captured(slot, type.Descriptor), ParameterValues.Empty);
    }

    internal IField Field(ScalarExpressionPlan child)
    {
        string? alias = null;
        if (child.Binding.OperationId == "metadata.a01.field.as")
        {
            alias = (string)child.ConstantValue!;
            child = child.Operands.Single();
        }
        Field<T> Named<T>(Field<T> field) => alias is null ? field : field.As(alias);
        if (child.Invocation.TargetMethod.ReturnType is not INamedTypeSymbol { TypeArguments: [var carrier] } ||
            ScalarValueType.Find(carrier) is not { } scalar) throw new InvalidOperationException("Expected a known typed row field.");
        return scalar.Member switch
        {
            nameof(SqlTypes.Int8) => Named(Leaf(child, SqlTypes.Int8)),
            nameof(SqlTypes.NullableInt8) => Named(Leaf(child, SqlTypes.NullableInt8)),
            nameof(SqlTypes.UInt8) => Named(Leaf(child, SqlTypes.UInt8)),
            nameof(SqlTypes.NullableUInt8) => Named(Leaf(child, SqlTypes.NullableUInt8)),
            nameof(SqlTypes.Int16) => Named(Leaf(child, SqlTypes.Int16)),
            nameof(SqlTypes.NullableInt16) => Named(Leaf(child, SqlTypes.NullableInt16)),
            nameof(SqlTypes.UInt16) => Named(Leaf(child, SqlTypes.UInt16)),
            nameof(SqlTypes.NullableUInt16) => Named(Leaf(child, SqlTypes.NullableUInt16)),
            nameof(SqlTypes.UInt32) => Named(Leaf(child, SqlTypes.UInt32)),
            nameof(SqlTypes.NullableUInt32) => Named(Leaf(child, SqlTypes.NullableUInt32)),
            nameof(SqlTypes.DecimalInteger) => Named(Leaf(child, SqlTypes.DecimalInteger)),
            nameof(SqlTypes.NullableDecimalInteger) => Named(Leaf(child, SqlTypes.NullableDecimalInteger)),
            nameof(SqlTypes.Int32) => Named(Int32(child)),
            nameof(SqlTypes.Int64) => Named(Int64(child)),
            nameof(SqlTypes.Text) => Named(Text(child)),
            nameof(SqlTypes.Boolean) => Named(Leaf(child, SqlTypes.Boolean)),
            nameof(SqlTypes.Float64) => Named(Leaf(child, SqlTypes.Float64)),
            nameof(SqlTypes.Decimal) => Named(Leaf(child, SqlTypes.Decimal)),
            _ => throw new InvalidOperationException("Unknown scalar row component.")
        };
    }
}
