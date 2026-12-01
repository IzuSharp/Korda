using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object TableOptions(IOperation operation, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        object result;
        if (operation is IPropertyReferenceOperation { Instance: { } receiver } property &&
            Declaration(receiver, matcher, bindings) is SqlTableOptions options)
            result = property.Property.Name switch
            {
                nameof(SqlTableOptions.OnCommit) => (object?)options.OnCommit ?? MissingMetadataMember.Value,
                nameof(SqlTableOptions.Select) => (object?)options.Select ?? MissingMetadataMember.Value,
                nameof(SqlTableOptions.Source) => (object?)options.Source ?? MissingMetadataMember.Value,
                nameof(SqlTableOptions.Type) => options.Type,
                _ => throw new UnprovenOperand()
            };
        else if (operation is IInvocationOperation call)
        {
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            if (call.Instance is { } owner)
            {
                if (call.TargetMethod.TypeArguments is not [{ SpecialType: SpecialType.System_Int32 }] ||
                    Declaration(owner, matcher, bindings) is not SqlTableOptions table) throw new UnprovenOperand();
                result = (object?)table.GetSelect<int>() ?? MissingMetadataMember.Value;
            }
            else result = call.TargetMethod.Name switch
            {
                nameof(SqlTableOptions.Of) when args[0].ConstantValue is { HasValue: true, Value: int kind } => SqlTableOptions.Of((SqlTableType)kind),
                nameof(SqlTableOptions.Table) => SqlTableOptions.Table(),
                nameof(SqlTableOptions.Expression) => SqlTableOptions.Expression(),
                nameof(SqlTableOptions.TemporaryTable) => args.Length == 0 ? SqlTableOptions.TemporaryTable() : SqlTableOptions.TemporaryTable(Action(args[0])),
                nameof(SqlTableOptions.GlobalTemporaryTable) => args.Length == 0 ? SqlTableOptions.GlobalTemporaryTable() : SqlTableOptions.GlobalTemporaryTable(Action(args[0])),
                nameof(SqlTableOptions.LocalTemporaryTable) => SqlTableOptions.LocalTemporaryTable(),
                nameof(SqlTableOptions.Function) => args.Length == 0 ? SqlTableOptions.Function() : SqlTableOptions.Function(OptionalText(args[0])),
                nameof(SqlTableOptions.View) => View(false),
                nameof(SqlTableOptions.MaterializedView) => View(true),
                _ => throw new UnprovenOperand()
            };

            SqlTableOptions View(bool materialized)
            {
                if (args.Length == 0) return materialized ? SqlTableOptions.MaterializedView() : SqlTableOptions.View();
                if (args.Length == 1) return materialized ? SqlTableOptions.MaterializedView(OptionalText(args[0])) : SqlTableOptions.View(OptionalText(args[0]));
                if (args[0] is not IInvocationOperation select || matcher.Match(select.TargetMethod).Binding is not { OperationId: "select.projection" } selectBinding ||
                    select.Arguments is not [var input]) throw new UnprovenOperand();
                var query = Sql.Select(ClosedIntegerField(input.Value, matcher, bindings, allowAlias: true));
                bindings.Add(selectBinding);
                if (call.TargetMethod.Parameters[1].Type.SpecialType == SpecialType.System_String)
                    return materialized ? SqlTableOptions.MaterializedView(query, Text(args[1])) : SqlTableOptions.View(query, Text(args[1]));
                string constant = ConstantSelector(args[1]);
                return materialized ? SqlTableOptions.MaterializedView(query, _ => constant) : SqlTableOptions.View(query, _ => constant);
            }
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result;

        static string? OptionalText(IOperation value) => value.ConstantValue is { HasValue: true, Value: null } ? null : Text(value);
        static SqlTableCommitAction? Action(IOperation value)
        {
            if (value is IConversionOperation { OperatorMethod: null, Operand: var input }) value = input;
            return value.ConstantValue switch
            {
                { HasValue: true, Value: null } => null,
                { HasValue: true, Value: int raw } => (SqlTableCommitAction)raw,
                _ => throw new UnprovenOperand()
            };
        }
    }

    private static string ConstantSelector(IOperation value) =>
        value is IDelegateCreationOperation { Target: IAnonymousFunctionOperation {
            Body.Operations: [IReturnOperation { ReturnedValue: ILiteralOperation { ConstantValue: { HasValue: true, Value: string text } } }] } }
            ? text : throw new UnprovenOperand();
}
