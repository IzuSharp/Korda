using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class DocumentDataLiteral
{
    internal static StructuralMetadataLiteral? Read(IOperation value, KnownMethodMatcher matcher, out string? diagnostic)
    {
        diagnostic = null;
        if (value is not IInvocationOperation { TargetMethod.Name: nameof(Sql.JsonData), Arguments: [var argument] } data ||
            data.TargetMethod.ContainingType.ToDisplayString() != "Korda.Orm.Sql" ||
            data.TargetMethod.ContainingAssembly.Identity.GetDisplayName() != typeof(Sql).Assembly.FullName) return null;
        var (read, readError) = matcher.Match(data.TargetMethod);
        if (read?.OperationId is not ("document.json-data" or "document.jsonb-data") || read.ReplayRecipeId is null)
        {
            diagnostic = readError ?? "ORMPC026";
            return null;
        }
        var operand = argument.Value;
        bool unwrap = operand is IPropertyReferenceOperation { Property.Name: "Value" } nullable &&
            nullable.Property.ContainingType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        if (unwrap) operand = ((IPropertyReferenceOperation)operand).Instance!;
        if (operand is not IInvocationOperation { Arguments: [var input] } constructor)
        {
            diagnostic = "ORMPC004";
            return null;
        }
        var (parse, parseError) = matcher.Match(constructor.TargetMethod);
        if (parse?.OperationId != read.OperationId || parse.ReplayRecipeId is null)
        {
            diagnostic = parseError ?? "ORMPC026";
            return null;
        }
        bool binary = read.OperationId == "document.jsonb-data";
        string required = binary ? nameof(Sql.Jsonb) : nameof(Sql.Json);
        if (constructor.TargetMethod.Name != (unwrap ? required + "OrNull" : required) ||
            input.Value.ConstantValue is not { HasValue: true } constant || constant.Value is not (string or null))
        {
            diagnostic = "ORMPC004";
            return null;
        }
        if (unwrap && constant.Value is null)
        {
            diagnostic = "ORMPC008";
            return null;
        }
        try
        {
            string? source = (string?)constant.Value;
            string result = binary
                ? (unwrap ? Sql.JsonbOrNull(source)!.Value : Sql.Jsonb(source)).JsonData()
                : (unwrap ? Sql.JsonOrNull(source)!.Value : Sql.Json(source)).JsonData();
            return new(result, [parse, read]);
        }
        catch (KordaOrmException)
        {
            diagnostic = "ORMPC008";
            return null;
        }
    }
}
