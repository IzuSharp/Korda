using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadMaterializedRecords(IOperation source, out object? value)
    {
        value = null;
        if (RecordSourceModel is not { } model || CapturedCall is not { } site) return false;
        if (matcher.Match(site.TargetMethod).Binding is { ResultRuleId: "relation.record-column", ReplayRecipeId: "Korda.Orm.RecordTable.Column" } column &&
            site.Instance is ILocalReferenceOperation receiver)
        {
            if (source is ILocalReferenceOperation local && SymbolEqualityComparer.Default.Equals(local.Local, receiver.Local))
            {
                if (retainedRecordTable is null)
                {
                    if (NameInspectionLiteral.UnchangedLocalInitializer(local) is not IInvocationOperation origin ||
                        matcher.Match(origin.TargetMethod).Binding is not { ResultRuleId: "relation.record-values", ReplayRecipeId: "Korda.Orm.Sql.TableFrom" } factory)
                        throw UnprovedInput(local);
                    using var identities = new RelationId.AllocationScope(-((1L + local.Local.DeclaringSyntaxReferences[0].Span.Start) << 32));
                    retainedRecordTable = ReadRecordTable(origin, model);
                    recipes.Add(factory.ReplayRecipeId);
                }
                TableReads.Add(local);
                value = retainedRecordTable;
                return true;
            }
            if (!ReferenceEquals(source, site)) return false;
            if (Read(receiver, receiver.Type!) is not RecordTable owner) throw UnprovedInput(receiver);
            var name = site.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var type = site.Arguments.Single(a => a.Parameter!.Ordinal == 1);
            if (Read(name.Value, name.Parameter!.Type) is not string alias || Read(type.Value, type.Parameter!.Type) is not SqlTypeDescriptor descriptor)
                throw UnprovedInput(site);
            value = StructuralDocumentConstructor.WithType(descriptor, new MaterializedColumn(owner, alias), site);
            recipes.Add(column.ReplayRecipeId);
            return true;
        }
        if (!ReferenceEquals(source, site) || matcher.Match(site.TargetMethod).Binding is not { ResultRuleId: "relation.record-values", ReplayRecipeId: "Korda.Orm.Sql.TableFrom" } binding)
            return false;
        value = ReadRecordTable(site, model);
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private RecordTable? retainedRecordTable;

    private sealed record MaterializedColumn(RecordTable Source, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Source.Column(Name, type);
    }

    private RecordTable ReadRecordTable(IInvocationOperation call, SemanticModel model)
    {
        var input = call.Arguments.Single();
        bool single = input.Parameter!.Type is INamedTypeSymbol { Name: "SqlTableRecord" };
        var items = single ? ImmutableArray.Create(input.Value) : Elements(input.Value) ?? throw UnprovedInput(input);
        var records = new SqlTableRecord<DynamicRecord>[items.Length];
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        var known = new Dictionary<ILocalSymbol, SqlTableRecord<DynamicRecord>>(SymbolEqualityComparer.Default);
        for (int i = 0; i < items.Length; i++)
        {
            if (Unwrap(items[i]) is not ILocalReferenceOperation record ||
                NameInspectionLiteral.UnchangedLocalInitializer(record) is not IInvocationOperation { Instance: ILocalReferenceOperation declaration } factory ||
                matcher.Match(factory.TargetMethod).Binding?.DocumentationId != "M:Korda.Orm.SqlTableRow`1.Record(Korda.Orm.DynamicRecord)" ||
                NameInspectionLiteral.ReadTableRow(declaration, matcher) is not { Node: SelectNode { From: TableNode physical } } schema)
                throw UnprovedInput(items[i]);
            if (known.TryGetValue(record.Local, out var previous))
            {
                records[i] = previous;
                continue;
            }
            var fields = schema.Projection.Fields;
            var values = new IField[fields.Length];
            for (int j = 0; j < fields.Length; j++)
            {
                var descriptor = fields[j].TypeDescriptor;
                if (descriptor.Id.Value is not ("int16" or "int32" or "int64" or "float32" or "float64" or "decimal" or "text" or "boolean"))
                    throw UnprovedInput(record);
                var carrier = ScalarValueType.Of(descriptor).Symbol(model.Compilation);
                values[j] = (IField)StructuralDocumentConstructor.WithType(descriptor, new RecordParameter(slots.Count), record);
                slots.Add(new(slots.Count, input, descriptor, StructuralInputType.ListElement, single ? null : i)
                    { ConvertedCarrier = carrier, RecordColumn = j });
            }
            records[i] = new(new Table(physical), new(Sql.Row(fields.ToArray()), Sql.Row(values)));
            known.Add(record.Local, records[i]);
        }
        var table = single ? Sql.TableFrom(records[0]) : input.Parameter.Type is IArrayTypeSymbol
            ? Sql.TableFrom(records) : Sql.TableFrom(records.AsEnumerable());
        CapturedSlots = slots.ToImmutable();
        IncludesStructuralQuery = true;
        return table;
    }

    private sealed record RecordParameter(int Index) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => ParameterField(type, Index);
    }
}
