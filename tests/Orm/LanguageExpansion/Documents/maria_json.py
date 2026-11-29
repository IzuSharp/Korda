"""Check generated MariaDB guards through real server materialization and error paths."""

import json
import subprocess


def verify(client, run, directory):
    def expr(name):
        return (directory / ("maria-" + name + ".sql")).read_text()

    def query(limit, data, select):
        return f"SET NAMES utf8mb4; SET SESSION group_concat_max_len={limit}; WITH matrix_json(k,v) AS ({data}) " + select

    def cardinality(sql):
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], text=True,
                                capture_output=True, input=sql)
        assert result.returncode and "ERROR 1242 (21000)" in result.stderr, (result.returncode, result.stdout, result.stderr)

    pair = "SELECT 'a', REPEAT('a',18) UNION ALL SELECT 'b', REPEAT('b',18)"
    for name, exact, expected in [("array", 41, ["a"*18, "b"*18]), ("query", 41, ["b"*18, "a"*18]),
                                  ("object", 52, {"a": "a"*18, "b": "b"*18})]:
        field = expr(name)
        source = "" if name == "query" else " FROM matrix_json"
        select = "SELECT " + field + " AS j" + source
        physical = [select, "SELECT j FROM (" + select + ") AS d",
                    "SELECT j FROM (SELECT DISTINCT j FROM (" + select + ") AS d) AS projected",
                    "SELECT JSON_EXTRACT(JSON_ARRAY(JSON_EXTRACT(j,'$')), '$[0]') FROM (" + select + ") AS d",
                    "SELECT JSON_EXTRACT(JSON_ARRAYAGG(JSON_EXTRACT(j,'$')), '$[0]') FROM (" + select + ") AS d"]
        # An outer raw ARRAYAGG is subject to its own cap even when the guarded
        # inner value is complete. Its wider cap is tested by a separate statement.
        for placement in physical[:-1]:
            result = run(query(exact, pair, placement))
            assert json.loads(result) == expected, (name, exact, result)
            cardinality(query(exact - 1, pair, placement))
        assert json.loads(run(query(1024, pair, physical[-1]))) == expected
        cardinality(query(exact - 1, pair, physical[-1]))
        cte = query(exact, pair, ", d AS (" + select + ") SELECT j FROM d")
        assert json.loads(run(cte)) == expected
        cardinality(query(exact - 1, pair, ", d AS (" + select + ") SELECT j FROM d"))

    data = "SELECT 'a', CONCAT('雪',CHAR(10),'é') UNION ALL SELECT 'b', '🐈' UNION ALL SELECT 'c', NULL"
    expected = ["雪\né", "🐈", None]
    expected_size = int(run(query(1024, data, "SELECT SUM(OCTET_LENGTH(JSON_ARRAY(v))-1)-1 FROM matrix_json")))
    actual = run(query(expected_size, data, "SELECT " + expr("array") + " FROM matrix_json"))
    assert json.loads(actual) == expected, actual
    cardinality(query(expected_size - 1, data, "SELECT " + expr("array") + " FROM matrix_json"))
    assert sorted(json.loads(run(query(1024, data, "SELECT " + expr("omit"))))) == sorted(expected[:2])
    empty = query(4, "SELECT 'x',NULL WHERE FALSE", "SELECT " + expr("array") + "," + expr("object") + " FROM matrix_json")
    assert run(empty) == "NULL\tNULL"
    assert json.loads(run(query(4, "SELECT 'x',NULL WHERE FALSE", "SELECT " + expr("query")))) == []
    none_key = query(4, "SELECT NULL, 'ignored'", "SELECT " + expr("object") + " FROM matrix_json")
    assert run(none_key) == "NULL"

    duplicate = ("SELECT 'dup', 'first' UNION ALL SELECT NULL, 'skip' UNION ALL SELECT 'dup','second' " +
                 "UNION ALL SELECT 'n',NULL UNION ALL SELECT CONCAT('雪q',CHAR(34)),CONCAT('v',CHAR(10),'é')")
    size = int(run(query(4096, duplicate, "SELECT OCTET_LENGTH(JSON_OBJECTAGG(k,v)) FROM matrix_json")))
    guarded = "SELECT " + expr("object") + " AS j FROM matrix_json"
    result = run(query(size, duplicate, "SELECT j,JSON_VALUE(j,'$.dup') FROM (" + guarded + ") AS d")).split("\t")
    assert json.loads(result[0], object_pairs_hook=list) == [("dup", "first"), ("dup", "second"), ("n", None), ('雪q"', "v\né")]
    assert result[1] == "first"
    cardinality(query(size - 1, duplicate, guarded))
    kinds = ("WITH matrix_json(k,b,j) AS (SELECT 1,1,'{\"x\":[0]}' UNION ALL SELECT 2,0,'[1]' " +
             "UNION ALL SELECT 3,NULL,'null') SELECT " + expr("bool") + ", " + expr("json") + " FROM matrix_json")
    values = [json.loads(v) for v in run(kinds).split("\t")]
    assert values == [[True, False, None], [{"x": [0]}, [1], None]], values

    volatile = ("CREATE DATABASE IF NOT EXISTS korda_e15_fixture; " +
                "CREATE FUNCTION IF NOT EXISTS korda_e15_fixture.tick() RETURNS INT NOT DETERMINISTIC NO SQL RETURN (@korda_ticks := @korda_ticks+1); " +
                "SET @korda_ticks=0; " +
                query(1024, "SELECT 1,NULL UNION ALL SELECT 2,NULL UNION ALL SELECT 3,NULL", "SELECT " + expr("volatile")) +
                "; SELECT @korda_ticks;")
    rows, count = run(volatile).splitlines()
    assert sorted(json.loads(rows)) == [1, 2, 3] and count == "3", (rows, count)
    cardinality("SELECT (SELECT 1 UNION ALL SELECT 2)")
