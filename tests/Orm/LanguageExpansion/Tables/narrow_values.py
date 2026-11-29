"""Replay a nullable narrow VALUES query and check the wire types consumed by its readers."""
import re
import sqlite3
import subprocess


def verify(directory, family, client=None, env=None):
    query = (directory / f"checked-values-{family}.sql").read_text()
    literal = "SELECT c1,c2 FROM " + (directory / f"literal-values-{family}.sql").read_text()
    # One prepared statement, including a NULL/NULL result and both ends of both CLR ranges.
    cases = [
        ((None, None, -32768, 2147483647, None), (None, None)),
        ((None, None, -32768, 2147483647, -32768), (-32768, 2147483647)),
        ((32767, -2147483648, None, None, 32767), (32767, -2147483648)),
    ]
    if family == "Sqlite":
        with sqlite3.connect(":memory:") as db:
            for bindings, row in cases:
                assert db.execute(query, bindings).fetchall() == [row]
                assert db.execute(f"SELECT typeof(c1),typeof(c2) FROM ({query})", bindings).fetchone() == (
                    ("null", "null") if row[0] is None else ("integer", "integer"))
            assert db.execute(literal).fetchall() == [(7, 8)]
    else:
        def run(sql, flags=()):
            return subprocess.run([*client, *flags], input=sql, text=True, capture_output=True,
                                  check=True, env=env).stdout
        postgres = family == "PostgreSql"
        args = lambda values: ",".join("NULL" if x is None else str(x) for x in values)
        if postgres:
            sql = "PREPARE checked AS " + query + ";"
            for values, _ in cases:
                sql += "EXECUTE checked(" + args(values) + ");"
            assert run(sql).splitlines() == ["|", "-32768|2147483647", "32767|-2147483648"]
            sql = "PREPARE types AS SELECT pg_typeof(c1),pg_typeof(c2) FROM (" + query + ") t;"
            sql += "EXECUTE types(" + args(cases[0][0]) + ");"
            sql += "SELECT pg_typeof(c1),pg_typeof(c2) FROM (" + literal + ") t;"
            assert run(sql).splitlines() == ["smallint|integer"] * 2
        else:
            sql = "SET SESSION sql_mode=CONCAT_WS(',',@@sql_mode,'ANSI_QUOTES'); "
            sql += "PREPARE checked FROM '" + query.replace("'", "''") + "';"
            for values, _ in cases:
                sql += "SET " + ",".join(f"@v{i}=" + value for i, value in enumerate(args(values).split(","))) + ";"
                sql += "EXECUTE checked USING @v0,@v1,@v2,@v3,@v4;"
            sql += literal + ";"
            assert run(sql).splitlines() == ["NULL\tNULL", "-32768\t2147483647", "32767\t-2147483648", "7\t8"]
            wide = "SELECT c1,c2 FROM " + (directory / f"wide-values-{family}.sql").read_text()
            wide_sql = ("SET SESSION sql_mode=CONCAT_WS(',',@@sql_mode,'ANSI_QUOTES'); PREPARE wide FROM '"
                        + wide.replace("'", "''") + "';SET @s=-9223372036854775808,@u=18446744073709551615;"
                        + "EXECUTE wide USING @s,@u;")
            assert run(wide_sql).splitlines() == ["-9223372036854775808\t18446744073709551615"]
            wide_metadata = run(wide_sql, ("--column-type-info", "-vvv"))
            assert re.findall(r"^Type:\s+(\w+)", wide_metadata, re.MULTILINE) == ["LONGLONG", "LONGLONG"]
            wide_flags = re.findall(r"^Flags:[^\n]*", wide_metadata, re.MULTILINE)
            assert len(wide_flags) == 2 and "UNSIGNED" not in wide_flags[0] and "UNSIGNED" in wide_flags[1]
            # Inspect actual protocol metadata for all three EXECUTEs and the direct literal SELECT.
            metadata = run(sql, ("--column-type-info", "-vvv"))
            types = re.findall(r"^Type:\s+(\w+)", metadata, re.MULTILINE)
            flags = re.findall(r"^Flags:[^\n]*", metadata, re.MULTILINE)
            assert types == ["LONGLONG"] * 8, (family, types)
            assert len(flags) == 8 and all("UNSIGNED" not in line for line in flags), (family, flags)
    print(f"{family} verified checked int16/int32 VALUES readers, NULLs, boundary rebinds and outer filtering.")
