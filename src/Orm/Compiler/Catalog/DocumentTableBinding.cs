using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class DocumentTableBinding
{
    private static string? Suffix(SignatureIdentity method) => (method.DeclaringType, method.MethodName) switch
    {
        ("Korda.Orm.DocumentTable", "Column") => ".column-reference",
        ("Korda.Orm.DocumentTableSource", "As") => "",
        ("Korda.Orm.Sql", "DocumentColumn") => ".column-declaration",
        ("Korda.Orm.Sql" or "Korda.Orm.SqlOrdinalityColumn", "ForOrdinality") => ".ordinality",
        ("Korda.Orm.SqlDocumentColumn`1", "Path") => ".column-path",
        ("Korda.Orm.SqlDocumentColumn`1", "NullOnEmpty" or "DefaultOnEmpty" or "ErrorOnEmpty" or "ErrorOnError") => ".column-outcome",
        _ => null
    };

    internal static bool Requires(SignatureIdentity method) => Suffix(method) is not null;

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        if (Suffix(method) is not { } suffix || method.Assembly != typeof(DocumentTable).Assembly.FullName ||
            row.GetProperty("ResultRuleId").GetString() != "document.table" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null)
            throw CatalogValidator.Invalid("A shared document column requires its JSON and XML table operations.");
        return JsonAccessBinding.ReadRoutes(row, ["json-table", "xml-table"], kind => "nested." + kind + suffix,
            kind => suffix.Length == 0 ? "default" : "nested." + kind + suffix);
    }
}
