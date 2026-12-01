using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralDdlArgument
{
    // View and table bodies retain the original projection fields, result shape and captures.
    private static Query<object> PreserveShape<T>(Query<T> source) =>
        new(new(source.Projection.Shape, source.Projection.Fields), source.Node, source.Captured);

    private IField? ReadField(IInvocationOperation call)
    {
        var method = call.TargetMethod;
        if (method.ContainingType.Name == nameof(Table) && method.ContainingAssembly.Name == "Korda.Orm.Contracts" &&
            method.OriginalDefinition.GetDocumentationCommentId() ==
                "M:Korda.Orm.Table.Column``1(System.String,Korda.Orm.SqlType{``0})" &&
            call.Instance is { } receiver && Read(receiver, receiver.Type!) is Table table)
        {
            var arguments = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            if (arguments[0].Value.ConstantValue is not { HasValue: true, Value: string column } ||
                Read(arguments[1].Value, arguments[1].Parameter!.Type) is not SqlTypeDescriptor descriptor)
                throw new Unproved(call, "ORMPC004", "A DDL column requires a closed name and type.");
            return descriptor.Id.Value switch
            {
                "int16" when descriptor.Nullability == SqlNullability.NonNull => table.Column(column, SqlTypes.Define(descriptor, SqlTypes.Int16)),
                "int32" when descriptor.Nullability == SqlNullability.NonNull => table.Column(column, SqlTypes.Define(descriptor, SqlTypes.Int32)),
                "int64" when descriptor.Nullability == SqlNullability.NonNull => table.Column(column, SqlTypes.Define(descriptor, SqlTypes.Int64)),
                "text" => table.Column(column, SqlTypes.Define(descriptor, SqlTypes.Text)),
                _ => throw new Unproved(call, "ORMPC004", "The physical column has no closed DDL field recipe.")
            };
        }
        if (method.ContainingType.Name != nameof(Sql) || method.Name != nameof(Sql.Literal) ||
            matcher.Match(method).Binding is not { OperationId: "atom.a02.literal", ReplayRecipeId: "Korda.Orm.Sql.Literal" } binding ||
            call.Arguments is not [{ Value.ConstantValue: { HasValue: true } constant, Parameter: { } parameter }])
            return null;
        IField? field = (parameter.Type.SpecialType, constant.Value) switch
        {
            (SpecialType.System_Int16, short n) => Sql.Literal(n),
            (SpecialType.System_Int32, int n) => Sql.Literal(n),
            (SpecialType.System_Int64, long n) => Sql.Literal(n),
            (SpecialType.System_Boolean, bool flag) => Sql.Literal(flag),
            (SpecialType.System_String, string value) => Sql.Literal(value),
            _ => null
        };
        if (field is not null) recipes.Add(binding.ReplayRecipeId);
        return field;
    }
}
