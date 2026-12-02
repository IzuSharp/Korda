using System.Collections.Immutable;
using System.Text.Json;

namespace Korda.Orm.Compiler.Catalog;

internal static class RowModelSourceAliases
{
    internal sealed record Route(string Method, string Parameter, string Result, string Operation, string Rule,
        ImmutableArray<string> Aliases);

    internal static Route? Find(string documentationId) => documentationId switch
    {
        "M:Korda.Orm.ExtendedRowOperations.GetRow``1(Korda.Orm.Field{``0})" =>
            new("GetRow", "Korda.Orm.Field`1<!!0>", "Korda.Orm.SqlRowOperand", "model.n01.multisetagg.read-row",
                "row.component-list", ["model.n01.rowasfield.read-row"]),
        "M:Korda.Orm.ExtendedRowOperations.GetNullTestRow(Korda.Orm.Condition)" =>
            new("GetNullTestRow", "Korda.Orm.Condition", "Korda.Orm.SqlRowOperand", "model.n01.rowisnull.read-field",
                "row.component-list", ["model.n01.rowisnotnull.read-field"]),
        "M:Korda.Orm.ExtendedRowOperations.Converse(Korda.Orm.Condition)" =>
            new("Converse", "Korda.Orm.Condition", "Korda.Orm.Condition", "model.operator-converse", "condition.three-valued",
                ["model.a05.extendedrowoperations.converse", "model.n01.rowge.read-converse", "model.n01.rowgt.read-converse",
                 "model.n01.rowle.read-converse", "model.n01.rowlt.read-converse"]),
        _ => null
    };

    internal static ImmutableArray<string> Read(JsonElement row, SignatureIdentity method, bool aliased, Route route)
    {
        if (!aliased || method.Assembly != typeof(ExtendedRowOperations).Assembly.FullName ||
            method.DeclaringType != "Korda.Orm.ExtendedRowOperations" || method.MethodName != route.Method ||
            method.ParameterTypes is not [var parameter] || parameter != route.Parameter || method.RefKinds is not ["none"] ||
            method.GenericArity != (route.Method == "GetRow" ? 1 : 0) || method.ReturnType != route.Result ||
            row.GetProperty("OperationId").GetString() != route.Operation || row.GetProperty("AvailabilityId").GetString() != route.Operation ||
            row.GetProperty("ResultRuleId").GetString() != route.Rule ||
            !row.GetProperty("SourceAliases").EnumerateArray().Select(CatalogValidator.Text).SequenceEqual(route.Aliases))
            throw CatalogValidator.Invalid("Invalid row model source aliases on " + method.DocumentationId);
        return route.Aliases;
    }
}
