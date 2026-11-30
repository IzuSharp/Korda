using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ScalarExpressionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App
            {
                int Atoms(OrmSession s) => Sql.Select(Sql.BitOr(Sql.BitAnd(Sql.Zero(), Sql.Two()), Sql.BitNot(Sql.Literal<int>(-9)))).First(s);
                int Literals(OrmSession s) => Sql.Select(Sql.BitAnd(Sql.Literal(int.MinValue), Sql.Literal<int>(type: SqlTypes.Int32, value: 3+4))).First(s);
                int Xor(Func<int> a, Func<int> b, OrmSession s) => Sql.Select(Sql.BitXor(right: Sql.Value<int>(b()), left: Sql.Value(a()))).First(s);
                long Added(OrmSession s) => Sql.Select(Sql.One().Add(Sql.Two())).Single(s);
                long Subtracted(Func<int> a, Func<int> b, OrmSession s) => QueryExecutionExtensions.Single(session: s,
                    query: Sql.Select(NumericFields.Subtract(right: b(), left: Sql.Value(a()))));
                long Product(int a, OrmSession s) => Sql.Select(Sql.Literal(10).Multiply(a)).FirstOrDefault(s);
                int Dynamic(int value, OrmSession s) => Sql.Select(Sql.Literal(value)).First(s);
                int Descriptor(SqlType<int> type, OrmSession s) => Sql.Select(Sql.Literal(9, type)).First(s);
                int Application(OrmSession s) => Sql.Select(Sql.BitOr(Make(), Sql.Two())).First(s);
                static Field<int> Make() => Sql.One();
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "IntegerQueries.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        var plans = sites.Take(6).Select(s => s.Plan ?? throw new InvalidOperationException(s.Diagnostic?.Message)).ToArray();
        if (sites.Length != 9 || sites[6].Diagnostic is not { Code: "ORMPC004", Severity: ProtocolSeverity.Error } ||
            sites[7].Diagnostic?.Code != "ORMPC012" || sites[8].Diagnostic?.Code != "ORMPC003")
            throw new InvalidOperationException("An unbounded literal, opaque descriptor or application field escaped the proof.");

        // Reverse named arguments place the right capture first. The template uses the
        // source ordinals assigned by the compiler even when a dialect repeats an operand.
        var right = Sql.Param<int>();
        var left = Sql.Param<int>();
        foreach (var profile in profiles)
        {
            Compare(plans[0], profile, Sql.Select(Sql.BitOr(Sql.BitAnd(Sql.Zero(), Sql.Two()), Sql.BitNot(Sql.Literal<int>(-9)))));
            Compare(plans[1], profile, Sql.Select(Sql.BitAnd(Sql.Literal(int.MinValue), Sql.Literal(7, SqlTypes.Int32))));
            var xor = Sql.Select(Sql.BitXor(right: Sql.Value(right), left: Sql.Value(left)));
            var expected = SqlRenderer.Render(xor, profile.Profile);
            Compare(plans[2], profile, xor);
            var occurrenceIds = expected.Parameters.Select(p => p.Slot == right.Id ? 0 : p.Slot == left.Id ? 1 : -1);
            var map = plans[2].BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap;
            if (!map.Select(m => m.SourceId).SequenceEqual(occurrenceIds))
                throw new InvalidOperationException("Physical XOR parameters lost their original capture on " + profile.Name);
            Compare(plans[3], profile, Sql.Select(Sql.One().Add(Sql.Two())));
            Compare(plans[4], profile, Sql.Select(NumericFields.Subtract(right: 9, left: Sql.Value(13))));
            Compare(plans[5], profile, Sql.Select(Sql.Literal(10).Multiply(6)));
        }

        var subtract = plans[4];
        var outer = subtract.EvaluationGroups.Single(g => g.Operation.BindingId == "arithmetic.subtract");
        var child = subtract.EvaluationGroups.Single(g => g.Operation.BindingId == "atom.a02.value");
        if (subtract.EvaluationSteps[0].Kind != EvaluationStepKind.TerminalArgument ||
            outer.Inputs is not [{ Kind: EvaluationInputKind.RawValue, ParameterOrdinal: 1 } raw,
                { Kind: EvaluationInputKind.NestedResult, ParameterOrdinal: 0 } nested] ||
            nested.NestedGroupId != child.GroupId || child.ParentGroupId != outer.GroupId ||
            subtract.Captures is not [{ Ordinal: 0, ParameterOrdinal: 0 } inner, { Ordinal: 1, ParameterOrdinal: 1 } rhs] ||
            !(raw.EvaluationStepOrdinal < inner.EvaluationStepOrdinal && inner.EvaluationStepOrdinal < rhs.EvaluationStepOrdinal) ||
            text.ToString(raw.SourceSpan) != "b()")
            throw new InvalidOperationException("Numeric raw arguments must be read in C# order and captured after nested field expressions.");
    }

    internal static void Compare<T>(CompiledSitePlan plan, ProfileCandidate profile, Query<T> query)
    {
        var runtime = SqlRenderer.Render(query, profile.Profile);
        var compiled = plan.Variants.Single().Templates[profile.Name];
        if (compiled.TemplateId != runtime.Id || compiled.Sql != runtime.Sql || compiled.Parameters.Length != runtime.Parameters.Length ||
            !compiled.AppliedRuleIds.SequenceEqual(runtime.AppliedRuleIds) ||
            !compiled.Result!.Columns.SequenceEqual(runtime.Result.Columns) || !compiled.Result.Members.SequenceEqual(runtime.Result.Members))
            throw new InvalidOperationException($"The compiler and runtime disagree on {profile.Name}: {compiled.Sql} / {runtime.Sql}");
    }
}
