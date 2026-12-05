using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ExtendedLiteralCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, TemplateId>? Render, int Captures, string? Error)>();
        void Add<T>(Field<T> field, int captures = 0, [CallerArgumentExpression(nameof(field))] string source = "") =>
            cases.Add((source, profile => SqlRenderer.Render(Sql.Select(field), profile).Id, captures, null));
        void Reject(string source, string code) => cases.Add((source, null, 0, code));

        Add(Sql.Literal('\''));
        Add(Sql.CastNull<int>());
        Add(Sql.CastNull<DateOnly>());
        Add(Sql.CastNullReference<string>());
        Add(Sql.CastNull(SqlTypes.NullableInt64));
        Add(Sql.CastNull(Sql.Literal((int?)42)));
        Reject("Sql.CastNull(SqlTypes.Int32)", "ORMPC008");
        Reject("Sql.CastNull(Sql.Value(opaque))", "ORMPC004");
        Reject("Sql.DefaultValue<int>()", "ORMPC008");
        Reject("Sql.Value(SqlTypes.Int32)", "ORMPC008");
        Add(Sql.Literal(37, SqlTypes.Int32).As("expected"));
        Add(Sql.Value<string?>(null, SqlTypes.NullableText).As("maybe"), 1);
        Add(Sql.Literal(42, Sql.Value(17)));
        Add(Sql.Value(37, Sql.Literal(15)), 1);
        Add(Sql.Value(17, Sql.Value(23)), 1, "Sql.Value(type: Sql.Value(opaque.Length), value: opaque.Length)");
        Add(Sql.Literal("a'b", Sql.Literal("text")));
        Add(Sql.AsciiNullable(Sql.Literal((string?)"A", SqlTypes.NullableText)));
        Add(Sql.AsciiNullable(Sql.Literal((string?)null, SqlTypes.NullableText)));
        Add(Sql.CharLengthNullable(Sql.Value<string?>("ab", SqlTypes.NullableText)), 1);
        Add(Sql.BinaryLengthNullable(Sql.Value<byte[]?>(new byte[] { 8, 9 }, SqlTypes.NullableBinary)), 1);
        Add(Sql.BinaryLengthNullable(Sql.Literal<byte[]?>(null, SqlTypes.NullableBinary)));
        Add(Sql.BinaryLength(Sql.Literal((byte[])new byte[] { 0, 255 }, SqlTypes.Binary)));
        Add(Sql.BinaryLengthNullable(Sql.Literal<byte[]?>(new byte[] { 0, 255 }, SqlTypes.NullableBinary)));
        Add(Sql.BinaryLengthNullable(Sql.Literal<byte[]?>(new byte[2])));
        Reject("Sql.BinaryLength(Sql.Literal(new byte[] { (byte)opaque.Length }, SqlTypes.Binary))", "ORMPC004");
        Reject("Sql.BinaryLength(Sql.Literal(new byte[opaque.Length], SqlTypes.Binary))", "ORMPC004");
        Reject("Sql.BinaryLength(Sql.Literal(new byte[1000000000], SqlTypes.Binary))", "ORMPC010");
        Add(Sql.Literal<string?>(null, Sql.Value<string?>((string?)null)));
        Add(Sql.Value<string?>(null, Sql.Value<string?>((string?)null)), 1);
        Reject("Sql.Literal(opaque.Length, Sql.Literal(17))", "ORMPC004");
        Reject("Sql.Value(4, Identity(Sql.Literal(17)))", "ORMPC004");
        Add(Sql.Param("score", 51), 1);
        Add(Sql.Param("text", "abc", SqlTypes.Text), 1);
        Add(Sql.Param<string?>("optional", null, SqlTypes.NullableText), 1);
        Reject("Sql.Param(opaque, 19)", "ORMPC004");
        Add(Sql.Literal(Sql.Param<int>("score").GetParamName()!));
        Add(Sql.Literal<string?>(Sql.Param<int>().GetParamName()));
        Add(Sql.Literal(Sql.Literal(3).GetParamName(), SqlTypes.NullableText));
        Reject("Sql.Literal(Sql.Literal(3).GetParamName()!, SqlTypes.Text)", "ORMPC008");
        Add(Sql.Literal((int)Sql.Param(SqlTypes.Int32).GetParamMode()));
        Add(Sql.Literal((int)Sql.Param(Sql.Literal(5)).GetParamType()));
        Add(Sql.Literal((int)Sql.Param("score", Sql.Literal(5)).GetParamType()));
        Add(Sql.Literal((int)Sql.Value(37).GetParamMode()));
        Add(Sql.Literal((int)Sql.Literal(37).GetParamType()));
        Add(Sql.Literal((int)Sql.Value(Sql.Param<int>("shared")).GetParamType()));
        Add(Sql.Literal(Sql.Literal(17).IsInline()));
        Add(Sql.Literal(Sql.Value(17).IsInline()), 0, "Sql.Literal(Sql.Value(opaque.Length).IsInline())");
        Add(Sql.Literal(Sql.Param("current", 37).GetBoundParameter().GetParamName()!));
        Add(Sql.Literal(Sql.Param("current", 37, SqlTypes.Int32).GetParamName()!));
        Reject("Sql.Literal(Sql.Literal(17).GetBoundParameter().GetParamName()!)", "ORMPC008");
        Reject("Sql.Literal(Sql.Param<int>(opaque).GetParamName()!)", "ORMPC004");
        Add(Sql.Literal(ulong.MaxValue));
        Add(Sql.Literal((ulong?)17));
        Add(Sql.Literal((ulong?)null));
        Add(Sql.Value(7UL), 1);
        Add(Sql.Value((ulong?)null), 1);
        Add(Sql.Literal(new Guid("967518a5-cf74-431b-a2df-1b7296bd8e74")));
        Add(Sql.Literal((Guid?)Guid.Empty));
        Add(Sql.Literal((Guid?)null));
        Add(Sql.Literal(new DateOnly(day: 29, month: 2, year: 2024)));
        Add(Sql.Literal((DateOnly)new DateOnly(2024, 2, 29), SqlTypes.Date));
        Reject("Sql.Literal((DateOnly)new DateOnly(opaque.Length, 2, 29), SqlTypes.Date)", "ORMPC004");
        Add(Sql.Literal((DateOnly?)new DateOnly(2024, 2, 29)));
        Add(Sql.Literal((DateOnly?)null));
        Add(Sql.Literal(new TimeOnly(8, 7, 6, 543, 210)));
        Add(Sql.Literal((TimeOnly?)new TimeOnly(10L)));
        Add(Sql.Literal((TimeOnly?)null));
        Add(Sql.Literal(new DateTime(2024, 2, 29, 8, 7, 6, DateTimeKind.Unspecified)));
        Add(Sql.Literal((DateTime?)new DateTime(638447044261234560L, DateTimeKind.Unspecified)));
        Add(Sql.Literal((DateTime?)null));
        Add(Sql.Literal(new DateTimeOffset(2024, 2, 29, 8, 7, 6, new TimeSpan(0L))));
        Add(Sql.Literal((DateTimeOffset?)new DateTimeOffset(new DateTime(2024, 2, 29), TimeSpan.Zero)));
        Add(Sql.Literal((DateTimeOffset?)null));
        Add(Sql.Literal(new TimeSpan(-12345670L)));
        Add(Sql.Literal((TimeSpan?)TimeSpan.Zero));
        Add(Sql.Literal((TimeSpan?)null));
        Add(Sql.Literal(new SqlOffsetTime(28561543210000L, -7200)));
        Add(Sql.Literal((SqlOffsetTime?)new SqlOffsetTime(0L, 0)));
        Add(Sql.Literal((SqlOffsetTime?)null));
        Add(Sql.Literal(JsonText.Parse("{\"z\":\"a'b\"}")));
        Add(Sql.Literal(Sql.Json(null)));
        Add(Sql.Literal(Sql.JsonOrNull("[1,\"猫\"]")));
        Add(Sql.Literal((JsonText?)null));
        Add(Sql.Literal(JsonbText.Parse("{\"b\":2,\"a\":1}")));
        Add(Sql.Literal(Sql.Jsonb(null)));
        Add(Sql.Literal(Sql.JsonbOrNull("[true]")));
        Add(Sql.Literal((JsonbText?)null));
        Add(Sql.Literal(SqlXml.ValueOf("<x>q&amp;r</x>")));
        Add(Sql.Literal(SqlXml.OrNull(null)));
        Add(Sql.Value(SqlXml.ValueOf("<node/>")), 1);
        Add(Sql.Value((SqlXml?)null), 1);
        Reject("Sql.LiteralAs(4, StaticConversion<int,int>.Create(\"plus\", SqlTypes.Int32, SqlTypes.Int32, static n => n - 1, static n => n + 1))", "ORMPC004");
        Reject("Sql.Literal(3).WithValue(opaque.Length)", "ORMPC004");
        Reject("Sql.LiteralAs<int>((object)(short)7, SqlTypes.Int32)", "ORMPC008");
        Reject("Sql.LiteralAs((object)opaque, SqlTypes.Text)", "ORMPC004");
        Reject("Korda.Orm.Compilation.CompiledSqlValues.FromCaptured(default(CapturedParameter<int>))", "ORMPC004");
        Reject("Sql.Literal(JsonText.Parse(opaque))", "ORMPC004");
        Reject("Sql.Literal(JsonText.Parse(\"{\"))", "ORMPC008");
        Reject("Sql.Literal(JsonbText.Parse(null!))", "ORMPC004");
        Reject("Sql.Literal(SqlXml.ValueOf(\"" + new string('a', 257) + "\"))", "ORMPC010");
        Reject("Sql.Literal(new DateOnly(2023, 2, 29))", "ORMPC004");
        Reject("Sql.Literal(new DateTimeOffset(2024, 2, 29, 8, 7, 6, new TimeSpan(2, 0, 0)))", "ORMPC008");
        Reject("Sql.Literal(new TimeOnly(1L))", "ORMPC008");
        Reject("Sql.Literal(new Guid(opaque))", "ORMPC004");
        Reject("Sql.Literal(new DateTimeOffset(new DateTime(638447044261234560L, DateTimeKind.Local)))", "ORMPC004");
        Reject("Sql.Literal(new SqlOffsetTime(-1L, 0))", "ORMPC004");
        Reject("Sql.Literal(new Guid(\"" + new string(' ', 270) + "0\"))", "ORMPC010");

        var methods = cases.Select((c, i) => $"object Q{i}(OrmSession s, string opaque) => Sql.Select({c.Source}).First(s);");
        var text = SourceText.From("using System; using Korda.Orm; using Korda.Orm.Execution; class App { static Field<T> Identity<T>(Field<T> f) => f;\n" +
            string.Join("\n", methods) + "\n}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ExtendedLiterals.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        foreach (var profile in profiles)
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default, maxSqlBytes: 256);
            if (sites.Length != cases.Count) throw new InvalidDataException("Missing extended literal sites.");
            var edits = new List<SiteReplacement>();
            foreach (var (sample, site) in cases.Zip(sites))
            {
                if (sample.Error is { } reason)
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != reason)
                        throw new InvalidDataException($"{sample.Source}: expected {reason}, got {site.Diagnostic}.");
                    continue;
                }
                TemplateId expected;
                try { expected = sample.Render!(profile.Profile); }
                catch (KordaOrmException rejection)
                {
                    if (site.Plan is not null || !site.RejectedProfiles.Any(p => p.Reason == rejection.Operation))
                        throw new InvalidDataException($"Ordinary profile rejection differs for {sample.Source} on {profile.Name}: {site.Diagnostic}.", rejection);
                    continue;
                }
                var plan = site.Plan ?? throw new InvalidDataException($"{sample.Source} on {profile.Name}: {site.Diagnostic}.");
                if (plan.Captures.Length != sample.Captures || plan.Variants.Single().Templates.Single().Value.TemplateId != expected)
                    throw new InvalidDataException($"Literal SQL or captures differ for {sample.Source} on {profile.Name}.");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(sample.Source + ": " + diagnostic);
                if (sample.Source.Contains(".GetParam", StringComparison.Ordinal) || sample.Source.Contains(".IsInline", StringComparison.Ordinal))
                {
                    var hit = edit.Replacement.ToString();
                    if (new[] { "GetParam", "GetBoundParameter", "IsInline", "Sql.Value(", "Sql.Param", "Sql.Literal(" }.Any(hit.Contains))
                        throw new InvalidDataException("The compiled metadata inspection constructed a runtime SQL field: " + hit);
                }
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
