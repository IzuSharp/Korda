using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static ITableIdentity? ReadTableIdentity(IOperation operand, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        try { return Declaration(operand, matcher, bindings) as ITableIdentity; }
        catch (UnprovenOperand) { return null; }
    }

    private sealed class DeclareTableIdentity(Table table) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> column) => table.Identity(column);
    }

    private static object EmbeddableMember(IOperation input, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var call = input as IInvocationOperation;
        object result;
        if (binding.OperationId == "metadata.a01.logical.getRow" && call is { Arguments: [var record] } &&
            Declaration(record.Value, matcher, bindings) is SqlRecordType<DynamicRecord> row)
            result = row.GetRow();
        else if (call is { TargetMethod.Name: nameof(EmbeddableTypes.AsEmbeddable), Arguments: [var source] } &&
            source.Parameter!.Type is INamedTypeSymbol { TypeArguments: [var carrier] } &&
            carrier.ToDisplayString() == "Korda.Orm.DynamicRecord")
            result = FromProperty(source.Value, matcher, bindings).AsEmbeddable();
        else if (call is { TargetMethod.Name: nameof(EmbeddableTypes.IsEmbeddable), Arguments: [var arg] } &&
            arg.Parameter!.Type.Name == "SqlType")
        {
            _ = ClosedDescriptor(arg.Value, matcher, bindings);
            // Every proved scalar SqlType<T> is non-null and has the same ordinary result.
            result = false;
        }
        else
        {
            var receiver = call?.Instance ?? (input as IPropertyReferenceOperation)?.Instance ?? call?.Arguments.Single().Value;
            if (receiver is null || Declaration(receiver, matcher, bindings) is not SqlEmbeddableType<DynamicRecord> embedded)
                throw new UnprovenOperand();
            result = input switch
            {
                IInvocationOperation { TargetMethod.Name: nameof(EmbeddableTypes.IsEmbeddable) } => embedded.IsEmbeddable(),
                IInvocationOperation { TargetMethod.Name: nameof(SqlEmbeddableType<DynamicRecord>.Select) } => embedded.Select(),
                IPropertyReferenceOperation { Property.Name: nameof(SqlEmbeddableType<DynamicRecord>.Projection) } => embedded.Projection,
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result;
    }

    private static object SchemaMemberDeclaration(IInvocationOperation call, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        object result;
        if (binding.OperationId == "d04.create-index.on")
        {
            if (args is not [IInvocationOperation create, var relation, var keys] ||
                matcher.Match(create.TargetMethod).Binding is not { OperationId: "d04.entry.create-index" or "d04.entry.create-unique-index" } entry ||
                create.Arguments is not [var indexName] || Declaration(relation, matcher, bindings) is not Table table)
                throw new UnprovenOperand();
            var name = indexName.Parameter!.Type.SpecialType == SpecialType.System_String ? Sql.Name(Text(indexName.Value)) :
                Name(indexName.Value, matcher, bindings) ?? throw new UnprovenOperand();
            var index = entry.OperationId == "d04.entry.create-index" ? Sql.CreateIndex(name) : Sql.CreateUniqueIndex(name);
            bindings.Add(entry);
            var fields = Elements(keys, "Korda.Orm.IField").Select(k => ClosedField(k, matcher, bindings)).ToArray();
            result = index.On(table, fields);
        }
        else
        {
            if (call.TargetMethod.TypeArguments is not [var carrier] || args.Length is not (3 or 4) ||
                !StructuralSqlOperand.IsIdentitySnapshot(args[1])) throw new UnprovenOperand();
            var name = Name(args[0], matcher, bindings) ?? throw new UnprovenOperand();
            bool synthetic = args.Length == 4 && (args[2].ConstantValue is { HasValue: true, Value: bool flag } ? flag : throw new UnprovenOperand());
            var attributes = Elements(args[^1], "Korda.Orm.SqlCompositeAttribute").Select(Attribute).ToArray();
            try { result = StructuralComposite.Create(carrier, name, synthetic, attributes, call).Declaration; }
            catch (StructuralSqlOperand.Unproved) { throw new UnprovenOperand(); }
        }
        bindings.Add(binding);
        return result;

        SqlCompositeAttribute Attribute(IOperation source)
        {
            if (source is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } converted)
                source = converted.Operand;
            if (source is not IInvocationOperation item || item.TargetMethod.Name != nameof(Sql.CompositeAttribute) ||
                matcher.Match(item.TargetMethod).Binding is not { ResultRuleId: "composite.closed" } attribute)
                throw new UnprovenOperand();
            var values = item.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            if (values is not [var fieldName, var type, var conversion] || !conversion.ConstantValue.HasValue ||
                conversion.ConstantValue.Value is not (null or string)) throw new UnprovenOperand();
            var descriptor = ClosedDescriptor(type, matcher, bindings);
            try
            {
                var field = StructuralComposite.Attribute(Text(fieldName), descriptor, (string?)conversion.ConstantValue.Value, item);
                bindings.Add(attribute);
                return field;
            }
            catch (StructuralSqlOperand.Unproved) { throw new UnprovenOperand(); }
        }
    }
}
