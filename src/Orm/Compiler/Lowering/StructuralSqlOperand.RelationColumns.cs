using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadRelationColumns(IOperation source, out object? value)
    {
        value = null;
        if (source is ILocalReferenceOperation { Type: INamedTypeSymbol localType } local &&
            localType.Name is nameof(ModifiedTable) or nameof(SampleTable) or nameof(SqlFragmentTable) or nameof(TableView) &&
            localType.ContainingAssembly.Identity.GetDisplayName() == typeof(ModifiedTable).Assembly.FullName)
        {
            value = RetainedRowSource(local, document: false, projected: true);
            return true;
        }
        if (source is IPropertyReferenceOperation { Property.Name: "Length", Instance: IInvocationOperation fieldsCall } keyLength &&
            matcher.Match(fieldsCall.TargetMethod).Binding?.OperationId is "join.inverse-key.ordered-fields" or "join.inverse-key.copied-fields" &&
            (keyLength.Property.ContainingType.SpecialType == SpecialType.System_Array ||
             keyLength.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
             keyLength.Property.ContainingAssembly.Identity.GetDisplayName() == typeof(ImmutableArray<>).Assembly.FullName))
        {
            value = Read(fieldsCall, fieldsCall.Type!) switch
            {
                ImmutableArray<SqlFieldOperand> orderedFields => orderedFields.Length,
                SqlFieldOperand[] copiedFields => copiedFields.Length,
                _ => throw UnprovedInput(fieldsCall)
            };
            return true;
        }
        if (source is IPropertyReferenceOperation { Property.Name: "Length", Instance: { } collection } length &&
            length.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            length.Property.ContainingAssembly.Identity.GetDisplayName() == typeof(ImmutableArray<>).Assembly.FullName)
        {
            if (collection is IPropertyReferenceOperation { Property.Name: nameof(ResultShape.Columns), Instance: { } shape } columns &&
                columns.Property.ContainingType.ToDisplayString() == typeof(ResultShape).FullName &&
                columns.Property.ContainingAssembly.Identity.GetDisplayName() == typeof(ResultShape).Assembly.FullName &&
                Read(shape, shape.Type!) is ResultShape result)
            {
                value = result.Columns.Length;
                return true;
            }
            if (collection is IInvocationOperation declared && matcher.Match(declared.TargetMethod).Binding is
                { OperationId: "select.read-fields", ReplayRecipeId: "Korda.Orm.SelectListOperations.GetSelectParts" } &&
                Read(declared, declared.Type!) is ImmutableArray<ISelectFieldOrAsterisk> parts)
            {
                value = parts.Length;
                return true;
            }
            if (collection is IInvocationOperation distinct && matcher.Match(distinct.TargetMethod).Binding is
                { OperationId: "query.distinct-on", ReplayRecipeId: "Korda.Orm.SelectListOperations.GetDistinctOn" } &&
                Read(distinct, distinct.Type!) is ImmutableArray<SqlFieldOperand> keys)
            {
                value = keys.Length;
                return true;
            }
            if (collection is IInvocationOperation list && matcher.Match(list.TargetMethod).Binding is
                { OperationId: "relation.rows-from.get-tables" } && Read(list, list.Type!) is ImmutableArray<TableFunction> tables)
            {
                value = tables.Length;
                return true;
            }
        }
        var method = source switch
        {
            IInvocationOperation invocation => invocation.TargetMethod,
            IPropertyReferenceOperation property => property.Property.GetMethod,
            _ => null
        };
        if (method is null || matcher.Match(method).Binding is not { ResultRuleId: "relation.named-columns" } binding ||
            binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}") return false;
        if (source is IPropertyReferenceOperation { Instance: { } receiver })
        {
            value = Read(receiver, receiver.Type!) switch
            {
                ModifiedTable modified => modified.Shape,
                SampleTable sample => sample.Shape,
                SqlFragmentTable fragment => fragment.Shape,
                _ => throw UnknownRelation(source)
            };
        }
        else if (source is IInvocationOperation call)
        {
            var owner = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
            var operands = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
                operands[argument.Parameter!.Ordinal] = argument.Value is IDelegateCreationOperation callback
                    ? ReadColumnSelector(callback) : Read(argument.Value, argument.Parameter.Type);
            value = (method.Name, owner, operands) switch
            {
                (nameof(TableView.Column), TableLike table, [string name, SqlTypeDescriptor type]) =>
                    StructuralDocumentConstructor.WithType(type, new ProjectedTableColumn(table, name), call),
                (nameof(RelationalOperations.AsTable), null, [Query<object> query, string name]) => query.AsTable(name),
                (nameof(TableFunctionOperands.GetTables), null, [TableFunction grouped]) => grouped.GetTables(),
                (nameof(TableModifierOperands.GetHintedTable), null, [Table hinted]) => hinted.GetHintedTable(),
                (nameof(TableModifierOperands.WithHintedTable), null, [Table hinted, Table replacement]) => hinted.WithHintedTable(replacement),
                (nameof(TableAliases.As), null, [TableLike table, SqlName name, Func<ResultColumn,SqlName> rename]) => table.As(name, rename),
                (nameof(TableAliases.As), null, [TableLike table, SqlName name, Func<ResultColumn,int,SqlName> rename]) => table.As(name, rename),
                (nameof(TableAliases.As), null, [TableLike table, TableLike name, Func<ResultColumn,IField> rename]) => table.As(name, rename),
                (nameof(TableAliases.As), null, [TableLike table, TableLike name, Func<ResultColumn,int,IField> rename]) => table.As(name, rename),
                (nameof(TableAliases.As), null, [TableLike table, string name, Func<ResultColumn,string> rename]) => table.As(name, rename),
                (nameof(TableAliases.As), null, [TableLike table, string name, Func<ResultColumn,int,string> rename]) => table.As(name, rename),
                (nameof(TableAliases.AsTable), null, [TableLike table, string name, Func<ResultColumn,string> rename]) => table.AsTable(name, rename),
                (nameof(TableAliases.AsTable), null, [TableLike table, string name, Func<ResultColumn,int,string> rename]) => table.AsTable(name, rename),
                _ => throw UnknownRelation(source)
            };
        }
        else return false;
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private sealed record ProjectedTableColumn(TableLike Table, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Table switch
        {
            TableView view => view.Column(Name, type),
            SampleTable sample => sample.Column(Name, type),
            ModifiedTable modified => modified.Column(Name, type),
            SqlFragmentTable fragment => fragment.Column(Name, type),
            _ => throw new InvalidOperationException("Unexpected projected relation.")
        };
    }

    private static Unproved UnknownRelation(IOperation at) =>
        new(at, "ORMPC004", "A relation column requires an unchanged declared receiver and closed naming expression.");
}
