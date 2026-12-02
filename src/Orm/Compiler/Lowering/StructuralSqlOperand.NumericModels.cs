using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadNumericModel(IOperation source, out object? result)
    {
        result = null;
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding ||
            binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != "Korda.Orm." + call.TargetMethod.ContainingType.Name + "." + call.TargetMethod.Name)
            return false;
        bool modulo = binding.OperationId == "arithmetic.modulo" && call.TargetMethod.ContainingType.Name == nameof(NumericFields) &&
            call.TargetMethod.Parameters.All(p => p.Type is INamedTypeSymbol { Name: "Field", Arity: 1 });
        if (!modulo && binding.ResultRuleId is not ("numeric.closed-model" or "numeric.cubrid-column") && binding.ReplayRecipeId != "Korda.Orm.SqlFieldOperand.From") return false;
        var args = new object?[call.TargetMethod.Parameters.Length];
        foreach (var arg in call.Arguments) args[arg.Parameter!.Ordinal] = ReadOperatorOperand(arg.Value, arg.Parameter.Type);
        if (modulo && args is [IField first, IField second] && call.Type is INamedTypeSymbol { TypeArguments: [var carrier] } &&
            ScalarValueType.Find(carrier) is { } scalar)
        {
            var left = SqlFieldOperand.From(first);
            var right = SqlFieldOperand.From(second);
            var node = SqlSemanticBuilder.PromotedArithmetic(ArithmeticKind.Modulo, left.Node, left.Type, right.Node, right.Type, scalar.Descriptor);
            result = StructuralArrayModel.RecoverField(new(node, ParameterValues.MergeCaptured(left.Captured, right.Captured), scalar.Descriptor), scalar.Descriptor, call);
        }
        else
            result = (binding.ReplayRecipeId, args) switch
            {
                ("Korda.Orm.SqlFieldOperand.From", [IField field]) => SqlFieldOperand.From(field),
                ("Korda.Orm.Sql.CubridIncr", [Field<int> field]) => Sql.CubridIncr(field),
                ("Korda.Orm.Sql.CubridDecr", [Field<int> field]) => Sql.CubridDecr(field),
                ("Korda.Orm.Sql.CubridIncrNullable", [Field<int?> field]) => Sql.CubridIncrNullable(field),
                ("Korda.Orm.Sql.CubridDecrNullable", [Field<int?> field]) => Sql.CubridDecrNullable(field),
                (_, [IField original, ..]) => StructuralFieldDispatch.Visit(original, new NumericModelOperation(call.TargetMethod.Name, args, call), call),
                _ => throw UnknownCollection(call)
            };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private sealed record NumericModelOperation(string Method, object?[] Arguments, IOperation At) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> field) => Method switch
        {
            nameof(Sql.UnaryPlus) => Sql.UnaryPlus(field),
            nameof(ScalarModelOperations.GetModDividend) => field.GetModDividend(),
            nameof(ScalarModelOperations.GetModDivisor) => field.GetModDivisor(),
            nameof(ScalarModelOperations.WithModDividend) or nameof(ScalarModelOperations.WithModDivisor) =>
                StructuralFieldDispatch.Visit(Arguments[1], new ReplaceModulo<T>(Method, field), At),
            _ => throw UnknownCollection(At)
        };
    }

    private sealed record ReplaceModulo<T>(string Method, Field<T> Original) : IStructuralFieldOperation
    {
        public object Run<TValue>(Field<TValue> replacement) => Method == nameof(ScalarModelOperations.WithModDividend)
            ? Original.WithModDividend(replacement) : Original.WithModDivisor(replacement);
    }
}
