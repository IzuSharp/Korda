using Korda.Orm;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

internal static class CallerSessionAbiCases
{
    internal static void Verify(CSharpCompilation consumer)
    {
        SqlProfile[] profiles = [SqliteProfile.Create(90) with { MinimumVersion = new(3, 46) }, PostgreSqlProfile.Create(),
            MySqlProfile.Create(2), MariaDbProfile.Create(1)];
        string factories = string.Join(", ", profiles.Select(profile => StaticTemplateEmitter.Profile(profile, providerOwned: true)));
        var generated = CSharpSyntaxTree.ParseText("public static class Candidates { public static Korda.Orm.SqlProfile[] Create() => [" + factories + "]; }");
        var factoriesCompilation = CSharpCompilation.Create("GeneratedProfileCandidates", [generated], consumer.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var emitted = factoriesCompilation.Emit(image);
        if (!emitted.Success) throw new Exception(string.Join("\n", emitted.Diagnostics));
        var create = System.Reflection.Assembly.Load(image.ToArray()).GetType("Candidates")!.GetMethod("Create")!;
        var candidates = create.CreateDelegate<Func<SqlProfile[]>>()();
        for (int i = 0; i < profiles.Length; i++)
            if (!profiles[i].Equals(candidates[i]) || SqlRenderer.Render(Sql.Select(Sql.One()), candidates[i]).Sql !=
                SqlRenderer.Render(Sql.Select(Sql.One()), profiles[i]).Sql)
                throw new Exception("Generated factory did not restore the selected provider and settings.");

        var implementation = typeof(OrmSession).GetMethod("MatchesCompiledProfile", [typeof(OrmSession), typeof(SqlProfile)]);
        if (implementation != null)
        {
            var matches = implementation.CreateDelegate<Func<OrmSession?, SqlProfile, bool>>();
            var sqlite = SqliteProfile.Create(90);
            var otherRules = PostgreSqlProfile.Create() with { Family = sqlite.Family, MinimumVersion = sqlite.MinimumVersion,
                MaximumExclusive = sqlite.MaximumExclusive, Placeholders = sqlite.Placeholders, Settings = sqlite.Settings };
            using var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            var services = new SqliteServices(sqlite, SqliteServices.DefaultCodecs);
            var session = OrmSession.Borrow(connection, sqlite, services);
            var wrong = OrmSession.Borrow(connection, otherRules, services);
            if (!sqlite.Equals(otherRules) || !matches(session, SqliteProfile.Create(90)) || matches(wrong, sqlite) ||
                matches(session, otherRules) || matches(session, SqliteProfile.Create(91)) || matches(null, sqlite))
                throw new Exception("Session dispatch did not distinguish complete metadata and provider rules.");
            session.DisposeAsync().GetAwaiter().GetResult();
            if (!matches(session, sqlite)) throw new Exception("Profile comparison examined admission or disposal.");
        }

        foreach (var (signature, accepted) in new (string, bool)[]
        {
            ("public static bool MatchesCompiledProfile(OrmSession? s, SqlProfile p) => false;", true),
            ("internal static bool MatchesCompiledProfile(OrmSession? s, SqlProfile p) => false;", false),
            ("public bool MatchesCompiledProfile(OrmSession? s, SqlProfile p) => false;", false),
            ("public static bool MatchesCompiledProfile(OrmSession s, SqlProfile p) => false;", false),
            ("public static bool MatchesCompiledProfile(OrmSession? s, object p) => false;", false),
            ("public static bool MatchesCompiledProfile<T>(OrmSession? s, SqlProfile p) => false;", false),
            ("public static bool MatchesCompiledProfile(ref OrmSession? s, SqlProfile p) => false;", false),
            ("public static int MatchesCompiledProfile(OrmSession? s, SqlProfile p) => 0;", false)
        })
        {
            var text = "#nullable enable\nnamespace Korda.Orm.Execution { public sealed class OrmSession { " + signature + " } }";
            var references = consumer.References.Where(reference =>
                consumer.GetAssemblyOrModuleSymbol(reference)?.Name != "Korda.Orm.Execution");
            var abi = CSharpCompilation.Create("Korda.Orm.Execution", [CSharpSyntaxTree.ParseText(text)], references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var error = abi.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
            if (error != null) throw new Exception(error.ToString());
            bool recognized = CallerSessionDispatch.IsAvailable(abi, abi.Assembly, [new("sqlite", SqliteProfile.Create(), "fixture")]);
            if (recognized != accepted) throw new Exception("Incorrect caller session ABI classification: " + signature);
            if (!accepted) continue;

            var sqlite = abi.GetMetadataReference(abi.GetTypeByMetadataName("Korda.Orm.SqliteProfile")!.ContainingAssembly)!;
            var missing = abi.RemoveReferences(sqlite);
            if (CallerSessionDispatch.IsAvailable(missing, missing.Assembly, [new("sqlite", SqliteProfile.Create(), "fixture")]))
                throw new Exception("Cannot emit an inaccessible provider factory.");
        }
    }
}
