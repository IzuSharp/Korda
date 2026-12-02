using System.Collections.Immutable;
using System.Text.Json;

namespace Korda.Orm.Compiler.Catalog;

internal static class QualifiedRecordOriginBinding
{
    // The pinned Java interfaces name the same immutable declaration on the Korda receiver.
    internal static ImmutableArray<string> Read(JsonElement row, SignatureIdentity method, bool aliased)
    {
        var expected = method.DocumentationId switch
        {
            "M:Korda.Orm.SqlCompositeConstructor`1.get_Declaration" =>
                ("model.n04.udtconstructor.read-udt", "model.n04.udtrecord.read-udt", "Korda.Orm.SqlComposite`1<!0>"),
            "M:Korda.Orm.SqlTableRecord`1.get_Table" =>
                ("model.n04.tablerecord.read-gettable", "model.n04.qualifiedrecord.read-getqualifier", "Korda.Orm.TableLike"),
            _ => default
        };
        if (expected.Item1 is null && !aliased) return [];
        if (!aliased || expected.Item1 is null || method.Assembly != typeof(SqlTableRecord<>).Assembly.FullName ||
            method.ParameterTypes.Length != 0 || method.GenericArity != 0 || method.ReturnType != expected.Item3 ||
            row.GetProperty("OperationId").GetString() != expected.Item1 || row.GetProperty("AvailabilityId").GetString() != expected.Item1 ||
            row.GetProperty("ResultRuleId").GetString() != "composite.record-origin" ||
            row.GetProperty("SourceAliases").EnumerateArray().Select(CatalogValidator.Text).ToArray() is not [var alias] || alias != expected.Item2)
            throw CatalogValidator.Invalid("Invalid source aliases for a qualified record origin.");
        return [alias];
    }
}
