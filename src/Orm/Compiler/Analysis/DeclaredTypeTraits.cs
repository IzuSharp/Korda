using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class DeclaredTypeTraits
{
    // Descriptor inspection does not read a stored user value. Recreate the ordinary declaration
    // only when the field type, identity, nullability and constructor arguments are closed.
    internal static SqlTypeDescriptor? Read(IInvocationOperation call, out string? diagnostic)
    {
        diagnostic = null;
        if (call.TargetMethod.OriginalDefinition.GetDocumentationCommentId() !=
            "M:Korda.Orm.SqlTypes.Define``1(Korda.Orm.SqlTypeDescriptor)" ||
            call.TargetMethod.ContainingAssembly.Identity.GetDisplayName() != typeof(SqlTypes).Assembly.FullName ||
            call.TargetMethod.TypeArguments is not [var carrier] || call.Arguments is not [var argument] ||
            Creation(argument.Value) is not { Initializer: null, Constructor: { } ctor } declaration ||
            ctor.GetDocumentationCommentId() !=
                "M:Korda.Orm.SqlTypeDescriptor.#ctor(Korda.Orm.SqlTypeId,System.Type,Korda.Orm.SqlNullability,Korda.Orm.TypeFacets)")
            return null;
        var parts = declaration.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (parts is not [var id, var typeOf, var nullable, var facets] ||
            Creation(id.Value) is not { Initializer: null, Arguments: [{ Value.ConstantValue: { HasValue: true, Value: string text } }] } ||
            typeOf.Value is not ITypeOfOperation declared || !SymbolEqualityComparer.Default.Equals(declared.TypeOperand, carrier) ||
            nullable.Value.ConstantValue is not { HasValue: true, Value: int policy } ||
            Creation(facets.Value) is not { Initializer: null } options || !options.Arguments.All(a => a.ArgumentKind == ArgumentKind.DefaultValue))
            return null;
        try
        {
            return carrier.SpecialType switch
            {
                SpecialType.System_String => Descriptor<string>(),
                SpecialType.System_Object => Descriptor<object>(),
                _ when carrier is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Byte } => Descriptor<byte[]>(),
                _ when carrier.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlGeometry).Assembly.FullName =>
                    carrier.ToDisplayString() switch
                    {
                        "Korda.Orm.SqlGeometry" => Descriptor<SqlGeometry>(),
                        "Korda.Orm.SqlGeography" => Descriptor<SqlGeography>(),
                        _ => null
                    },
                _ => null
            };
        }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        {
            diagnostic = "ORMPC008";
            return null;
        }

        SqlTypeDescriptor Descriptor<T>() => SqlTypes.Define<T>(new(new(text), typeof(T), (SqlNullability)policy, new())).Descriptor;
    }

    private static IObjectCreationOperation? Creation(IOperation operand) =>
        operand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: IObjectCreationOperation creation } conversion &&
        SymbolEqualityComparer.Default.Equals(conversion.Type, creation.Type) ? creation : operand as IObjectCreationOperation;
}
