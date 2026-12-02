using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    private static SqlFunctionSignature<int> RoutinePair =>
        new(Sql.Name("routine_pair"), SqlTypes.Int32, "fixture.routine-pair", RoutineVolatility.Volatile,
            SqlTypes.Int32.Descriptor, SqlTypes.Int32.Descriptor);

    internal static void VerifyRoutines(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyRoutineProfileIdentity(profiles);
        VerifyRoutineBoundaries(basis, profiles);
        ArrayCase[] cases =
        [
            Case(() => Sql.Select(Sql.Function(RoutinePair, Sql.One(), Sql.Two()).GetFunctionArguments()[1].AsField(SqlTypes.Int32))),
            Case(() => Sql.Select(Sql.Function("routine_pair", RoutinePair, Sql.One(), Sql.Two()).GetFunctionArguments()[0].AsField(SqlTypes.Int32))),
            Case(() => Sql.Select(Sql.Function(Sql.Name("routine_pair"), RoutinePair, Sql.One(), Sql.Two()).GetFunctionArguments()[1].AsField(SqlTypes.Int32))),
            Case(() => Sql.Select(Sql.Function("routine_pair", RoutinePair, (IEnumerable<IField>)[Sql.One(), Sql.Two()]).GetFunctionArguments()[1].AsField(SqlTypes.Int32))),
            Case(() => Sql.Select(Sql.Function(Sql.Name("routine_pair"), RoutinePair, (IEnumerable<IField>)[Sql.One(), Sql.Two()]).GetFunctionArguments()[0].AsField(SqlTypes.Int32))),
            Case(() => Sql.Select(Sql.Literal(Sql.Function(RoutinePair, Sql.Aggregate(RoutinePair, Sql.One(), Sql.Two()), Sql.One()).GetFunctionArguments().Length))),
            Case(() => Sql.Select(Sql.Literal(Sql.Function(RoutinePair, Sql.Aggregate("routine_pair", RoutinePair, Sql.One(), Sql.Two()), Sql.One()).GetFunctionArguments().Length))),
            Case(() => Sql.Select(Sql.Literal(Sql.Function(RoutinePair, Sql.Aggregate(Sql.Name("routine_pair"), RoutinePair, Sql.One(), Sql.Two()), Sql.One()).GetFunctionArguments().Length))),
            Case(() => Sql.Select(Sql.Literal(Sql.Function(RoutinePair, Sql.AggregateDistinct(RoutinePair, Sql.One(), Sql.Two()), Sql.One()).GetFunctionArguments().Length))),
            Case(() => Sql.Select(Sql.Literal(Sql.Function(RoutinePair, Sql.AggregateDistinct("routine_pair", RoutinePair, Sql.One(), Sql.Two()), Sql.One()).GetFunctionArguments().Length))),
            Case(() => Sql.Select(Sql.Literal(Sql.Function(RoutinePair, Sql.AggregateDistinct(Sql.Name("routine_pair"), RoutinePair, Sql.One(), Sql.Two()), Sql.One()).GetFunctionArguments().Length))),
        ];
        const string declaration = "new SqlFunctionSignature<int>(Sql.Name(\"routine_pair\"), SqlTypes.Int32, \"fixture.routine-pair\", RoutineVolatility.Volatile, SqlTypes.Int32.Descriptor, SqlTypes.Int32.Descriptor)";
        VerifyCases(basis, profiles, cases.Select(c => c with { Source = c.Source.Replace(nameof(RoutinePair), declaration, StringComparison.Ordinal) }),
            ["routine.closed", "routine.arguments"], "DeclaredRoutines");
        var registered = profiles.Select(p => p with { Name = p.Name + "-native",
            Profile = p.Profile.WithScalarRoutine(RoutinePair).WithAggregateRoutine(RoutinePair, allowDistinct: true) });
        ArrayCase[] calls =
        [
            Case(() => Sql.Select(Sql.Function(RoutinePair, Sql.One(), Sql.Two()))),
            Case(() => Sql.Select(Sql.Aggregate(RoutinePair, Sql.One(), Sql.Two()))),
            Case(() => Sql.Select(Sql.AggregateDistinct(RoutinePair, Sql.One(), Sql.Two()))),
        ];
        VerifyCases(basis, [.. profiles, .. registered],
            calls.Select(c => c with { Source = c.Source.Replace(nameof(RoutinePair), declaration, StringComparison.Ordinal) }),
            [], "NativeRoutineProfiles");
        var physical = Case(() => Sql.Select(Sql.Aggregate(RoutinePair, Sql.One(), Sql.Two())).From(Table.Define(Sql.Name("routine_input"))));
        VerifyCases(basis, [.. registered], [physical with { Source = physical.Source.Replace(nameof(RoutinePair), declaration, StringComparison.Ordinal) }],
            [], "RoutineTableInput");
        var raw = Case(() => Sql.Select(Sql.Function(RoutinePair, Sql.Value(3), Sql.Value(7))));
        VerifyCases(basis, [.. registered], [raw with { Source = raw.Source.Replace(nameof(RoutinePair), declaration, StringComparison.Ordinal)
            .Replace("Sql.Value(3)", "Sql.Value(left())", StringComparison.Ordinal).Replace("Sql.Value(7)", "Sql.Value(right())", StringComparison.Ordinal) }],
            [], "OrderedRoutineInputs", ", System.Func<int> left, System.Func<int> right");
    }
}
