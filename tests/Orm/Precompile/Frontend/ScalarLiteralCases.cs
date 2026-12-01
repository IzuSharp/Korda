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

internal static class ScalarLiteralCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        IntegerLiteralCases.Verify(basis, profiles);
        ScalarConversionCases.Verify(basis, profiles);
        TextPatternCases.Verify(basis, profiles);
        ConditionalFunctionCases.Verify(basis, profiles);
        StagedCaseCases.Verify(basis, profiles);
        TypeInspectionCases.Verify(basis, profiles);
        IdentifierInspectionCases.Verify(basis, profiles);
        CteDeclarationCases.Verify(basis, profiles);
        WithClauseListCases.Verify(basis, profiles);
        RecordShapeCases.Verify(basis, profiles);
        RetainedTableCases.Verify(basis, profiles);
        ConstraintModelCases.Verify(basis, profiles);
        ForeignKeyMetadataCases.Verify(basis, profiles);
        CteMutationMetadataCases.Verify(basis, profiles);
        KeyedCommandCases.Verify(basis, profiles);
        KeyedTargetCases.Verify(basis, profiles);
        InsertRowCases.Verify(basis, profiles);
        InsertConflictModelCases.Verify(basis, profiles);
        InsertAssignmentCases.Verify(basis, profiles);
        MutationPredicateCases.Verify(basis, profiles);
        GuardedWriteCases.Verify(basis, profiles);
        MutationModelSourceCases.Verify(basis, profiles);
        MergeModelCases.Verify(basis, profiles);
        ColumnDeclarationCases.Verify(basis, profiles);
        FixedCteProjectionCases.Verify(basis, profiles);
        BooleanPredicateCases.Verify(basis, profiles);
        DeclaredPredicateCases.Verify(basis, profiles);
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System.Data.Common;
            static class App {
                static object Wide(OrmSession s) => Sql.Select(Sql.Literal<long>(-9000000001L)).First(s);
                static object Flag(OrmSession s) => Sql.Select(Sql.Literal(true)).First(s);
                static object Text(OrmSession s) => Sql.Select(Sql.Upper(Sql.Literal(type: SqlTypes.Text, value: "a'λ"))).First(s);
                static object Approx(OrmSession s) => Sql.Select(Sql.Literal(-0d)).First(s);
                static object Money(OrmSession s) => Sql.Select(Sql.Literal(3.50m)).First(s);
                static object Dynamic(string x, OrmSession s) => Sql.Select(Sql.Literal(x)).First(s);
                static object RequiredNull(OrmSession s) => Sql.Select(Sql.Literal((string)null!)).First(s);
                static object NonFinite(OrmSession s) => Sql.Select(Sql.Literal(double.NaN)).First(s);
                [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["limited"])]
                static object Limited(int x, OrmSession s) => Sql.Select(Sql.BitXor(Sql.Value(x), Sql.Value(x))).First(s);
                static object Inferred(int x, OrmSession s) => Sql.Select(Sql.BitXor(Sql.Value(x), Sql.Value(x))).First(s);
                static object Known(DbConnection c, ProviderServices p) {
                    var profile = SqliteProfile.Create(2);
                    var session = OrmSession.Borrow(c, profile, p);
                    return Sql.Select(Sql.BitXor(Sql.Value(1), Sql.Value(2))).First(session);
                }
                static object Reassigned(DbConnection c, ProviderServices p, OrmSession other) {
                    var session = OrmSession.Borrow(c, SqliteProfile.Create(2), p);
                    session = other;
                    return Sql.Select(Sql.BitXor(Sql.Value(1), Sql.Value(2))).First(session);
                }
                static object Explicit(OrmSession session, ParameterValues values) {
                    var slot = Sql.Param("handle", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.BitXor(Sql.Value(slot), Sql.Value(slot))), SqliteProfile.Create(2))
                        .Bind(values).First(session);
                }
                static object RunLimit(OrmSession session, ParameterValues values, int n) {
                    var slot = Sql.Param("handle", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.BitXor(Sql.Value(slot), Sql.Value(slot))), SqliteProfile.Create(n))
                        .Bind(values).First(session);
                }
                static object Signed(OrmSession s) => Sql.Select(Sql.Literal(sbyte.MinValue)).First(s);
                static object Byte(OrmSession s) => Sql.Select(Sql.Literal(byte.MaxValue)).First(s);
                static object Short(OrmSession s) => Sql.Select(Sql.Literal(short.MinValue)).First(s);
                static object UShort(OrmSession s) => Sql.Select(Sql.Literal(ushort.MaxValue)).First(s);
                static object UInt(OrmSession s) => Sql.Select(Sql.Literal(uint.MaxValue)).First(s);
                static object DynamicShort(short n, OrmSession s) => Sql.Select(Sql.Literal(n)).First(s);
                static object NullSigned(OrmSession s) => Sql.Select(Sql.Literal((sbyte?)null)).First(s);
                static object NullByte(OrmSession s) => Sql.Select(Sql.Literal((byte?)null)).First(s);
                static object NullShort(OrmSession s) => Sql.Select(Sql.Literal((short?)null)).First(s);
                static object NullUShort(OrmSession s) => Sql.Select(Sql.Literal((ushort?)null)).First(s);
                static object NullUInt(OrmSession s) => Sql.Select(Sql.Literal((uint?)null)).First(s);
                static object LiftedByte(OrmSession s) => Sql.Select(Sql.Literal((byte?)byte.MaxValue)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Literals.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        profiles = profiles.Add(new("limited", SqliteProfile.Create(1), "fixture"));
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default)
            .Where(s => s.Site.TerminalSymbolId.Contains(".First``1(", StringComparison.Ordinal)).ToArray();
        if (sites.Length != 26) throw new InvalidOperationException("Wrong structural literal site inventory.");
        Compare(sites[0], Sql.Select(Sql.Literal(-9000000001L)), profiles);
        Compare(sites[1], Sql.Select(Sql.Literal(true)), profiles);
        Compare(sites[2], Sql.Select(Sql.Upper(Sql.Literal("a'λ"))), profiles);
        Compare(sites[3], Sql.Select(Sql.Literal(-0d)), profiles);
        Compare(sites[4], Sql.Select(Sql.Literal(3.50m)), profiles);
        Compare(sites[14], Sql.Select(Sql.Literal(sbyte.MinValue)), profiles);
        Compare(sites[15], Sql.Select(Sql.Literal(byte.MaxValue)), profiles);
        Compare(sites[16], Sql.Select(Sql.Literal(short.MinValue)), profiles);
        Compare(sites[17], Sql.Select(Sql.Literal(ushort.MaxValue)), profiles);
        Compare(sites[18], Sql.Select(Sql.Literal(uint.MaxValue)), profiles);
        if (sites[19].Diagnostic?.Code != "ORMPC004") throw new InvalidOperationException("A runtime Int16 became a structural constant.");
        Compare(sites[20], Sql.Select(Sql.Literal((sbyte?)null)), profiles);
        Compare(sites[21], Sql.Select(Sql.Literal((byte?)null)), profiles);
        Compare(sites[22], Sql.Select(Sql.Literal((short?)null)), profiles);
        Compare(sites[23], Sql.Select(Sql.Literal((ushort?)null)), profiles);
        Compare(sites[24], Sql.Select(Sql.Literal((uint?)null)), profiles);
        Compare(sites[25], Sql.Select(Sql.Literal((byte?)byte.MaxValue)), profiles);
        const string limit = "render.parameter-limit";
        if (!sites[4].RejectedProfiles.IsEmpty || sites[5].Diagnostic?.Code != "ORMPC004" ||
            sites[6].Diagnostic is not { Code: "ORMPC008", Severity: ProtocolSeverity.Error } ||
            sites[7].Diagnostic?.Code != "ORMPC027" || sites[7].RejectedProfiles.Length != profiles.Length ||
            sites[8].Diagnostic is not { Code: "ORMPC009", Severity: ProtocolSeverity.Error } ||
            sites[8].RejectedProfiles is not [{ Candidate.Name: "limited", Reason: limit }] ||
            sites[9].Plan?.Variants.Single().Templates.Count != profiles.Length - 1 ||
            sites[9].RejectedProfiles is not [{ Candidate.Name: "limited", Reason: limit }] ||
            sites[10].Diagnostic is not { Code: "ORMPC009", Severity: ProtocolSeverity.Error } ||
            !sites[10].RejectedProfiles.Any(r => r.Candidate.Provenance == "session" && r.Reason == limit) ||
            sites[11].Plan?.ProfileCandidates.Length != profiles.Length - 1 ||
            sites[12].Diagnostic is not { Code: "ORMPC009", Severity: ProtocolSeverity.Error } ||
            !sites[12].RejectedProfiles.Any(r => r.Candidate.Provenance == "render" && r.Reason == limit) ||
            sites[13].Plan?.ExplicitScalar is null || sites[13].RejectedProfiles is not [{ Candidate.Name: "limited", Reason: limit }])
            throw new InvalidOperationException(string.Join("; ", sites.Select((s,i) =>
                $"{i}: {s.Diagnostic?.Code}/{s.Plan?.ProfileCandidates.Length} [{string.Join(',', s.RejectedProfiles.Select(r => r.Reason))}]")));

        static void Compare<T>(FrontendSite site, Query<T> query, ImmutableArray<ProfileCandidate> compatible)
        {
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            var variant = plan.Variants.Single();
            if (!plan.Captures.IsEmpty || variant.Templates.Count != compatible.Length ||
                !plan.ProfileCandidates.Select(c => c.Name).SequenceEqual(compatible.Select(c => c.Name)))
                throw new InvalidOperationException("A literal became a capture or acquired an incompatible profile.");
            foreach (var profile in compatible)
            {
                var runtime = SqlRenderer.Render(query, profile.Profile);
                var result = variant.Templates[profile.Name];
                if (result.TemplateId != runtime.Id || result.Sql != runtime.Sql || !result.Parameters.IsEmpty)
                    throw new InvalidOperationException("Structural literal differs from the runtime renderer on " + profile.Name);
            }
        }
    }
}
