using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadSchemaField(IInvocationOperation call, MethodBinding binding, out object? value)
    {
        value = null;
        if (binding.SemanticRecipeId != binding.ReplayRecipeId || binding.ReplayRecipeId != "Korda.Orm." +
            call.TargetMethod.ContainingType.Name + "." + call.TargetMethod.Name) return false;
        var method = call.TargetMethod;
        var args = new object?[method.Parameters.Length];
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IReadOnlyList_T,
                TypeArguments: [var element] })
            {
                var sequence = argument.Value is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion ? conversion.Operand : argument.Value;
                args[parameter.Ordinal] = ReadArray(sequence, element, enumerable: false);
            }
            else args[parameter.Ordinal] = Read(argument.Value, parameter.Type);
        }

        if (binding.OperationId == "query.asterisk" && args is [Asterisk star])
        {
            var query = Sql.Select(star);
            value = new Query<object>(new(query.Projection.Shape, query.Projection.Fields), query.Node, query.Captured);
        }
        else if (method.ContainingType.Name == nameof(Sql) && method.Name == nameof(Sql.Field))
        {
            if (args is [IField needle, IField[] fields])
                value = StructuralFieldDispatch.Visit(needle, new FindFieldPosition(fields, call), call);
            else if (args is [IField single])
                value = StructuralFieldDispatch.Visit(single, new IdentityField(), call);
            else if (args is [SqlName identifier, ..] && args[^1] is IField[] scope)
            {
                var field = Sql.Field(identifier, scope);
                if (method.TypeArguments.Length == 0) value = field;
                else
                {
                    var type = ScalarValueType.Find(method.TypeArguments[0]) ?? throw new Unproved(call, "ORMPC004", "The named field needs a closed carrier.");
                    if (type.Descriptor.ClrType != field.TypeDescriptor.ClrType) throw SqlSemanticBuilder.TypeMismatch("Field.Name");
                    value = StructuralFieldDispatch.Visit(field, new ResolveNamedField(identifier, scope, args), call);
                }
            }
        }
        if (value is null) return false;
        recipes.Add(binding.ReplayRecipeId!);
        IncludesStructuralQuery = true;
        return true;
    }

    private sealed class FindFieldPosition(IField[] values, IOperation at) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Sql.Field(field, values.Select(value => value as Field<T> ??
            throw new Unproved(at, "ORMPC004", "FIELD arguments require one declared carrier.")).ToArray());
    }

    private sealed class IdentityField : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Sql.Field(field);
    }

    private sealed class ResolveNamedField(SqlName name, IField[] scope, object?[] args) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> field) => args switch
        {
            [_, _] => Sql.Field<T>(name, scope),
            [_, SqlTypeDescriptor type, _] => Sql.Field(name, SqlTypes.Define(type, field.Type), scope),
            [_, SqlTypeDescriptor type, SqlComment comment, _] => Sql.Field(name, SqlTypes.Define(type, field.Type), comment, scope),
            _ => null
        };
    }
}
