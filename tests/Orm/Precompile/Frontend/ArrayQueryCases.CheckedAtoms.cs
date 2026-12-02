using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyCheckedAtoms(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.ValueAs((object)RuntimeElement, SqlTypes.Int32))),
             Case(() => Sql.Select(Sql.ValueAs<string?>(null, SqlTypes.NullableText))),
             Case(() => Sql.Select(Sql.LiteralAs((object)37, SqlTypes.Int32))),
             Case(() => Sql.Select(Sql.LiteralAs<string?>(null, SqlTypes.NullableText))),
             Case(() => Sql.Select(Korda.Orm.Compilation.CompiledSqlValues.FromCaptured(ParameterCapture.Capture(SqlTypes.Int32, RuntimeElement))))],
            ["atom.erased-literal", "atom.erased-value", "atom.frozen-value"], "FrozenAndErasedAtoms", ", int RuntimeElement");
        var retained = Case(() => Sql.Select(Korda.Orm.Compilation.CompiledSqlValues.FromCaptured(ParameterCapture.Capture(SqlTypes.Int32, RuntimeElement))));
        var use = retained with { Source = "Sql.Select(Korda.Orm.Compilation.CompiledSqlValues.FromCaptured(in captured))" };
        VerifyCases(basis, profiles, [use], [], "RetainedFrozenAtom", ", int RuntimeElement",
            declarations: "var captured=ParameterCapture.Capture(SqlTypes.Int32,RuntimeElement);");
    }
}
