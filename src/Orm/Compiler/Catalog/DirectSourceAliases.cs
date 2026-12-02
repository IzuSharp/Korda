using System.Collections.Immutable;
using System.Text.Json;

namespace Korda.Orm.Compiler.Catalog;

internal static class DirectSourceAliases
{
    private const string DistinctOnFields = "M:Korda.Orm.QueryOperations.DistinctOn``1(Korda.Orm.Query{``0},Korda.Orm.IField[])";

    internal static (string Operation, string Alias, string Rule)? Find(SignatureIdentity method)
    {
        if (method.DeclaringType == "Korda.Orm.ExtendedRowOperations" && method.MethodName is "Eq" or "Ne" or "Lt" or "Le" or "Gt" or "Ge")
        {
            string prefix = $"M:Korda.Orm.ExtendedRowOperations.{method.MethodName}``1(Korda.Orm.Field{{``0}},Korda.Orm.";
            if (method.DocumentationId == prefix + "QuantifiedQuery{``0})" || method.DocumentationId == prefix + "QuantifiedArray{``0})")
                return ($"atom.a05.{method.MethodName.ToLowerInvariant()}.quantified", "comparison.quantified", "comparison.closed");
        }
        return method.DocumentationId == DistinctOnFields
            ? ("query.distinct-on", "join.distinct-on-keys", "query.closed-filter")
            : FindMetadata(method.DocumentationId);
    }

    private static (string Operation, string Alias, string Rule)? FindMetadata(string id) => id switch
    {
        "M:Korda.Orm.Sql.InsertInto(Korda.Orm.Table,Korda.Orm.IField[])" =>
            ("insert.target", "insert.target-columns", "mutation.no-result"),
        "M:Korda.Orm.InsertConflictOptions.OnDuplicateKeyIgnore(System.Boolean)" =>
            ("insert.model-insert-with-on-duplicate-key-ignore", "insert.option-flags", "insert.closed-model"),
        "M:Korda.Orm.InsertConflictOptions.OnDuplicateKeyUpdate(System.Boolean)" =>
            ("insert.model-insert-with-on-duplicate-key-update", "insert.option-flags", "insert.closed-model"),
        "M:Korda.Orm.RelationalOperations.OrderBy(Korda.Orm.WindowSpec,Korda.Orm.SortField[])" or
        "M:Korda.Orm.RelationalOperations.PartitionBy(Korda.Orm.WindowSpec,Korda.Orm.IField[])" =>
            ("window.definition", "window.specification-model", "window.closed"),
        "M:Korda.Orm.FieldOperations.As``1(Korda.Orm.Field{``0},System.String)" =>
            ("metadata.a01.field.as", "atom.a01.as", "field.alias"),
        "M:Korda.Orm.Sql.Name(Korda.Orm.SqlName,Korda.Orm.SqlName[])" =>
            ("atom.a01.name", "metadata.a01.name.parts", "metadata.identifier"),
        "M:Korda.Orm.SqlNamedDeclaration.GetName" =>
            ("metadata.characterset.getname", "metadata.named.getname", "metadata.named-declaration"),
        "M:Korda.Orm.SqlNamedDeclaration.GetQualifiedName" =>
            ("metadata.named.getqualifiedname", "metadata.named.model-name", "metadata.named-declaration"),
        "M:Korda.Orm.FieldOperations.As``1(Korda.Orm.Field{``0},Korda.Orm.SqlName)" =>
            ("atom.a01.as", "metadata.a01.field.as", "metadata.closed-field"),
        "M:Korda.Orm.FieldOperations.As``2(Korda.Orm.Field{``0},Korda.Orm.Field{``1})" =>
            ("atom.a01.as", "metadata.a01.field.as", "metadata.closed-field"),
        "M:Korda.Orm.TableAliases.GetAlias(Korda.Orm.TableLike)" =>
            ("relation.table-alias-model", "metadata.a01.alias.getalias", "relation.closed-source"),
        "M:Korda.Orm.TableAliases.GetAliased(Korda.Orm.TableLike)" =>
            ("relation.table-alias-model", "metadata.a01.alias.getaliased", "relation.closed-source"),
        "M:Korda.Orm.SchemaMetadata.GetSchema(Korda.Orm.SqlNamedDeclaration)" =>
            ("metadata.qualified.getschema", "metadata.qualified.model-schema", "metadata.named-declaration"),
        "M:Korda.Orm.Asterisk.get_Qualifier" =>
            ("metadata.a01.asterisk.qualifier", "metadata.a01.asterisk.table", "metadata.star"),
        "M:Korda.Orm.Sql.Count``1(Korda.Orm.Field{``0})" =>
            ("aggregate.count", "aggregate.count.asterisk", "aggregate.count.result"),
        "M:Korda.Orm.Sql.CountLarge``1(Korda.Orm.Field{``0})" =>
            ("aggregate.countLarge", "aggregate.countLarge.asterisk", "aggregate.countLarge.result"),
        "M:Korda.Orm.Sql.CountDistinct``1(Korda.Orm.Field{``0})" =>
            ("aggregate.countDistinct", "aggregate.countDistinct.asterisk", "aggregate.countDistinct.result"),
        "M:Korda.Orm.Sql.CountLargeDistinct``1(Korda.Orm.Field{``0})" =>
            ("aggregate.countLargeDistinct", "aggregate.countLargeDistinct.asterisk", "aggregate.countLargeDistinct.result"),
        _ => null
    };

    internal static ImmutableArray<string> Read(JsonElement row, SignatureIdentity method, bool aliased,
        (string Operation, string Alias, string Rule) expected)
    {
        if (!aliased || method.Assembly != typeof(Sql).Assembly.FullName ||
            row.GetProperty("OperationId").GetString() != expected.Operation ||
            row.GetProperty("AvailabilityId").GetString() != (expected.Operation is "query.distinct-on" or "window.definition" ? "default" : expected.Operation) ||
            row.GetProperty("ResultRuleId").GetString() != expected.Rule ||
            row.GetProperty("SourceAliases").EnumerateArray().Select(CatalogValidator.Text).ToArray() is not [var alias] ||
            alias != expected.Alias)
            throw CatalogValidator.Invalid("Invalid direct source alias for " + method.DocumentationId);
        return [alias];
    }
}
