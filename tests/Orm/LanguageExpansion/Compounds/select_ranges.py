"""Verify degree-one SELECT bounds, cardinality, NULLs and physical evaluation counts."""

import re
import subprocess


EXPECTED = [1, 0, 0, 1, 0, -1, 0, -1, 1, 0, 1, 1, 0, 1, 0, 0, 1, 1, 0, 1, 0]


def sqlite_cases(db, directory):
    def sql(ext):
        return (directory / ("q04." + ext)).read_text()

    assert list(db.execute(sql("ranges")).fetchone()) == EXPECTED
    assert db.execute(sql("correlated")).fetchall() == [(1,)]
    calls = 0

    def tick():
        nonlocal calls
        calls += 1
        return calls

    db.create_function("korda_q04_tick", 0, tick)
    db.execute(sql("effect")).fetchone()
    assert calls == 3, calls
    calls = 0
    assert db.execute(sql("quantified")).fetchone() == (0,)
    assert calls == 4, calls


def server_cases(client, family, directory):
    def sql(ext):
        return (directory / ("q04." + ext)).read_text()

    def run(text):
        return subprocess.run(client, input=text, text=True, check=True, capture_output=True).stdout.strip().splitlines()

    pg = family == "PostgreSql"
    actual = [int(v) for v in re.split(r"[|\t]", run(sql("ranges"))[0])]
    assert actual == EXPECTED, (family, actual)
    if family != "MariaDb":
        assert run(sql("correlated")) == ["1"]
    if not pg:
        run("CREATE DATABASE IF NOT EXISTS korda_e15_fixture; CREATE FUNCTION IF NOT EXISTS korda_e15_fixture.q04_tick() " +
            "RETURNS INT NOT DETERMINISTIC NO SQL RETURN (@q04_ticks := @q04_ticks+1);")
    for ext, count in [("effect", "3"), ("quantified", "4")]:
        setup = "CREATE TEMP SEQUENCE korda_q04_ticks;" if pg else "SET @q04_ticks=0;"
        tally = "SELECT last_value FROM pg_temp.korda_q04_ticks;" if pg else "SELECT @q04_ticks;"
        result = run(setup + sql(ext) + ";" + tally)
        assert len(result) == 2 and result[1] == count, (family, ext, result)
        if ext == "quantified":
            assert result[0] in ("0", "f"), result
    failed = subprocess.run(client, input=sql("cardinality"), text=True, capture_output=True)
    assert failed.returncode and ("more than one row" in failed.stderr if pg else "1242 (21000)" in failed.stderr), (family, failed.stderr)
