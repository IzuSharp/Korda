using System.Collections.Immutable;
using System.Text.Json;

namespace Korda.Orm.Compiler.Catalog;

internal static class RowModelSourceAliases
{
    internal sealed record Route(string Owner, string Method, int Arity, ImmutableArray<string> Parameters, string Result, string Operation, string Rule,
        ImmutableArray<string> Aliases);

    internal static Route? Find(string documentationId) => documentationId switch
    {
        "M:Korda.Orm.ExtendedRowOperations.GetRow``1(Korda.Orm.Field{``0})" =>
            new("Korda.Orm.ExtendedRowOperations", "GetRow", 1, ["Korda.Orm.Field`1<!!0>"], "Korda.Orm.SqlRowOperand", "model.n01.multisetagg.read-row",
                "row.component-list", ["model.n01.rowasfield.read-row"]),
        "M:Korda.Orm.ExtendedRowOperations.GetNullTestRow(Korda.Orm.Condition)" =>
            new("Korda.Orm.ExtendedRowOperations", "GetNullTestRow", 0, ["Korda.Orm.Condition"], "Korda.Orm.SqlRowOperand", "model.n01.rowisnull.read-field",
                "row.component-list", ["model.n01.rowisnotnull.read-field"]),
        "M:Korda.Orm.ExtendedRowOperations.Converse(Korda.Orm.Condition)" =>
            new("Korda.Orm.ExtendedRowOperations", "Converse", 0, ["Korda.Orm.Condition"], "Korda.Orm.Condition", "model.operator-converse", "condition.three-valued",
                ["model.a05.extendedrowoperations.converse", "model.n01.rowge.read-converse", "model.n01.rowgt.read-converse",
                 "model.n01.rowle.read-converse", "model.n01.rowlt.read-converse"]),
        "M:Korda.Orm.AggregateModel.GetAggregateFields``1(Korda.Orm.Field{``0})" =>
            new("Korda.Orm.AggregateModel", "GetAggregateFields", 1, ["Korda.Orm.Field`1<!!0>"],
                "System.Collections.Immutable.ImmutableArray`1<Korda.Orm.SqlFieldOperand>", "model.e07.getAggregateFields",
                "window.closed", ["model.e10.getAggregateFields", "model.n01.multisetagg.read-fields"]),
        "M:Korda.Orm.AggregateModel.WithAggregateFields``1(Korda.Orm.Field{``0},System.Collections.Generic.IEnumerable{Korda.Orm.IField})" =>
            new("Korda.Orm.AggregateModel", "WithAggregateFields", 1, ["Korda.Orm.Field`1<!!0>", "System.Collections.Generic.IEnumerable`1<Korda.Orm.IField>"],
                "Korda.Orm.Field`1<!!0>", "model.e07.withAggregateFields", "window.closed", ["model.e10.withAggregateFields", "model.n01.multisetagg.replace-fields"]),
        _ => null
    };

    internal static ImmutableArray<string> Read(JsonElement row, SignatureIdentity method, bool aliased, Route route)
    {
        if (!aliased || method.Assembly != typeof(ExtendedRowOperations).Assembly.FullName ||
            method.DeclaringType != route.Owner || method.MethodName != route.Method ||
            !method.ParameterTypes.SequenceEqual(route.Parameters) || method.RefKinds.Any(kind => kind != "none") ||
            method.GenericArity != route.Arity || method.ReturnType != route.Result ||
            row.GetProperty("OperationId").GetString() != route.Operation || row.GetProperty("AvailabilityId").GetString() != route.Operation ||
            row.GetProperty("ResultRuleId").GetString() != route.Rule ||
            !row.GetProperty("SourceAliases").EnumerateArray().Select(CatalogValidator.Text).SequenceEqual(route.Aliases))
            throw CatalogValidator.Invalid("Invalid row model source aliases on " + method.DocumentationId);
        return route.Aliases;
    }
}
