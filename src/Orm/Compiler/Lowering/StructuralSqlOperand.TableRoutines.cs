using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadTableRoutine(IOperation input, out object? result)
    {
        result = null;
        if (input is IObjectCreationOperation { Constructor: { } constructor } creation &&
            constructor.ContainingAssembly.Name == "Korda.Orm.Language" && constructor.OriginalDefinition.GetDocumentationCommentId() ==
            "M:Korda.Orm.SqlTableFunctionSignature`1.#ctor(Korda.Orm.SqlName,Korda.Orm.SqlRecordType{`0},System.String,Korda.Orm.RoutineVolatility,Korda.Orm.SqlTypeDescriptor[])")
        {
            var values = new object?[constructor.Parameters.Length];
            foreach (var argument in creation.Arguments)
            {
                var parameter = argument.Parameter!;
                values[parameter.Ordinal] = parameter.Ordinal == 1
                    ? ReadTableRoutineResult(argument.Value) : Read(argument.Value, parameter.Type);
            }
            if (values is not [SqlName name, SqlRecordType<DynamicRecord> row, string capability, RoutineVolatility volatility, SqlTypeDescriptor[] types])
                throw UnknownRoutine(input);
            result = new SqlTableFunctionSignature<DynamicRecord>(name, row, capability, volatility, types);
            return true;
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding ||
            binding.OperationId != "relation.unnest" || binding.AvailabilityId != "relation.unnest.result-function" ||
            binding.ReplayRecipeId != binding.SemanticRecipeId) return false;
        if (binding.ResultRuleId == "relation.result-call" && call.Instance is { } receiver &&
            Read(receiver, receiver.Type!) is SqlTableFunctionSignature<DynamicRecord> signature &&
            call.Arguments is [var arguments] && Read(arguments.Value, arguments.Parameter!.Type) is IField[] fields)
            result = signature.Call(fields);
        else if (binding.ResultRuleId == "relation.result-function" && call.Arguments is [var argument] &&
            Read(argument.Value, argument.Parameter!.Type) is SqlTableFunctionCall<DynamicRecord> routine)
            result = Sql.Unnest(routine);
        else throw UnknownRoutine(call);
        recipes.Add(binding.ReplayRecipeId!);
        IncludesStructuralQuery = true;
        return true;
    }

    private SqlRecordType<DynamicRecord> ReadTableRoutineResult(IOperation source)
    {
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not
            { OperationId: "metadata.dsl.recordtype", ReplayRecipeId: { } recipe }) throw UnknownRoutine(source);
        var fields = new List<IField>();
        foreach (var argument in call.Arguments)
        {
            switch (Read(argument.Value, argument.Parameter!.Type))
            {
                case IField single: fields.Add(single); break;
                case IField[] many: fields.AddRange(many); break;
                default: throw UnknownRoutine(argument.Value);
            }
        }
        recipes.Add(recipe);
        return Sql.RecordType(fields.ToArray());
    }
}
