using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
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
                nameof(IField) => projection.IndexOf(ClosedField(args[1], matcher, bindings)),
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
            try
            {
                if (args.Length == 3)
                {
                    object key = args[1].ConstantValue is { HasValue: true, Value: int or string } constant
                        ? constant.Value : Identifier(args[1]);
                    return (IField)StructuralDocumentConstructor.WithType(ClosedDescriptor(args[2], matcher, bindings),
                        new FieldByType(projection, key), args[2]);
                }
                if (call.TargetMethod.Arity == 2)
                    return (IField)StructuralFieldDispatch.Visit(ClosedField(args[1], matcher, bindings), new ProjectedField(projection), args[1])!;
            }
            catch (StructuralSqlOperand.Unproved) { throw new UnprovenOperand(); }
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
                "Korda.Orm.IField" => projection.Fields(items.Select(v => ClosedField(v, matcher, bindings)).ToArray()),
                _ => throw new UnprovenOperand()
            };
        }
    }

    private sealed record FieldByType(Projection<DynamicRecord> Projection, object Key) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Key switch
        {
            int ordinal => Projection.Field(ordinal, type),
            string name => Projection.Field(name, type),
            SqlName name => Projection.Field(name, type),
            _ => throw new UnprovenOperand()
        };
    }

    private sealed record ProjectedField(Projection<DynamicRecord> Projection) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Projection.Field(field);
    }
}
