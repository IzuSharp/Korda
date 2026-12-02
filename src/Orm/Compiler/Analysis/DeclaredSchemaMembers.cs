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

    private static object IndexMetadata(IInvocationOperation call, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(argument => argument.Parameter!.Ordinal).ToArray();
        if (args.Length == 0) throw new UnprovenOperand();
        IOperation receiver = args[0].Value;
        string kind = "ddl";
        if (receiver is IPropertyReferenceOperation { Property.GetMethod: { } getter,
                Instance: IObjectCreationOperation { Constructor: { } ctor, Arguments: [var builder], Initializer: null } } &&
            matcher.Match(getter).Binding is { ReplayRecipeId: "Korda.Orm.SqlInlineIndex.get_Index" } inline &&
            ctor.GetDocumentationCommentId() == "M:Korda.Orm.SqlInlineIndex.#ctor(Korda.Orm.DdlBuilder{Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index})" &&
            ctor.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlInlineIndex).Assembly.FullName)
        {
            receiver = builder.Value;
            kind = call.TargetMethod.Name == nameof(DdlModel.GetTable) &&
                call.Parent is IArgumentOperation { Parameter.Ordinal: 1, Parent: IInvocationOperation replacement } &&
                matcher.Match(replacement.TargetMethod).Binding?.OperationId == "model.d04.createindex.WithTable" ? "model" : "metadata";
            bindings.Add(inline);
        }
        if (Declaration(receiver, matcher, bindings) is not DdlBuilder<Ddl.Create, Ddl.Index> index)
            throw new UnprovenOperand();
        if (binding.ResultRuleId == "ddl.index-inspection")
        {
            var selected = binding.ReceiverOperations.SingleOrDefault(route => route.ReceiverKind == kind)
                ?? throw new UnprovenOperand();
            binding = binding with { OperationId = selected.OperationId, AvailabilityId = selected.AvailabilityId };
        }
        object result = binding.OperationId switch
        {
            "d04.create-index-where.where" when args is [_, var predicate] &&
                predicate.Parameter!.Type.ToDisplayString() == "Korda.Orm.Condition" =>
                index.Where(ClosedCondition(predicate.Value, matcher, bindings)),
            "model.d04.createindex.WithTable" when args is [_, var replacement] &&
                Declaration(replacement.Value, matcher, bindings) is Table table => index.WithTable(table),
            "model.d04.createindex.GetOn" or "metadata.index.getfields" when args.Length == 1 => index.GetOn(),
            "model.d04.createindex.GetUnique" or "metadata.index.getunique" when args.Length == 1 => index.GetUnique(),
            "model.d04.createindex.GetWhere" or "metadata.index.getwhere" when args.Length == 1 => (object?)index.GetWhere() ?? MissingMetadataMember.Value,
            "model.d04.createindex.GetTable" or "metadata.index.gettable" or "metadata.index.model-table" when args.Length == 1 => (object?)index.GetTable() ?? MissingMetadataMember.Value,
            _ => throw new UnprovenOperand()
        };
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
