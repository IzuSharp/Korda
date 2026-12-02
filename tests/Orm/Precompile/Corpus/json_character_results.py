"""Test exact character limits on serialized JSON including supplementary characters."""
from pathlib import Path


def write(directory: Path):
    directory.mkdir(parents=True, exist_ok=True)
    value = 'Sql.Value(input, SqlTypes.NullableText)'
    forms = {
        'Array': f'Sql.JsonArray({value})',
        'Query': f'Sql.JsonArray(Sql.Select({value}))',
        'Object': f'Sql.JsonObject(Sql.Literal("k"), {value})',
        'ArrayGroup': f'Sql.JsonArrayAgg({value})',
        'ObjectGroup': f'Sql.JsonObjectAgg(Sql.Literal("k"), {value})',
    }
    result = ['#nullable enable', 'using Korda.Orm;', 'using Korda.Orm.Execution;', 'using System.Data.Common;',
              'using System.Text;', 'using System.Text.Json;']
    for mode in ('Bounded', 'OriginalBounded', 'Reference'):
        if mode != 'Bounded':
            result.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the ordinary wire result and character limit.")]')
        result += [f'internal static class {mode}Characters', '{']
        for shape, field in forms.items():
            group = shape.endswith('Group')
            prefix = 'var t = Table.Define(Sql.Name("json_character_row")); ' if group else ''
            target = 'SqlTypes.NullableText' + ('.Length(24)' if mode != 'Reference' else '')
            query = f'Sql.Select({field}.NullOnNull().Returning({target}))' + ('.From(t)' if group else '')
            result += [f'    internal static string {shape}(OrmSession session, string input) {{ {prefix}return {query}.Single(session)!; }}']
        result.append('}')
    result += ['internal static class CharacterResultChecks', '{', '''    internal static void Prepare(DbConnection db)
    {
        using var cmd = db.CreateCommand();
        foreach (string sql in new[] { "DROP TABLE IF EXISTS json_character_row", "CREATE TABLE json_character_row(k INTEGER)", "INSERT INTO json_character_row VALUES(1)" })
        {
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }
    internal static void Run(OrmSession session, DatabaseFamily family, DbConnection db)
    {
        bool octets = false;
        if (family == DatabaseFamily.PostgreSql)
        {
            using var encoding = db.CreateCommand();
            encoding.CommandText = "SHOW server_encoding";
            octets = string.Equals(encoding.ExecuteScalar() as string, "SQL_ASCII", StringComparison.Ordinal);
        }
        int Width(string value) => octets ? Encoding.UTF8.GetByteCount(value) : value.EnumerateRunes().Count();''']
    for shape in forms:
        result.append(f'        Compare(ReferenceCharacters.{shape}, BoundedCharacters.{shape}, OriginalBoundedCharacters.{shape});')
    result += ['''        void Compare(Func<OrmSession,string,string> reference, params Func<OrmSession,string,string>[] readers)
        {
            int remaining = 24 - (Width(reference(session, "x")) - 1);
            int duckWidth = Width("🦆");
            string atLimit = string.Concat(Enumerable.Repeat("🦆", remaining / duckWidth)) + new string('x', remaining % duckWidth);
            string expected = reference(session, atLimit);
            if (Width(expected) != 24) throw new InvalidDataException(expected);
            foreach (var read in readers)
            {
                if (read(session, atLimit) != expected) throw new InvalidDataException("A fitting JSON result was changed.");
                try { _ = read(session, atLimit + "雪"); }
                catch (DbException ex) when (family switch
                {
                    DatabaseFamily.PostgreSql => ex.SqlState == "22001",
                    DatabaseFamily.Sqlite => ex.Message.Contains("KORDA-JSON-RETURNING-WIDTH", StringComparison.Ordinal),
                    _ => ex.SqlState == "21000"
                })
                {
                    if (read(session, atLimit) != expected) throw new InvalidDataException("A prior width error affected the next query.");
                    continue;
                }
                throw new InvalidDataException("Overlong JSON was returned or truncated.");
            }
        }
    }
}''']
    (directory / 'CharacterResults.cs').write_text('\n'.join(result) + '\n')
