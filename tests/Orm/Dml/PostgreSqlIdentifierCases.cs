using System.Collections.Immutable;
using Korda.Orm;

internal static partial class Program
{
    private static void PostgreSqlIdentifiers()
    {
        var standard = new SqlProfile(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0), PlaceholderStyle.Numbered,
            ImmutableDictionary<string, string>.Empty.Add("standard_conforming_strings", "on").Add("max_parameters", "65535"));
        var latin = standard with { Settings = standard.Settings.Add("max_identifier_length", "63").Add("server_encoding", "LATIN1") };
        var wider = standard with { Settings = standard.Settings.Add("max_identifier_length", "127").Add("server_encoding", "UTF8") };
        var prefix = new string('x', 61) + "é";
        var table = Table.Define(new(["t"]), [new([prefix], true, true)]);
        var a = table.Column(prefix + "a", SqlTypes.Int64);
        var b = table.Column(prefix + "b", SqlTypes.Int64);
        var value = Sql.Literal(1L, SqlTypes.Int64);
        Mutation[] mutations =
        [
            Sql.InsertInto(table, a, b).Values(value, value),
            Sql.Update(table).Set(a, value).Set(b, value).AllRows()
        ];
        foreach (var statement in mutations)
        {
            Fails("KORM-QUERY-002", () => DmlValidator.ValidateProfile(statement.Node, standard));
            DmlValidator.ValidateProfile(statement.Node, latin);
            DmlValidator.ValidateProfile(statement.Node, wider);
        }
        DmlValidator.ValidateProfile(Sql.InsertInto(table, a).Values(value).Node, standard);
        DmlValidator.ValidateProfile(Sql.InsertInto(table, a).Values(value).OnConflict(a).DoNothing().Node, standard);
        Fails("KORM-DIALECT-004", () =>
            DmlValidator.ValidateProfile(Sql.InsertInto(table, a).Values(value).OnConflict(a).DoNothing().Node, latin));
        var duplicateSet = Sql.InsertInto(table, a).Values(value).OnConflict(a).DoUpdate(Sql.Set(a, value), Sql.Set(b, value));
        Fails("KORM-QUERY-002", () => DmlValidator.ValidateProfile(duplicateSet.Node, standard));

        var boundary = table.Column(new string('x', 62), SqlTypes.Int64);
        var cut = table.Column(new string('x', 62) + "💠", SqlTypes.Int64);
        Fails("KORM-QUERY-002", () => DmlValidator.ValidateProfile(Sql.Update(table).Set(boundary, value).Set(cut, value).AllRows().Node, standard));
        var other = table.Column("y", SqlTypes.Int64);
        var unverified = standard with { Settings = ImmutableDictionary<string, string>.Empty };
        DmlValidator.ValidateProfile(Sql.Update(table).Set(a, value).Set(other, value).AllRows().Node, unverified);
        Unresolved(mutations[0], unverified, "Insert.Columns",
            "Profile setting 'max_identifier_length' must be 'a positive byte limit paired with the database encoding'.");
        var unresolved = standard with { Settings = standard.Settings.Add("max_identifier_length", "63").Add("server_encoding", "EUC_JP") };
        const string encodingMessage = "Profile setting 'server_encoding' must be 'UTF8 or LATIN1'.";
        Unresolved(mutations[0], unresolved, "Insert.Columns", encodingMessage);
        Unresolved(mutations[1], unresolved, "Update.Assignments", encodingMessage);
        Unresolved(duplicateSet, unresolved, "Insert.Conflict.Assignments", encodingMessage);
        Unresolved(Sql.InsertInto(table, a).Values(value).OnConflict(a).DoNothing(), unresolved,
            "Insert.Conflict.Target", encodingMessage);

        var clipped = new string('z', 63);
        var first = table.Column(clipped + "a", SqlTypes.Int64);
        var second = table.Column(clipped + "b", SqlTypes.Int64);
        foreach (var columns in new IField[][] { [a, b, first, second], [first, second, a, b] })
        {
            var duplicates = Sql.InsertInto(table, columns).Values(value, value, value, value);
            Fails("KORM-QUERY-002", () => DmlValidator.ValidateProfile(duplicates.Node, unresolved));
        }

        var declared = Table.Define(new(["named"]), [new([prefix + "b"], false, true), new([prefix + "a"], false, true)]);
        var exact = declared.Column(prefix + "a", SqlTypes.Int64);
        var proven = Sql.InsertInto(declared, exact).Values(value).OnConflict(exact).DoNothing();
        DmlValidator.ValidateProfile(proven.Node, unresolved);

        var composite = Table.Define(new(["composite"]), [new([prefix + "b", "other"], false, true)]);
        var single = composite.Column(prefix + "a", SqlTypes.Int64);
        Fails("KORM-DIALECT-004", () => DmlValidator.ValidateProfile(
            Sql.InsertInto(composite, single).Values(value).OnConflict(single).DoNothing().Node, unresolved));

        string knownPrefix = new string('x', 63);
        var ambiguous = new string('x', 62) + "é";
        var guarded = Table.Define(new(["guarded"]), [new([ambiguous], true, true),
            new([knownPrefix + "b"], false, true), new(["id"], false, true)]);
        var inserted = guarded.Column(knownPrefix + "a", SqlTypes.Int64);
        var score = guarded.Column("score", SqlTypes.Int64);
        var conflict = Sql.InsertInto(guarded, inserted, score).Values(value, value)
            .OnConflict(guarded.Column("id", SqlTypes.Int64)).BeginUpdate();
        var omitted = (InsertNode)DmlValidator.ValidateProfile(conflict.SetNonKeyToExcluded().AsInsert().Node, unresolved);
        Check(omitted.Conflict!.Assignments.Select(a => a.Target.Name.Segments[0]).SequenceEqual(["score"]),
            "A later physical key match protects the incoming assignment.");
        Unresolved(conflict.SetNonPrimaryKeyToExcluded().AsInsert(), unresolved, "Insert.Conflict.Assignments", encodingMessage);

        static void Unresolved(Mutation mutation, SqlProfile profile, string path, string message)
        {
            try { DmlValidator.ValidateProfile(mutation.Node, profile); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-003" && error.Operation == "IdentifierLength" &&
                error.Profile == profile && error.ExpressionPath == path && error.Message == message) { return; }
            throw new Exception($"Expected the PostgreSQL identifier diagnostic at {path}.");
        }
    }
}
