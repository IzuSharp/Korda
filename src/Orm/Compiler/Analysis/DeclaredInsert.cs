using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static InsertBuilder DeclaredInsert(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var method = call.TargetMethod;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var receiver = Declaration(call.Instance ?? args[0], matcher, bindings);
        int start = call.Instance is null ? 1 : 0;
        var operands = args[start..];
        InsertBuilder result;
        if (receiver is Table table && method.Name == nameof(Sql.InsertInto))
        {
            if (method.Parameters[1].Type.Name == "RowExpression")
                result = Sql.InsertInto(table).Columns(RowFields(operands[0])).AsInsert();
            else if (method.Parameters[1].Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T })
                result = Sql.InsertInto(table).Columns(Fields()).AsInsert();
            else
                result = Sql.InsertInto(table, Fields());
        }
        else if (receiver is InsertBuilder insert)
        {
            result = method.Name switch
            {
                nameof(DmlOperations.Columns) => insert.Columns(Fields()).AsInsert(),
                nameof(DmlOperations.Values) when method.Parameters[start].Type.Name.StartsWith("RowExpression", StringComparison.Ordinal) =>
                    insert.Values(RowFields(operands[0])),
                nameof(DmlOperations.Values) => insert.Values(Fields()),
                nameof(InsertRowsN.ValuesOfRows) => AppendRows(insert, operands[0]),
                nameof(InsertRowsN.Select) or nameof(DmlOperations.FromSelect) =>
                    insert.FromSelect(ClosedProjection(operands[0], matcher, bindings, allowSourceAlias: true, allowScalarFields: true)),
                nameof(DmlOperations.DefaultValues) => insert.DefaultValues(),
                nameof(InsertRowsN.AsInsert) => insert,
                _ => throw new UnprovenOperand()
            };
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result;

        IField[] Fields()
        {
            var first = method.Parameters[start].Type;
            if (first is IArrayTypeSymbol || first is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T })
                return [.. Elements(operands[0], "Korda.Orm.IField").Select(v => ClosedField(v, matcher, bindings))];
            return [.. operands.Select(v => ClosedField(v, matcher, bindings))];
        }

        IField[] RowFields(IOperation operand)
        {
            if (operand is not IInvocationOperation row || row.TargetMethod.ContainingType.Name != nameof(Sql) ||
                row.TargetMethod.Name != nameof(Sql.Row) || matcher.Match(row.TargetMethod).Binding is not { } constructor)
                throw new UnprovenOperand();
            var values = row.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            var items = row.TargetMethod.Parameters[0].Type.Name == "Field"
                ? [.. values.Select(v => ClosedField(v, matcher, bindings))]
                : Elements(values[0], "Korda.Orm.IField").Select(v => ClosedField(v, matcher, bindings)).ToArray();
            // The shared row constructor checks its signature and forbids an empty or excessive degree.
            var model = Sql.Row(items);
            bindings.Add(constructor);
            return [.. model.Fields];
        }

        InsertBuilder AppendRows(InsertBuilder original, IOperation operand)
        {
            var carrier = method.Parameters[start].Type;
            var element = carrier is IArrayTypeSymbol array ? array.ElementType : ((INamedTypeSymbol)carrier).TypeArguments[0];
            foreach (var row in Elements(operand, element.ToDisplayString()))
                original = original.Values(RowFields(row));
            return original;
        }
    }
}
