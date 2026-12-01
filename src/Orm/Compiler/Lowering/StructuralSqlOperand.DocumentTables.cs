using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private sealed record DocumentSource(DocumentTableSource Value, bool Xml);

    private abstract class DeclaredColumn
    {
        internal abstract SqlDocumentColumn Value { get; }
        internal abstract DeclaredColumn Apply(string name, object?[] args, IOperation at);
    }

    private sealed class DeclaredColumn<T>(SqlDocumentColumn<T> value) : DeclaredColumn
    {
        internal override SqlDocumentColumn Value => value;
        internal override DeclaredColumn Apply(string name, object?[] args, IOperation at) => new DeclaredColumn<T>((name, args) switch
        {
            (nameof(SqlDocumentColumn<T>.Path), [string path]) => value.Path(path),
            (nameof(SqlDocumentColumn<T>.NullOnEmpty), []) => value.NullOnEmpty(),
            (nameof(SqlDocumentColumn<T>.NullOnError), []) => value.NullOnError(),
            (nameof(SqlDocumentColumn<T>.ErrorOnEmpty), []) => value.ErrorOnEmpty(),
            (nameof(SqlDocumentColumn<T>.ErrorOnError), []) => value.ErrorOnError(),
            (nameof(SqlDocumentColumn<T>.DefaultOnEmpty), [Field<T> fallback]) => value.DefaultOnEmpty(fallback),
            (nameof(SqlDocumentColumn<T>.DefaultOnError), [Field<T> fallback]) => value.DefaultOnError(fallback),
            _ => throw UnknownDocumentColumn(at)
        });
    }

    private sealed record NamedColumn(object? Name, string? Path, IOperation At) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => new DeclaredColumn<T>(Name switch
        {
            string name => Sql.DocumentColumn(name, type, Path),
            SqlName name => Sql.DocumentColumn(name, type),
            IField field => Sql.DocumentColumn(field, type),
            _ => throw UnknownDocumentColumn(At)
        });
    }

    private sealed class ColumnFromField : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => new DeclaredColumn<T>(Sql.DocumentColumn(field));
    }

    private readonly Dictionary<ILocalSymbol, DocumentTable> retainedDocumentTables = new(SymbolEqualityComparer.Default);

    private DocumentTable RetainedDocument(ILocalReferenceOperation read)
    {
        if (!retainedDocumentTables.TryGetValue(read.Local, out var table))
        {
            if (NameInspectionLiteral.UnchangedLocalInitializer(read) is not IInvocationOperation initializer ||
                matcher.Match(initializer.TargetMethod).Binding?.ReplayRecipeId != "Korda.Orm.DocumentTableSource.As")
                throw UnknownDocumentColumn(read);
            // The original declaration has already allocated its identity before the terminal is evaluated.
            // Use a separate range for the host proof and replay against that exact retained value.
            long privateStart = -2L - read.Local.DeclaringSyntaxReferences[0].Span.Start;
            using var identities = new RelationId.AllocationScope(privateStart);
            var nested = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>());
            if (nested.Read(initializer, initializer.Type!) is not DocumentTable result || identities.Used != 1 ||
                nested.TableReads.Count != 0 || !ReferenceEquals(result.Captured, ParameterValues.Empty))
                throw UnknownDocumentColumn(read);
            retainedDocumentTables.Add(read.Local, table = result);
        }
        TableReads.Add(read);
        return table;
    }

    private sealed record ReadColumn(DocumentTable Table, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Table.Column(Name, type);
    }

    private object ReadDocumentTableInput(IInvocationOperation call, MethodBinding binding)
    {
        if (!ReferenceEquals(call, CapturedCall) || binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != call.TargetMethod.ContainingType.ToDisplayString() + "." + call.TargetMethod.Name)
            throw UnknownDocumentColumn(call);
        var arguments = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        var raw = arguments[0];
        var option = Read(arguments[1].Value, arguments[1].Parameter!.Type);
        (DocumentSource Source, SqlTypeDescriptor Descriptor, StructuralInputType Type) value;
        if (call.Instance is null && option is string path)
        {
            value = call.TargetMethod.Name switch
            {
                nameof(Sql.JsonTable) => (new(Sql.JsonTable(ParameterField(Sql.JsonType, 0), path), false), Sql.JsonType.Descriptor, StructuralInputType.Json),
                nameof(Sql.JsonbTable) => (new(Sql.JsonbTable(ParameterField(Sql.JsonbType, 0), path), false), Sql.JsonbType.Descriptor, StructuralInputType.Jsonb),
                _ => throw UnknownDocumentColumn(call)
            };
        }
        else if (call.Instance is { } instance && Read(instance, instance.Type!) is XmlTablePath xml &&
            option is SqlTypeDescriptor type && type == SqlXml.Type.Descriptor && IsXmlType(raw.Parameter!.Type, typeof(SqlXml)))
        {
            var document = ParameterField(SqlXml.Type, 0);
            var source = call.TargetMethod.Name switch
            {
                nameof(XmlTablePath.Passing) => xml.Passing(document),
                nameof(XmlTablePath.PassingByValue) => xml.PassingByValue(document),
                nameof(XmlTablePath.PassingByRef) => xml.PassingByRef(document),
                _ => throw UnknownDocumentColumn(call)
            };
            value = (new(source, true), type, StructuralInputType.DeclaredType);
        }
        else throw UnknownDocumentColumn(call);
        CapturedSlots = [new(0, raw, value.Descriptor, value.Type)];
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return value.Source;
    }

    private bool? documentTableXml;

    private bool TryReadDocumentTable(IOperation source, out object? result)
    {
        result = null;
        if (source is ILocalReferenceOperation local && SymbolEqualityComparer.Default.Equals(local.Local.Type,
                local.SemanticModel?.Compilation.GetTypeByMetadataName(typeof(DocumentTable).FullName!)) &&
            local.Local.Type.ContainingAssembly.Identity.GetDisplayName() == typeof(DocumentTable).Assembly.FullName)
        {
            result = RetainedDocument(local);
            return true;
        }
        if (source is IInvocationOperation captured && matcher.Match(captured.TargetMethod).Binding is { ResultRuleId: "document.table-input" } inputBinding)
        {
            result = ReadDocumentTableInput(captured, inputBinding);
            return true;
        }
        if (source is not IInvocationOperation call ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "document.table", ReplayRecipeId: { } recipe } binding)
            return false;
        var method = call.TargetMethod;
        if (recipe != binding.SemanticRecipeId || recipe != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}")
            throw UnknownDocumentColumn(call);

        var receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
        // A shared column declaration receives its SQL operation from the actual row source that owns it.
        var enclosing = documentTableXml;
        if (receiver is DocumentSource owner) documentTableXml = owner.Xml;
        else if (receiver is DocumentTable tableReceiver) documentTableXml = tableReceiver.Node is XmlTableNode;
        try
        {
            var arguments = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
                arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            result = (method.ContainingType.Name, method.Name, receiver, arguments) switch
            {
                (nameof(Sql), nameof(Sql.JsonTable), null, [Field<JsonText> json, Field<string> path]) => new DocumentSource(Sql.JsonTable(json, path), false),
                (nameof(Sql), nameof(Sql.JsonTable), null, [Field<JsonText> json, string path]) => new DocumentSource(Sql.JsonTable(json, path), false),
                (nameof(Sql), nameof(Sql.JsonbTable), null, [Field<JsonbText> json, Field<string> path]) => new DocumentSource(Sql.JsonbTable(json, path), false),
                (nameof(Sql), nameof(Sql.JsonbTable), null, [Field<JsonbText> json, string path]) => new DocumentSource(Sql.JsonbTable(json, path), false),
                (nameof(DocumentTable), nameof(DocumentTable.Column), DocumentTable table, [string name, SqlTypeDescriptor type]) =>
                    StructuralDocumentConstructor.WithType(type, new ReadColumn(table, name), call),
                (nameof(Sql), nameof(Sql.XmlTable), null, [Field<string> path]) => Sql.XmlTable(path),
                (nameof(Sql), nameof(Sql.XmlTable), null, [string path]) => Sql.XmlTable(path),
                (nameof(XmlTablePath), nameof(XmlTablePath.Passing), XmlTablePath path, [Field<SqlXml> input]) => new DocumentSource(path.Passing(input), true),
                (nameof(XmlTablePath), nameof(XmlTablePath.PassingByRef), XmlTablePath path, [Field<SqlXml> input]) => new DocumentSource(path.PassingByRef(input), true),
                (nameof(XmlTablePath), nameof(XmlTablePath.PassingByValue), XmlTablePath path, [Field<SqlXml> input]) => new DocumentSource(path.PassingByValue(input), true),
                (nameof(DocumentTableSource), nameof(DocumentTableSource.As), DocumentSource table, [string alias, SqlDocumentColumn[] fields]) => table.Value.As(alias, fields),
                (nameof(Sql), nameof(Sql.ForOrdinality), null, [string name]) => new DeclaredColumn<long>(Sql.ForOrdinality(name)),
                (nameof(SqlOrdinalityColumn), nameof(SqlOrdinalityColumn.ForOrdinality), SqlOrdinalityColumn col, []) => new DeclaredColumn<long>(col.ForOrdinality()),
                (nameof(Sql), nameof(Sql.DocumentColumn), null, [string name]) => Sql.DocumentColumn(name),
                (nameof(Sql), nameof(Sql.DocumentColumn), null, [SqlName name]) => Sql.DocumentColumn(name),
                (nameof(Sql), nameof(Sql.DocumentColumn), null, [IField field]) => StructuralFieldDispatch.Visit(field, new ColumnFromField(), call),
                (nameof(Sql), nameof(Sql.DocumentColumn), null, [var name, SqlTypeDescriptor type]) =>
                    StructuralDocumentConstructor.WithType(type, new NamedColumn(name, null, call), call),
                (nameof(Sql), nameof(Sql.DocumentColumn), null, [string name, SqlTypeDescriptor type, null or string]) =>
                    StructuralDocumentConstructor.WithType(type, new NamedColumn(name, (string?)arguments[2], call), call),
                ("SqlDocumentColumn", _, DeclaredColumn column, _) => column.Apply(method.Name, arguments, call),
                _ => throw UnknownDocumentColumn(call)
            };
            if (!binding.ReceiverOperations.IsEmpty)
            {
                bool xml = documentTableXml ?? throw UnknownDocumentColumn(call);
                RecordReceiverOperation(binding, call, xml ? "xml-table" : "json-table");
            }
            else if (documentTableXml == true && binding.OperationId == "nested.json-table.column-outcome")
                throw UnknownDocumentColumn(call);
        }
        finally { documentTableXml = enclosing; }
        IncludesStructuralQuery = true;
        recipes.Add(recipe);
        return true;
    }

    private static Unproved UnknownDocumentColumn(IOperation at) =>
        new(at, "ORMPC004", "The document table requires a known source, typed columns and structural paths.");
}
