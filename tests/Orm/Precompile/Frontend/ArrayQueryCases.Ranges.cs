using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyAdvancedRanges(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var table = Table.Define(Sql.Name("pg_temp", "ranges"));
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.Field(Ranges.Contains(table.Column("r", AdvancedTypeCatalog.Int4Range.Type),
                Sql.Literal(2)))).From(table)),
             Case(() => Sql.Select(Sql.Field(Ranges.Contains(table.Column("r", AdvancedTypeCatalog.Int4Range.Type),
                Sql.Literal((int?)null, SqlTypes.NullableInt32)))).From(table)),
             Case(() => Sql.Select(Sql.Field(Ranges.Contains(table.Column("r", SqlTypes.Nullable(AdvancedTypeCatalog.Int8Range.Type)),
                Sql.Literal(2L)))).From(table)),
             Case(() => Sql.Select(Sql.Field(Ranges.Contains(table.Column("r", SqlTypes.Nullable(AdvancedTypeCatalog.Int8Range.Type)),
                Sql.Literal((long?)2, SqlTypes.NullableInt64)))).From(table))],
            ["advanced.range-membership"], "StoredRangeMembership", declarations: "var table = Table.Define(Sql.Name(\"pg_temp\", \"ranges\"));");

        var range = SqlRange<int>.Empty;
        int? member = 2;
        VerifyCases(basis, [.. profiles.Where(profile => profile.Profile.Family == DatabaseFamily.PostgreSql)],
            [Case(() => Sql.Select(Sql.Field(Ranges.Contains(value: Sql.Value(member, SqlTypes.NullableInt32),
                range: AdvancedTypeCatalog.Int4Range.Value(range)))))],
            [], "CapturedRangeMembership", ", SqlRange<int> range, int? member");
    }
}
