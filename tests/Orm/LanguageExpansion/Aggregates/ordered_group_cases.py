"""Exercise real owning groups, parameter rebinding and byte-limit failure on MySQL/MariaDB."""
from pathlib import Path
import subprocess


def verify(fragments, family, container=None, *, client=None, env=None):
    grouped, empty, filtered, constant, median = Path(f"{fragments}.{family}.ordered-groups.sql").read_text().splitlines()
    argv = client or ["docker", "exec", "-i", container, "mysql" if family == "MySql" else "mariadb", "-uroot", "mysql"]
    schema = """
SET sql_mode=CONCAT_WS(',',@@session.sql_mode,'ANSI_QUOTES');
CREATE TEMPORARY TABLE ordered_sample(bucket INT, id INT, val INT, k INT);
INSERT INTO ordered_sample VALUES (1,1,2,5),(1,2,NULL,5),(1,3,8,7),(1,4,2,NULL),
(2,5,100,1),(2,6,120,1),(3,7,NULL,1);
"""

    def query(statements):
        return subprocess.run([*argv,"-BN","--default-character-set=utf8mb4"],
                              input=schema + statements,text=True,capture_output=True,env=env)

    def execute(sql, value):
        stmt = sql.replace("'", "''")
        return (f"PREPARE q FROM '{stmt}'; SET @p={value}; EXECUTE q USING "
                + ",".join("@p" for _ in range(sql.count("?"))) + ";")

    def expect_rows(sql, expected):
        result = query(sql)
        assert result.returncode == 0, (family,result.stderr)
        values = [[None if v == "NULL" else float(v) for v in row.split("\t")] for row in result.stdout.splitlines()]
        assert values == expected, (family,values,expected)

    expect_rows(execute(grouped,"0.75"),[[1,5,2,2,8],[2,115,100,120,100],[3,None,None,None,None]])
    expect_rows(execute(grouped,"0"),[[1,2,2,2,8],[2,100,100,120,100],[3,None,None,None,None]])
    expect_rows(execute(grouped,"NULL"),[[1,None,2,2,8],[2,None,100,120,100],[3,None,None,None,None]])
    expect_rows(execute(empty,"0.25"),[[None]])
    expect_rows(filtered+";"+constant+";",[[1,5],[2,110],[3,None],[None]])
    invalid = query(execute(empty,"1.25"))
    assert invalid.returncode and "1242" in invalid.stderr, (family,invalid.stdout,invalid.stderr)
    if family == "MariaDb":
        native = Path(f"{fragments}.MariaDb.native-ordered.sql").read_text()
        expect_rows(execute(native,"0.75"),[[1,5,2,5],[2,5,2,5],[3,5,2,5],[4,5,2,5],
                                          [5,110,100,115],[6,110,100,115],[7,None,None,None]])
        capped = query("SET SESSION group_concat_max_len=4;" + median + ";")
        assert capped.returncode and "1242" in capped.stderr, (family,capped.stdout,capped.stderr)
    print(f"{family}: grouped quantiles, arg-by ties, NULLs, filtered inputs, rebound fractions and server boundaries passed.")
