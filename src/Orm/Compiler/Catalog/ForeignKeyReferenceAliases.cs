using System.Collections.Immutable;
using System.Text.Json;

namespace Korda.Orm.Compiler.Catalog;

internal static class ForeignKeyReferenceAliases
{
    private const string Method = "M:Korda.Orm.DdlOperations.References``1(Korda.Orm.SqlForeignKey{``0},";
    // Each fixed-degree Java step exposes these same two explicit target-name overloads.
    private static readonly ImmutableArray<string> Steps = [.. Enumerable.Range(1, 22)
        .Select(degree => FormattableString.Invariant($"d07.constraint-foreign-key-references-step{degree}.references"))];

    internal static string? TargetKind(string documentationId) => documentationId switch
    {
        Method + "Korda.Orm.SqlName,Korda.Orm.SqlName[])" => "Korda.Orm.SqlName",
        Method + "System.String,System.String[])" => "System.String",
        _ => null
    };

    internal static ImmutableArray<string> Read(JsonElement row, SignatureIdentity method, bool aliased, string targetKind)
    {
        if (!aliased || method.Assembly != typeof(DdlOperations).Assembly.FullName ||
            method.DeclaringType != "Korda.Orm.DdlOperations" || method.MethodName != "References" ||
            method.GenericArity != 1 || method.ReturnType != "Korda.Orm.SqlConstraint" ||
            !method.ParameterTypes.SequenceEqual(["Korda.Orm.SqlForeignKey`1<!!0>", targetKind, targetKind + "[]"]) ||
            method.RefKinds is not ["none", "none", "none"] ||
            row.GetProperty("ResultRuleId").GetString() != "ddl.foreign-key" ||
            row.GetProperty("OperationId").GetString() != Steps[0] || row.GetProperty("AvailabilityId").GetString() != Steps[0] ||
            !row.GetProperty("SourceAliases").EnumerateArray().Select(CatalogValidator.Text).SequenceEqual(Steps.Skip(1)))
            throw CatalogValidator.Invalid("Invalid source aliases for fixed-degree foreign-key references.");
        return Steps[1..];
    }
}
