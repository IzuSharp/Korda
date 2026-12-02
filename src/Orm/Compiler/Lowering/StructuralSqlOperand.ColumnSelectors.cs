using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private object ReadColumnSelector(IDelegateCreationOperation creation)
    {
        if (creation.Target is not IAnonymousFunctionOperation lambda || lambda.Symbol.IsAsync ||
            lambda.Syntax is not LambdaExpressionSyntax { Body: ExpressionSyntax } ||
            lambda.Body.Operations is not [IReturnOperation { ReturnedValue: { } body }] ||
            lambda.Symbol.Parameters.Length is < 1 or > 2 || lambda.Symbol.Parameters.Any(p => p.RefKind != RefKind.None))
            throw UnknownRelation(creation);
        var formals = lambda.Symbol.Parameters;
        if (formals[0].Type.ToDisplayString() != typeof(ResultColumn).FullName ||
            formals[0].Type.ContainingAssembly.Identity.GetDisplayName() != typeof(ResultColumn).Assembly.FullName ||
            formals.Length == 2 && formals[1].Type.SpecialType != SpecialType.System_Int32)
            throw UnknownRelation(creation);
        return lambda.Symbol.ReturnType.ToDisplayString() switch
        {
            "string" => Selector(Text),
            "Korda.Orm.SqlName" => Selector(Name),
            "Korda.Orm.IField" => Selector(Field),
            _ => throw UnknownRelation(creation)
        };

        object Selector<T>(Func<IOperation, Func<ResultColumn,int,T>> leaf)
        {
            var evaluate = Choice(body);
            return formals.Length == 1 ? new Func<ResultColumn,T>(column => evaluate(column, column.Ordinal)) : evaluate;

            Func<ResultColumn,int,T> Choice(IOperation node)
            {
                while (node is IConversionOperation { IsImplicit: true, Conversion.IsReference: true, OperatorMethod: null } upcast)
                    node = upcast.Operand;
                if (node is not IConditionalOperation { WhenFalse: { } otherwise } condition) return leaf(node);
                if (condition.Condition is not IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals, OperatorMethod: null,
                        LeftOperand: IParameterReferenceOperation index, RightOperand.ConstantValue: { HasValue: true, Value: int value } } ||
                    formals.Length != 2 || !SymbolEqualityComparer.Default.Equals(index.Parameter, formals[1])) throw UnknownRelation(node);
                var yes = Choice(condition.WhenTrue);
                var no = Choice(otherwise);
                return (column, ordinal) => ordinal == value ? yes(column,ordinal) : no(column,ordinal);
            }
        }

        Func<ResultColumn,int,string> Text(IOperation node)
        {
            if (node.ConstantValue is { HasValue: true, Value: string text }) return (_,_) => text;
            if (node is IPropertyReferenceOperation { Property.Name: nameof(ResultColumn.Alias), Instance: IParameterReferenceOperation parameter } &&
                SymbolEqualityComparer.Default.Equals(parameter.Parameter, formals[0])) return (column,_) => column.Alias;
            if (node is IBinaryOperation { OperatorKind: BinaryOperatorKind.Add, OperatorMethod: null, Type.SpecialType: SpecialType.System_String } add)
            {
                var left = Text(add.LeftOperand);
                var right = Text(add.RightOperand);
                return (column,ordinal) => left(column,ordinal) + right(column,ordinal);
            }
            throw UnknownRelation(node);
        }

        Func<ResultColumn,int,SqlName> Name(IOperation node)
        {
            if (node is not IInvocationOperation { Arguments: [{ Value: IArrayCreationOperation { Initializer: { } list } }] } call ||
                matcher.Match(call.TargetMethod).Binding is not { DocumentationId: "M:Korda.Orm.Sql.Name(System.String[])" } binding)
                throw UnknownRelation(node);
            var parts = list.ElementValues.Select(Text).ToArray();
            recipes.Add(binding.ReplayRecipeId!);
            return (column,ordinal) => Sql.Name(parts.Select(part => part(column,ordinal)).ToArray());
        }

        Func<ResultColumn,int,IField> Field(IOperation node)
        {
            if (node is IConversionOperation { Conversion.IsReference: true, OperatorMethod: null } upcast) node = upcast.Operand;
            if (node is not IInvocationOperation alias || matcher.Match(alias.TargetMethod).Binding is not { DocumentationId: "M:Korda.Orm.FieldOperations.As``1(Korda.Orm.Field{``0},System.String)" } binding ||
                alias.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray() is not [var operand, var name] ||
                operand.Value is not IInvocationOperation factory || matcher.Match(factory.TargetMethod).Binding is not { ReplayRecipeId: "Korda.Orm.Sql.One" } one)
                throw UnknownRelation(node);
            var text = Text(name.Value);
            recipes.Add(one.ReplayRecipeId);
            recipes.Add(binding.ReplayRecipeId!);
            return (column,ordinal) => Sql.One().As(text(column,ordinal));
        }
    }
}
