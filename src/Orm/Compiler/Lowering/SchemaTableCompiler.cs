using System.Collections.Immutable;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Model;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class SchemaTableCompiler
{
    internal static (CompiledSchemaModel Model, SchemaTablePlan Table)? Resolve(IPropertyReferenceOperation table, ImmutableArray<CompiledSchemaModel> schemas)
    {
        if (schemas.IsDefaultOrEmpty || table.Property.Name != "Table" || table.Instance is not
            IPropertyReferenceOperation { Instance: null, Property.IsStatic: true } owner) return null;
        foreach (var schema in schemas)
            if (schema.Members.TryGetValue(owner.Property, out var root) && schema.Members.TryGetValue(table.Property, out var id) && root == id)
                return (schema, schema.Tables[id]);
        return null;
    }

    internal static SchemaColumnPlan? ResolveColumn((CompiledSchemaModel Model, SchemaTablePlan Table) relation,
        IPropertyReferenceOperation table, IPropertyReferenceOperation field)
    {
        if (field.Instance is not IPropertyReferenceOperation owner || table.Instance is not IPropertyReferenceOperation tableOwner ||
            !SymbolEqualityComparer.Default.Equals(owner.Property, tableOwner.Property) ||
            !relation.Model.Members.TryGetValue(field.Property, out var columnId)) return null;
        return relation.Table.Columns.SingleOrDefault(c => c.Column.Id == columnId);
    }

    internal static ImmutableArray<SchemaProjectionField> ResolveFields(IInvocationOperation call, int firstOrdinal,
        IPropertyReferenceOperation table, (CompiledSchemaModel Model, SchemaTablePlan Table) relation)
    {
        var fields = ImmutableArray.CreateBuilder<SchemaProjectionField>();
        foreach (var argument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Skip(firstOrdinal))
        {
            if (argument.Value is not IPropertyReferenceOperation getter ||
                ResolveColumn(relation, table, getter) is not { } column) return [];
            fields.Add(new(getter, column));
        }
        return fields.ToImmutable();
    }

    internal static (Table Table, ImmutableArray<ProjectionItem> Items, ResultShape Shape)? Project(
        SchemaTablePlan relation, ImmutableArray<SchemaProjectionField> fields, ImmutableArray<ITypeSymbol> carriers)
    {
        if (fields.IsEmpty || fields.Length != carriers.Length || fields.Any(field => field.Column.Column.Nullable) ||
            Declare(relation, null, out _) is not { } table) return null;
        var declared = table.Node.DeclaredColumns.ToDictionary(c => c.Name.Segments[0], StringComparer.Ordinal);
        var result = ImmutableArray.CreateBuilder<ResultColumn>(fields.Length);
        var items = ImmutableArray.CreateBuilder<ProjectionItem>(fields.Length);
        for (int i = 0; i < fields.Length; i++)
        {
            var node = declared[fields[i].Column.Column.Name];
            if (ScalarValueType.Find(carriers[i].SpecialType)?.Descriptor.ClrIdentity != node.Type.ClrIdentity) return null;
            var column = SqlSemanticBuilder.ProjectColumn(node, node.Type, i, ordinalAliases: fields.Length > 1);
            result.Add(column);
            items.Add(new(node, column.Alias, node.Type));
        }
        return (table, items.MoveToImmutable(), ResultShape.Flat(result.MoveToImmutable()));
    }

    internal static Table? Declare(SchemaTablePlan definition, SchemaColumnPlan? resultColumn, out IField? selected)
    {
        var relation = definition.Relation;
        var columns = relation.Columns.ToDictionary(c => c.Id);
        var keys = relation.Keys.OrderBy(k => k.Id.Value, StringComparer.Ordinal).Select(k => new TableKeyDefinition(
            [.. k.Columns.Select(id => columns[id].Name)], k.Kind == SchemaKeyKind.Primary, k.Columns.All(id => !columns[id].Nullable)));
        var name = new SqlName(relation.Name.Schema is { } qualifier ? [qualifier, relation.Name.Name] : [relation.Name.Name]);
        var table = Table.Define(name, [.. keys]);
        var declarations = new List<IField>();
        selected = null;
        foreach (var column in definition.Columns)
        {
            var field = DeclareColumn(table, column);
            if (field is null) return null;
            declarations.Add(field);
            if (column == resultColumn) selected = field;
        }
        return table.WithColumns([.. declarations]);
    }

    private static IField? DeclareColumn(Table table, SchemaColumnPlan column)
    {
        // Only built-in, fully closed descriptors may be constructed in the host.
        // A custom descriptor member can run application code, even for a sibling column.
        if (column.SqlIdentity is not null || column.Codec is not null) return null;
        var member = column.Member.Replace("global::", "", StringComparison.Ordinal);
        return member switch
        {
            "Korda.Orm.SqlTypes.Int32" => Declare(SqlTypes.Int32, "int"),
            "Korda.Orm.SqlTypes.NullableInt32" => Declare(SqlTypes.NullableInt32, "int"),
            "Korda.Orm.SqlTypes.Int64" => Declare(SqlTypes.Int64, "long"),
            "Korda.Orm.SqlTypes.NullableInt64" => Declare(SqlTypes.NullableInt64, "long"),
            "Korda.Orm.SqlTypes.Boolean" => Declare(SqlTypes.Boolean, "bool"),
            "Korda.Orm.SqlTypes.NullableBoolean" => Declare(SqlTypes.NullableBoolean, "bool"),
            "Korda.Orm.SqlTypes.Float64" => Declare(SqlTypes.Float64, "double"),
            "Korda.Orm.SqlTypes.NullableFloat64" => Declare(SqlTypes.NullableFloat64, "double"),
            "Korda.Orm.SqlTypes.Text" => Declare(SqlTypes.Text, "string"),
            "Korda.Orm.SqlTypes.NullableText" => Declare(SqlTypes.NullableText, "string"),
            "Korda.Orm.SqlTypes.Decimal" => Declare(SqlTypes.Decimal, "decimal"),
            "Korda.Orm.SqlTypes.NullableDecimal" => Declare(SqlTypes.NullableDecimal, "decimal"),
            _ => null
        };

        IField? Declare<T>(SqlType<T> type, string keyword)
        {
            var clr = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            string suffix = column.Column.Nullable ? "?" : "";
            string carrier = column.Carrier.Replace("global::", "", StringComparison.Ordinal);
            if (carrier != clr.FullName + suffix && carrier != keyword + suffix) return null;
            var descriptor = type.Descriptor;
            var local = column.Column.Facets;
            var inherited = column.TypeFacets;
            var facets = descriptor.Id.Value switch
            {
                "text" => descriptor.Facets with { Length = local.Length ?? inherited.Length ?? descriptor.Facets.Length },
                "decimal" => descriptor.Facets with
                {
                    Precision = local.FractionalSeconds ?? local.Precision ?? inherited.FractionalSeconds ?? inherited.Precision ?? descriptor.Facets.Precision,
                    Scale = local.Scale ?? inherited.Scale ?? descriptor.Facets.Scale
                },
                _ => descriptor.Facets
            };
            var declared = new SqlTypeDescriptor(descriptor.Id, typeof(T),
                column.Column.Nullable ? SqlNullability.Nullable : SqlNullability.NonNull, facets);
            var node = SqlSemanticBuilder.Column(table.Id, new SqlName([column.Column.Name]), declared);
            return new Field<T>(new SqlType<T>(declared, type.Snapshot), node, ParameterValues.Empty, table.Node.Name, table, table.Node.Name);
        }
    }

}
