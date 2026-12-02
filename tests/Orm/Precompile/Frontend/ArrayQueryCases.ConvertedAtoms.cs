using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyConvertedAtoms(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.Value(RuntimeElement).WithValue(73))),
             Case(() => Sql.Select(Sql.Literal(4).WithValue(77))),
             Case(() => Sql.Select(Sql.ValueAs(RuntimeElement, StaticConversion<int,int>.Create("increment", SqlTypes.Int32, SqlTypes.Int32, static n => n - 1, static n => n + 1)))),
             Case(() => Sql.Select(Sql.LiteralAs(47, StaticConversion<int,int>.Create("identity", SqlTypes.Int32, SqlTypes.Int32, static n => n, static n => n)))),
             Case(() => Sql.Select(Sql.Value(RuntimeElement).WithConvertedValue(8, StaticConversion<int,int>.Create("increment", SqlTypes.Int32, SqlTypes.Int32, static n => n - 1, static n => n + 1)))),
             Case(() => Sql.Select(Sql.Literal(3).WithConvertedValue(8, StaticConversion<int,int>.Create("identity", SqlTypes.Int32, SqlTypes.Int32, static n => n, static n => n))))],
            ["atom.replaced-value", "atom.replaced-converted", "atom.converted-value", "atom.converted-literal"], "ConvertedAtoms", ", int RuntimeElement");
    }
}
