using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    // A view applies its callback to the projected fields when AS is supplied. Only build
    // functions from the projection argument, the ordinal and closed naming expressions.
    internal object ReadProjectionName(IDelegateCreationOperation creation)
    {
        if (creation.Target is not IAnonymousFunctionOperation lambda || lambda.Symbol.IsAsync ||
            lambda.Syntax is not LambdaExpressionSyntax { Body: ExpressionSyntax } ||
            lambda.Body.Operations is not [IReturnOperation { ReturnedValue: { } body }] ||
            lambda.Symbol.Parameters.Length is < 1 or > 2)
            throw Unknown(creation);

        var parameters = lambda.Symbol.Parameters;
        var first = parameters[0];
        if (!(IsField(first.Type) || first.Type is INamedTypeSymbol { Name: "Field", Arity: 1 } typed &&
              typed.ContainingAssembly.Identity.GetDisplayName() == typeof(Field<>).Assembly.FullName &&
              typed.ContainingNamespace.ToDisplayString() == "Korda.Orm") || parameters.Any(p => p.RefKind != RefKind.None) ||
            parameters.Length == 2 && parameters[1].Type.SpecialType != SpecialType.System_Int32)
            throw Unknown(creation);

        var result = lambda.Symbol.ReturnType;
        if (result.SpecialType == SpecialType.System_String) return Selector<string>(Text);
        if (IsField(result)) return Selector<IField>(Field);
        if (result.ToDisplayString() == "Korda.Orm.SqlName" && result.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlName).Assembly.FullName)
            return Selector<SqlName>(Name);
        throw Unknown(creation);

        object Selector<T>(Func<IOperation, Func<IField, int, T>> leaf)
        {
            var apply = Choice(body, leaf);
            return parameters.Length == 1 ? new Func<IField, T>(field => apply(field, 0)) : apply;
        }

        Func<IField, int, T> Choice<T>(IOperation value, Func<IOperation, Func<IField, int, T>> leaf)
        {
            if (value is not IConditionalOperation { WhenFalse: { } otherwise } branch) return leaf(value);
            var predicate = OrdinalPredicate(branch.Condition);
            var yes = Choice(branch.WhenTrue, leaf);
            var no = Choice(otherwise, leaf);
            return (field, index) => predicate(index) ? yes(field, index) : no(field, index);
        }

        Func<int, bool> OrdinalPredicate(IOperation value)
        {
            if (value.ConstantValue is { HasValue: true, Value: bool literal }) return _ => literal;
            if (parameters.Length != 2 || value is not IBinaryOperation { OperatorMethod: null, IsLifted: false,
                    LeftOperand: IParameterReferenceOperation index, RightOperand.ConstantValue: { HasValue: true, Value: int bound } } binary ||
                !SymbolEqualityComparer.Default.Equals(index.Parameter, parameters[1]))
                throw Unknown(value);
            return binary.OperatorKind switch
            {
                BinaryOperatorKind.Equals => i => i == bound, BinaryOperatorKind.NotEquals => i => i != bound,
                BinaryOperatorKind.LessThan => i => i < bound, BinaryOperatorKind.LessThanOrEqual => i => i <= bound,
                BinaryOperatorKind.GreaterThan => i => i > bound, BinaryOperatorKind.GreaterThanOrEqual => i => i >= bound,
                _ => throw Unknown(value)
            };
        }

        Func<IField, int, string> Text(IOperation value) => value.ConstantValue is { HasValue: true, Value: string text }
            ? (_, _) => text : throw Unknown(value);

        Func<IField, int, IField> Field(IOperation value) =>
            value is IParameterReferenceOperation argument && SymbolEqualityComparer.Default.Equals(argument.Parameter, first)
                ? (field, _) => field : throw Unknown(value);

        Func<IField, int, SqlName> Name(IOperation value)
        {
            if (value is not IInvocationOperation { Arguments: [{ Value: IArrayCreationOperation { Initializer: { } elements } }] } call ||
                matcher.Match(call.TargetMethod).Binding is not { DocumentationId: "M:Korda.Orm.Sql.Name(System.String[])",
                    OperationId: "atom.a01.name", ReplayRecipeId: "Korda.Orm.Sql.Name" } binding)
                throw Unknown(value);
            var segments = elements.ElementValues.Select(part => Choice<string>(part, Text)).ToArray();
            recipes.Add(binding.ReplayRecipeId);
            return (field, index) => Sql.Name(segments.Select(segment => segment(field, index)).ToArray());
        }

        static bool IsField(ITypeSymbol symbol) => symbol.ToDisplayString() == "Korda.Orm.IField" &&
            symbol.ContainingAssembly.Identity.GetDisplayName() == typeof(IField).Assembly.FullName;
        static Unproved Unknown(IOperation source) => new(source, "ORMPC004",
            "A projection naming callback requires a closed expression over its field and zero-based ordinal.");
    }
}
