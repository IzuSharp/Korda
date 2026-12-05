using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Metadata;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private readonly Dictionary<ILocalSymbol, DerivedTable<DynamicRecord>> valuesTables = new(SymbolEqualityComparer.Default);

    internal ILocalReferenceOperation? FrozenValuesOwner { get; init; }
    internal List<StructuralInputSlot> FrozenValueSlots { get; } = [];
    internal List<int> FrozenValueOrdinals { get; } = [];
    private readonly Dictionary<TextSpan, IField> frozenValues = [];
    private bool readingFrozenValues;

    private bool TryReadFrozenValue(IInvocationOperation call, out IField? field)
    {
        field = null;
        if (!readingFrozenValues || matcher.Match(call.TargetMethod).Binding is not
            { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs", ReplayRecipeId: { } recipe } method)
            return false;
        if (frozenValues.TryGetValue(call.Syntax.Span, out field)) return true;
        if (call.TargetMethod.ReturnType is not INamedTypeSymbol { TypeArguments: [var carrier] } ||
            call.Arguments.Any(a => method.ParameterRoles[a.Parameter!.Ordinal].Role is not (ArgumentRole.RuntimeValue or ArgumentRole.SqlTypeReference)))
            throw UnprovedInput(call);
        var raw = call.Arguments.Single(a => method.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.RuntimeValue);
        var declared = call.Arguments.SingleOrDefault(a => method.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.SqlTypeReference);
        var scalar = ScalarValueType.Find(carrier);
        var descriptor = declared is null
            ? ScalarValueType.UsesInferredReference(method, call.TargetMethod) ? scalar?.InferredDescriptor : scalar?.Descriptor
            : Read(declared.Value, declared.Parameter!.Type) as SqlTypeDescriptor;
        if (descriptor is null || descriptor.ClrIdentity != ClrIdentityBuilder.FromSymbol(carrier, call.SemanticModel!.Compilation))
            throw UnprovedInput(call);
        int index = FrozenValueSlots.Count;
        field = (IField)StructuralDocumentConstructor.WithType(descriptor, new FrozenToken(index), call);
        FrozenValueSlots.Add(new(index, raw, descriptor, StructuralInputType.DeclaredType) { ConvertedCarrier = carrier });
        frozenValues.Add(call.Syntax.Span, field);
        recipes.Add(recipe);
        return true;
    }

    private sealed record FrozenToken(int Index) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type)
        {
            var id = new SlotId(Index + 1L);
            var slot = new Param<T>(id, "value", type);
            // Only the slot identity and its position in the ordinary merge are needed by the compiler.
            var captured = ParameterValues.FromCaptured(slot, new CapturedParameter<T>(type, default!));
            return new Field<T>(type, SqlSemanticBuilder.Parameter(id, type.Descriptor), captured);
        }
    }

    internal static bool IsRetainedRelation(ILocalReferenceOperation local, KnownMethodMatcher matcher) =>
        local.Type is INamedTypeSymbol { Name: nameof(DerivedTable<object>), Arity: 1, ContainingAssembly.Name: "Korda.Orm.Contracts" } &&
        NameInspectionLiteral.UnchangedLocalInitializer(local) is IInvocationOperation factory &&
        (matcher.Match(factory.TargetMethod).Binding?.OperationId is "relation.values" or "relation.derived" ||
         (!factory.TargetMethod.IsGenericMethod && matcher.Match(factory.TargetMethod).Binding?.OperationId == "join.divide-by"));

    internal static ILocalReferenceOperation? RetainedColumnOwner(IInvocationOperation column, KnownMethodMatcher matcher) =>
        column.Instance is ILocalReferenceOperation owner && IsRetainedRelation(owner, matcher) &&
        column.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ==
            "M:Korda.Orm.DerivedTable`1.Column``1(System.String,Korda.Orm.SqlType{``0})" &&
        column.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Contracts" ? owner : null;

    private object ReadRetainedColumn(IInvocationOperation column, ILocalReferenceOperation owner)
    {
        var name = column.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        var type = column.Arguments.Single(a => a.Parameter!.Ordinal == 1);
        if (name.Value.ConstantValue is not { HasValue: true, Value: string alias } ||
            Read(type.Value, type.Parameter!.Type) is not SqlTypeDescriptor descriptor)
            throw UnprovedInput(column);
        return StructuralDocumentConstructor.WithType(descriptor, new ValuesColumn(RetainedTable(owner), alias), column);
    }

    private bool TryReadValuesLocal(ILocalReferenceOperation local, out object? value)
    {
        value = null;
        if (IsRetainedRelation(local, matcher))
            value = RetainedTable(local);
        else if (local.Type is INamedTypeSymbol { Name: nameof(Field<int>), ContainingAssembly.Name: "Korda.Orm.Contracts" } &&
            NameInspectionLiteral.UnchangedLocalInitializer(local) is IInvocationOperation column &&
            RetainedColumnOwner(column, matcher) is { } owner)
            value = ReadRetainedColumn(column, owner);
        else return false;
        TableReads.Add(local);
        IncludesStructuralQuery = true;
        return true;
    }

    private DerivedTable<DynamicRecord> RetainedTable(ILocalReferenceOperation owner)
    {
        if (valuesTables.TryGetValue(owner.Local, out var existing)) return existing;
        var factory = (IInvocationOperation)NameInspectionLiteral.UnchangedLocalInitializer(owner)!;
        using var identities = new RelationId.AllocationScope(-((1L + owner.Local.DeclaringSyntaxReferences[0].Span.Start) << 32));
        if (FrozenValuesOwner is { } retained && !SymbolEqualityComparer.Default.Equals(owner.Local, retained.Local))
            throw UnprovedInput(owner);
        string? operation = matcher.Match(factory.TargetMethod).Binding?.OperationId;
        // The frozen-row projection knows the capture layout of VALUES constructors.
        // An arbitrary SELECT body needs its own proof before retaining captured inputs.
        readingFrozenValues = FrozenValuesOwner is not null && operation != "relation.derived";
        DerivedTable<DynamicRecord> table;
        if (operation is "join.divide-by" or "relation.derived")
        {
            // The original initializer already read its inputs and allocated the derived relation.
            // Only accesses within the current terminal should be replayed there.
            int earlierReads = TableReads.Count;
            table = Read(factory, factory.Type!) switch
            {
                DerivedTable<DynamicRecord> record => record,
                DerivedTable<object> projected => new(projected.Node, projected.Shape, projected.Captured),
                _ => throw UnprovedInput(factory)
            };
            TableReads.RemoveRange(earlierReads, TableReads.Count - earlierReads);
        }
        else table = ReadValuesRows(factory);
        readingFrozenValues = false;
        if (table.Captured.CapturedCount != FrozenValueSlots.Count) throw UnprovedInput(factory);
        foreach (var input in FrozenValueSlots)
        {
            if (!table.Captured.TryGetCapturedOrdinal(new SlotId(input.Ordinal + 1L), out int ordinal)) throw UnprovedInput(factory);
            FrozenValueOrdinals.Add(ordinal);
        }
        recipes.Add(matcher.Match(factory.TargetMethod).Binding!.ReplayRecipeId!);
        valuesTables.Add(owner.Local, table);
        return table;
    }

    private DerivedTable<DynamicRecord> ReadValuesRows(IInvocationOperation factory)
    {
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
        return Sql.Values(modeled.ToArray());
    }

    private sealed record ValuesColumn(DerivedTable<DynamicRecord> Source, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Source.Column(Name, type);
    }
}
