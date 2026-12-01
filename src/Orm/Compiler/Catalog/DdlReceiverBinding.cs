using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class DdlReceiverBinding
{
    private const string SetId = "M:Korda.Orm.DdlOperations.Set``1(Korda.Orm.DdlBuilder{Korda.Orm.Ddl.Alter,Korda.Orm.Ddl.Table},Korda.Orm.SqlType{``0})";
    private const string Builder = "Korda.Orm.DdlBuilder`2<Korda.Orm.Ddl.Alter,Korda.Orm.Ddl.Table>";

    private const string To = "M:Korda.Orm.DdlOperations.To(Korda.Orm.DdlBuilder{Korda.Orm.Ddl.Alter,Korda.Orm.Ddl.Table},";
    internal static bool NeedsReceivers(string id) => id is SetId or To + "Korda.Orm.SqlName)" or To + "System.String)";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        bool set = method.DocumentationId == SetId;
        string parameter = set ? "Korda.Orm.SqlType`1<!!0>" :
            method.DocumentationId == To + "Korda.Orm.SqlName)" ? "Korda.Orm.SqlName" : "System.String";
        if (!NeedsReceivers(method.DocumentationId) || !method.Assembly.StartsWith("Korda.Orm.Language,", StringComparison.Ordinal) ||
            method.MethodName != (set ? "Set" : "To") || method.DeclaringType != "Korda.Orm.DdlOperations" ||
            method.GenericArity != (set ? 1 : 0) || !method.ParameterTypes.SequenceEqual([Builder, parameter]) ||
            method.ReturnType != Builder || !method.RefKinds.SequenceEqual(["none", "none"]) ||
            row.GetProperty("ReceiverRole").GetString() != "DdlBuilder" || row.GetProperty("OperationId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null)
            throw CatalogValidator.Invalid("The DDL operation requires its exact pending table action.");
        static ReceiverOperation Route(string kind, string operation) => new(kind, operation, operation);
        ImmutableArray<ReceiverOperation> expected = set
            ? [Route("alter-column", "d01.alter-table-alter.set"), Route("change-column", "d01.alter-table-change.set")]
            : [Route("rename-column", "d01.alter-table-rename-column-to.to"),
               Route("rename-constraint", "d01.alter-table-rename-constraint-to.to"),
               Route("rename-index", "d01.alter-table-rename-index-to.to")];
        var actual = row.GetProperty("ReceiverOperations").EnumerateArray().Select(entry =>
        {
            CatalogValidator.Keys(entry, "ReceiverKind", "OperationId", "AvailabilityId");
            return new ReceiverOperation(CatalogValidator.Text(entry.GetProperty("ReceiverKind")),
                CatalogValidator.Text(entry.GetProperty("OperationId")), CatalogValidator.Text(entry.GetProperty("AvailabilityId")));
        });
        if (!actual.SequenceEqual(expected)) throw CatalogValidator.Invalid("Incomplete or mismatched DDL table action receivers.");
        return expected;
    }
}
