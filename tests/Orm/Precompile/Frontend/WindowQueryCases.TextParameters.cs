using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class WindowQueryCases
{
    internal static void VerifyTextParameters(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles) =>
        VerifyExplicitCases(basis, profiles,
        [
            Explicit((o,n,s,l) => Sql.Select(TextFields.Concat(Sql.Literal("prefix"), s))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Field(TextFields.Like(Sql.Literal("a_b"), s, '!')))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Field(TextFields.NotLike(Sql.Literal("a_b"), s, '!'))), combined: true) with { CaptureCount = 0 },
            Nullable(p => Sql.Select(TextFields.ConcatNullable(Sql.Literal<string?>(null), p))),
            Nullable(p => Sql.Select(Sql.Field(TextFields.LikeNullable(Sql.Literal<string?>("ab"), p, '!')))),
            Nullable(p => Sql.Select(Sql.Field(TextFields.NotLikeNullable(Sql.Literal<string?>(null), p, '!'))), combined: true)
        ], ["text.parameter"]);

    private static ExplicitCase Nullable<T>(Func<Param<string?>, Query<T>> query, bool combined = false,
        [CallerArgumentExpression(nameof(query))] string source = "") =>
        new(source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(), profile =>
        {
            var parameter = Sql.Param("pattern", SqlTypes.NullableText);
            var t = SqlRenderer.Render(query(parameter), profile);
            return (new(t.Id, t.Sql, t.Result, t.AppliedRuleIds, t.Parameters, t.ListParameters),
                t.Parameters.Select(p => p.Slot == parameter.Id ? "p" : throw new InvalidDataException("Unexpected text slot.")).ToArray());
        }, combined, "var p = Sql.Param(\"pattern\", SqlTypes.NullableText);", 0);
}
