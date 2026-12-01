using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object InspectProjection(IInvocationOperation call, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var projection = FromProperty(args[0], matcher, bindings);
        object value = call.TargetMethod.Name switch
        {
            nameof(ProjectionMetadata.Fields) when args.Length == 1 => ProjectionMetadata.Fields(projection),
            nameof(ProjectionMetadata.Fields) => Columns(),
            nameof(ProjectionMetadata.FieldsRow) => projection.FieldsRow(),
            nameof(ProjectionMetadata.FieldStream) => projection.FieldStream(),
            nameof(ProjectionMetadata.DataTypes) => projection.DataTypes(),
            nameof(ProjectionMetadata.DataType) => args[1].ConstantValue switch
            {
                { HasValue: true, Value: int i } => projection.DataType(i),
                { HasValue: true, Value: string s } => projection.DataType(s),
                _ => projection.DataType(Identifier(args[1]))
            },
            nameof(ProjectionMetadata.IndexOf) => call.TargetMethod.Parameters[1].Type.Name switch
            {
                nameof(SqlName) => projection.IndexOf(Identifier(args[1])),
                nameof(IField) => projection.IndexOf(ClosedIntegerField(args[1], matcher, bindings, allowAlias: true)),
                _ => projection.IndexOf(Text(args[1]))
            },
            nameof(ProjectionMetadata.Field) => Field(),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return value;

        SqlName Identifier(IOperation input) => Name(input, matcher, bindings) ?? throw new UnprovenOperand();
        IField Field()
        {
            if (args.Length == 3)
            {
                if (args[2].SemanticModel is not { } model || !ScalarExpressionPlanner.KnownDescriptor(model, args[2], nameof(SqlTypes.Int32)))
                    throw new UnprovenOperand();
                return args[1].ConstantValue switch
                {
                    { HasValue: true, Value: int i } => projection.Field(i, SqlTypes.Int32),
                    { HasValue: true, Value: string s } => projection.Field(s, SqlTypes.Int32),
                    _ => projection.Field(Identifier(args[1]), SqlTypes.Int32)
                };
            }
            if (call.TargetMethod.Arity == 2)
                return projection.Field(ClosedIntegerField(args[1], matcher, bindings, allowAlias: true));
            return args[1].ConstantValue switch
            {
                { HasValue: true, Value: int i } => projection.Field(i),
                { HasValue: true, Value: string s } => projection.Field(s),
                _ => projection.Field(Identifier(args[1]))
            };
        }

        ImmutableArray<IField> Columns()
        {
            if (call.TargetMethod.Parameters[1].Type is not IArrayTypeSymbol array) throw new UnprovenOperand();
            string element = array.ElementType.ToDisplayString();
            var items = Elements(args[1], element);
            return element switch
            {
                "int" => projection.Fields(items.Select(v => v.ConstantValue is { HasValue: true, Value: int i } ? i : throw new UnprovenOperand()).ToArray()),
                "string" => projection.Fields(items.Select(Text).ToArray()),
                "Korda.Orm.SqlName" => projection.Fields(items.Select(Identifier).ToArray()),
                "Korda.Orm.IField" => projection.Fields(items.Select(v => (IField)ClosedIntegerField(v, matcher, bindings, allowAlias: true)).ToArray()),
                _ => throw new UnprovenOperand()
            };
        }
    }
}
