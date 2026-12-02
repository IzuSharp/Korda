using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class StructuralDdlCases
{
    internal static void VerifyTypedAtoms(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyFixtures(basis, profiles, [
            Case(() => Sql.CreateDomain("positive_count").As(SqlTypes.Int32).Constraints(
                Sql.Check(Sql.Value<int>().Gt(Sql.Literal(0)))).ToCommand()),
            Case(() => Sql.CreateDomain("bounded_count").As(SqlTypes.Int64).Constraints(
                Sql.Check(Sql.Value(SqlTypes.Int64).Lt(Sql.Literal(100L)))).ToCommand())
        ]);

        const string setup = "var t=Table.Define(Sql.Name(\"default_values\")); var amount=t.Column(\"amount\",SqlTypes.Int32);";
        KeyedTargetCases.VerifyAvailableTemplates(basis, profiles, "TypedDefaultValues", [
            (setup, "Sql.InsertInto(t).Set(amount,Sql.DefaultValue<int>()).AsInsert()"),
            (setup, "Sql.InsertInto(t).Set(amount,Sql.DefaultValue(SqlTypes.Int32)).AsInsert()"),
            (setup, "Sql.Update(t).Set(amount,Sql.DefaultValue(amount)).AllRows()")
        ]);
    }
}
