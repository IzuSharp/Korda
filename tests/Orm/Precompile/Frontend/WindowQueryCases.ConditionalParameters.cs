using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class WindowQueryCases
{
    internal static void VerifyConditionalParameters(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles) =>
        VerifyExplicitCases(basis, profiles,
        [
            Explicit((o,n,s,l) => Sql.Select(Sql.Literal((int?)null).Coalesce(o))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Literal<string?>(null).CoalesceReference(s))),
            Explicit((o,n,s,l) => Sql.Select(Sql.One().NullIf(o))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Literal((int?)1).NullIf(n))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Literal("a").NullIfReference(s))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(SqlTypes.Int32).When(Sql.True(), o).Else(Sql.Two()))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(SqlTypes.Int32).When(Sql.False(), Sql.One()).Else(o))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).When(Sql.One(), s).Else(Sql.Literal("no")))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).When(o, Sql.Literal("yes")).Else(Sql.Literal("no")))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).When(o, s).Else(Sql.Literal("no"))), combined: true) with { CaptureCount = 0 },
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).When(Sql.Two(), Sql.Literal("yes")).Else(s))),
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).When(match: 1, result: s).Else(Sql.Literal("no"))), combined: true),
            Explicit((o,n,s,l) => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).When(result: "yes", match: o).Else(Sql.Literal("no"))), combined: true)
        ], ["conditional.parameter", "conditional.mixed"]);
}
