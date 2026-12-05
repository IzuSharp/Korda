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
        Fails("KORM-DIALECT-003", () => DmlValidator.ValidateProfile(mutations[0].Node, unverified));
        var unresolved = standard with { Settings = standard.Settings.Add("max_identifier_length", "63").Add("server_encoding", "EUC_JP") };
        Fails("KORM-DIALECT-003", () => DmlValidator.ValidateProfile(mutations[0].Node, unresolved));

        var declared = Table.Define(new(["named"]), [new([prefix + "b"], false, true), new([prefix + "a"], false, true)]);
        var exact = declared.Column(prefix + "a", SqlTypes.Int64);
        var proven = Sql.InsertInto(declared, exact).Values(value).OnConflict(exact).DoNothing();
        DmlValidator.ValidateProfile(proven.Node, unresolved);

        var composite = Table.Define(new(["composite"]), [new([prefix + "b", "other"], false, true)]);
        var single = composite.Column(prefix + "a", SqlTypes.Int64);
        Fails("KORM-DIALECT-004", () => DmlValidator.ValidateProfile(
            Sql.InsertInto(composite, single).Values(value).OnConflict(single).DoNothing().Node, unresolved));
    }
}
