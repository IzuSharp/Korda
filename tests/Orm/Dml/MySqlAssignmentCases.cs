using System.Buffers.Binary;
using System.Security.Cryptography;
using Korda.Orm;

internal static partial class Program
{
    private static void AssignmentNames()
    {
        var original = Sql.Update(Users);
        foreach (var (written, read, mysql, maria) in new[] {
            ("score", "SCORE", true, true), ("café", "CAFÉ", true, true), ("e", "é", false, false),
            ("i", "İ", true, false), ("i", "ı", false, true), ("k", "K", true, false),
            ("s", "ſ", false, true), ("σ", "ς", false, true), ("ß", "ss", false, false) })
        {
            var target = Users.Column(written, SqlTypes.Int64);
            var reference = Users.Column(read, SqlTypes.Int64);
            var cross = original.Set(target, 9L).Set(Id, reference).AllRows();
            var self = original.Set(target, reference).AllRows();
            var twoTargets = original.Set(target, 9L).Set(reference, 7L).AllRows();
            var insert = Sql.InsertInto(Users, target, reference).Values(Sql.Literal(9L), Sql.Literal(7L));
            foreach (var (family, sameColumn) in new[] { (DatabaseFamily.MySql, mysql), (DatabaseFamily.MariaDb, maria) })
            {
                if (sameColumn)
                {
                    Fails("KORM-DIALECT-007", () => Profile(cross.Node, family));
                    Fails("KORM-QUERY-002", () => Profile(twoTargets.Node, family));
                    Fails("KORM-QUERY-002", () => Profile(insert.Node, family));
                }
                else
                {
                    Profile(cross.Node, family);
                    Profile(twoTargets.Node, family);
                    Profile(insert.Node, family);
                }
                Profile(self.Node, family);
            }
            Profile(cross.Node, DatabaseFamily.PostgreSql);
            Profile(twoTargets.Node, DatabaseFamily.PostgreSql);
            Profile(insert.Node, DatabaseFamily.PostgreSql);
            if (written == "score")
            {
                Fails("KORM-QUERY-002", () => Profile(twoTargets.Node, DatabaseFamily.Sqlite));
                Fails("KORM-QUERY-002", () => Profile(insert.Node, DatabaseFamily.Sqlite));
            }
            else
            {
                Profile(twoTargets.Node, DatabaseFamily.Sqlite);
                Profile(insert.Node, DatabaseFamily.Sqlite);
            }
        }
        // For each valid BMP identifier unit, group by its independently observed
        // server weight and choose the lowest unit in the group. NUL and UTF-16
        // surrogates remain unchanged. Hash the full map as UTF-16 little-endian.
        var units = new string(Enumerable.Range(0, char.MaxValue + 1).Select(i => (char)i).ToArray());
        foreach (var (family, digest) in new[] {
            (DatabaseFamily.MySql, "4f304ee0efb0bd2573bb1008bbbde048038d3a9e964ab2d51c521c756cd027e2"),
            (DatabaseFamily.MariaDb, "e81bc238eb65c78163e74ffec476821f24fe377fe4f6d0c491e11fc8a5906566") })
        {
            var keys = DmlColumnNames.Key(units, family);
            var bytes = new byte[keys.Length * sizeof(char)];
            for (int i = 0; i < keys.Length; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * sizeof(char)), keys[i]);
            Check(Convert.ToHexStringLower(SHA256.HashData(bytes)) == digest, $"{family} identifier equivalence changed.");
        }
    }
}
