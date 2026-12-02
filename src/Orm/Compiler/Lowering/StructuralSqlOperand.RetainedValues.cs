using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private readonly Dictionary<ILocalSymbol, DerivedTable<DynamicRecord>> valuesTables = new(SymbolEqualityComparer.Default);

    internal static bool IsValuesLocal(ILocalReferenceOperation local, KnownMethodMatcher matcher) =>
        local.Type is INamedTypeSymbol { Name: nameof(DerivedTable<object>), Arity: 1, ContainingAssembly.Name: "Korda.Orm.Contracts" } &&
        NameInspectionLiteral.UnchangedLocalInitializer(local) is IInvocationOperation factory &&
        matcher.Match(factory.TargetMethod).Binding?.OperationId == "relation.values";

    private bool TryReadValuesLocal(ILocalReferenceOperation local, out object? value)
    {
        value = null;
        if (IsValuesLocal(local, matcher))
            value = ValuesTable(local);
        else if (local.Type is INamedTypeSymbol { Name: nameof(Field<int>), ContainingAssembly.Name: "Korda.Orm.Contracts" } &&
            NameInspectionLiteral.UnchangedLocalInitializer(local) is IInvocationOperation { Instance: ILocalReferenceOperation owner } column &&
            column.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ==
                "M:Korda.Orm.DerivedTable`1.Column``1(System.String,Korda.Orm.SqlType{``0})" &&
            column.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Contracts" && IsValuesLocal(owner, matcher))
        {
            var name = column.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var type = column.Arguments.Single(a => a.Parameter!.Ordinal == 1);
            if (name.Value.ConstantValue is not { HasValue: true, Value: string alias } ||
                Read(type.Value, type.Parameter!.Type) is not SqlTypeDescriptor descriptor)
                throw UnprovedInput(column);
            value = StructuralDocumentConstructor.WithType(descriptor, new ValuesColumn(ValuesTable(owner), alias), column);
        }
        else return false;
        TableReads.Add(local);
        IncludesStructuralQuery = true;
        return true;
    }

    private DerivedTable<DynamicRecord> ValuesTable(ILocalReferenceOperation owner)
    {
        if (valuesTables.TryGetValue(owner.Local, out var existing)) return existing;
        var factory = (IInvocationOperation)NameInspectionLiteral.UnchangedLocalInitializer(owner)!;
        using var identities = new RelationId.AllocationScope(-((1L + owner.Local.DeclaringSyntaxReferences[0].Span.Start) << 32));
        var rows = Elements(factory.Arguments.Single().Value) ?? throw UnprovedInput(factory);
        var modeled = new List<RowExpressionN>(rows.Length);
        foreach (var source in rows)
        {
            var item = Unwrap(source);
            if (item is ILocalReferenceOperation local)
                item = NameInspectionLiteral.UnchangedLocalInitializer(local) ?? throw UnprovedInput(local);
            if (item is not IInvocationOperation row || matcher.Match(row.TargetMethod).Binding is not { OperationId: "row.constructor" } factoryBinding)
                throw UnprovedInput(item);
            var arguments = row.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            IField[] fields;
            if (arguments is [var array] && array.Parameter!.IsParams)
            {
                var elements = Elements(array.Value) ?? throw UnprovedInput(array);
                fields = [.. elements.Select(e => Read(e, e.Type!) as IField ?? throw UnprovedInput(e))];
            }
            else
                fields = [.. arguments.Select(a => Read(a.Value, a.Parameter!.Type) as IField ?? throw UnprovedInput(a.Value))];
            modeled.Add(Sql.Row(fields));
            recipes.Add(factoryBinding.ReplayRecipeId!);
        }
        var table = Sql.Values(modeled.ToArray());
        if (!ReferenceEquals(table.Captured, ParameterValues.Empty)) throw UnprovedInput(factory);
        recipes.Add(matcher.Match(factory.TargetMethod).Binding!.ReplayRecipeId!);
        valuesTables.Add(owner.Local, table);
        return table;
    }

    private sealed record ValuesColumn(DerivedTable<DynamicRecord> Source, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Source.Column(Name, type);
    }
}
