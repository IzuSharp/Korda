using Korda.Orm;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Schema;

internal static class ProfileCases
{
    internal static void Verify(CompiledSchemaModel source, CompiledSchemaModel reference)
    {
        static SchemaProfile Facts(SqlProfile p, string id, string version) =>
            new(id, p.Family.ToString(), version, [.. p.Settings.Select(s => new SchemaSetting(s.Key, s.Value))]);
        var pg = PostgreSqlProfile.Create();
        var sqlite = SqliteProfile.Create(743);
        var mysql = MySqlProfile.Create(1);
        var maria = MariaDbProfile.Create(2);
        var pgFacts = Facts(pg, "postgres-18", "18.7 (distribution build)");
        var sqliteFacts = Facts(sqlite, "sqlite-3.45", "3.45");
        var mysqlFacts = Facts(mysql, "mysql-8.4", "8.4.2-commercial");
        var mariaFacts = Facts(maria, "mariadb-11.8", "11.8.6-MariaDB");
        foreach (var (facts, expected, below, inside, style) in new[] {
            (pgFacts, pg, "17.99.99", "18.99.99+package", PlaceholderStyle.Numbered),
            (sqliteFacts, sqlite, "3.44.99", "3.99.99", PlaceholderStyle.Named),
            (mysqlFacts, mysql, "8.3.99", "8.4.99-commercial", PlaceholderStyle.Named),
            (mariaFacts, maria, "11.7.99", "11.8.99 distribution", PlaceholderStyle.Named) })
        {
            foreach (var version in new[] { facts.ServerVersion, expected.MinimumVersion.ToString(2), inside })
            {
                var inferred = ProfileResolver.Infer(facts with { ServerVersion = version });
                if (inferred != expected || inferred!.MinimumVersion != expected.MinimumVersion ||
                    inferred.MaximumExclusive != expected.MaximumExclusive || inferred.Placeholders != style ||
                    !inferred.Settings.OrderBy(p => p.Key).SequenceEqual(expected.Settings.OrderBy(p => p.Key)))
                    throw new Exception($"Inferred {expected.Family} {version} changed the factory interval, placeholders or settings.");
            }
            foreach (var version in new[] { below, expected.MaximumExclusive.ToString(2), inside + "\ninvalid" })
                if (ProfileResolver.Infer(facts with { ServerVersion = version }) is not null)
                    throw new Exception($"Unsupported {expected.Family} server version: {version}");
        }
        foreach (var facts in new[]
        {
            pgFacts with { ServerVersion = "19.0" }, pgFacts with { ServerVersion = "18.7beta" },
            pgFacts with { ServerVersion = "18.7.2.1" }, sqliteFacts with { ServerVersion = "3.44.99" },
            mysqlFacts with { ServerVersion = "8.5.0" }, mariaFacts with { ServerVersion = "11.9" },
            mysqlFacts with { Settings = [.. mysqlFacts.Settings.Where(s => s.Name != "lower_case_table_names")] },
            mariaFacts with { Settings = [.. mariaFacts.Settings, new("unknown_setting", "1")] }
        })
            if (ProfileResolver.Infer(facts) is not null)
                throw new Exception($"Accepted unsupported or incomplete schema facts for {facts.Family}.");

        CompiledSchemaModel With(CompiledSchemaModel model, SchemaProfile p) =>
            model with { Snapshot = model.Snapshot with { Profile = p } };
        var same = ProfileResolver.FromSchemas([With(source, pgFacts), With(reference, pgFacts with { ServerVersion = "18.5" })]);
        if (same.Length != 1 || same[0].Profile != pg)
            throw new Exception("Content-equal source and referenced schemas must yield one canonical candidate.");
        var conflict = ProfileResolver.FromSchemas([With(source, mysqlFacts), With(reference, Facts(MySqlProfile.Create(2), "mysql-8.4", "8.4"))]);
        if (!conflict.IsEmpty) throw new Exception("Conflicting schema settings selected an arbitrary profile.");
    }
}
