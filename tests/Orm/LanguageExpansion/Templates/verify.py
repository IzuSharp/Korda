"""Publish the fragment consumer and execute its parameterized SQL against SQLite."""
import argparse
from pathlib import Path
import sqlite3
import subprocess
import tempfile

def roles(sql, args):
    def read(profile, command):
        return Path(str(sql) + "." + profile + "." + command).read_text()

    values = (2, 11, 2)
    with sqlite3.connect(":memory:") as db:
        db.execute(read("sqlite-3.45","create"))
        assert db.execute("SELECT wr FROM pragma_table_list WHERE name='x01_storage'").fetchone() == (1,)
        def count(statement, inputs, expected):
            bindings = {f"p{i}": value for i, value in enumerate(inputs, start=1)}
            cursor = db.execute(read("sqlite-3.45",statement), bindings)
            assert cursor.description is None and cursor.rowcount == expected
        count("insert",values,2)
        count("update",(11,11),1)
        assert db.execute("SELECT id,n FROM x01_storage ORDER BY id").fetchall() == [(2,11),(3,22)]
        count("delete",(),2)

    if args.psql:
        profile = "postgresql-18"
        script = f"""
        {read(profile,"create")};
        SELECT 'fillfactor=70'=ANY(reloptions) FROM pg_class WHERE oid='x01_storage'::regclass;
        PREPARE addrows(integer,integer,integer) AS {read(profile,"insert")};
        EXECUTE addrows(2,11,2);
        \\echo :ROW_COUNT
        PREPARE change(integer,integer) AS {read(profile,"update")};
        EXECUTE change(11,11);
        \\echo :ROW_COUNT
        SELECT id,n FROM x01_storage ORDER BY id;
        {read(profile,"delete")};
        \\echo :ROW_COUNT
        """
        result = subprocess.check_output([*args.psql,"-XqAt","-v","ON_ERROR_STOP=1"],input=script,text=True).splitlines()
        assert result == ["t","2","1","2|11","3|22","2"], result

    for name,container,client in [("mysql-8.4",args.mysql_container,"mysql"),("mariadb-11.8",args.maria_container,"mariadb")]:
        if not container:
            continue
        script = f"""
        {read(name,"create")};
        SELECT ENGINE FROM information_schema.tables WHERE table_schema=database() AND table_name='x01_storage';
        SET @p1=2,@p2=11,@p3=2;
        {read(name,"insert")};
        SELECT ROW_COUNT();
        SET @p1=11,@p2=11;
        {read(name,"update")};
        SELECT ROW_COUNT();
        SELECT id,n FROM x01_storage ORDER BY id;
        {read(name,"delete")};
        SELECT ROW_COUNT();
        """
        result = subprocess.check_output(["docker","exec","-i",container,client,"-uroot","-BN","mysql"],input=script,text=True).splitlines()
        assert result == ["InnoDB","2","1","2\t11","3\t22","2"], result
    verified = ["SQLite", *(["PostgreSQL"] if args.psql else []), *(["MySQL"] if args.mysql_container else []),
                *(["MariaDB"] if args.maria_container else [])]
    print("Verified storage clauses, repeated bindings, affected counts and physical rows on " + ", ".join(verified) + ".")


parser = argparse.ArgumentParser()
parser.add_argument("--mysql-container")
parser.add_argument("--maria-container")
parser.add_argument("--psql",nargs=argparse.REMAINDER)
args = parser.parse_args()
here = Path(__file__).resolve().parent
with tempfile.TemporaryDirectory(prefix="korda-fragment-") as output:
    out = Path(output)
    subprocess.run(["dotnet", "publish", here / "Templates.csproj", "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-o", out], check=True)
    sql = out / "expression.sql"
    subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql,
                    here.parents[3] / "src/Orm/Language/Catalog/profiles"], check=True)
    roles(sql,args)
    with sqlite3.connect(":memory:") as database:
        result = database.execute(sql.read_text(), (11, 2, 2)).fetchall()
        database.execute("CREATE TABLE counted (n INTEGER)")
        if database.execute(Path(str(sql) + ".bare").read_text()).fetchall() != [(1,)]:
            raise RuntimeError("Bare declared table failed to expose the physical SQLite catalogue.")
        table_result = database.execute(Path(str(sql) + ".table").read_text(), (2, 2)).fetchall()
    if table_result != [(4,)]:
        raise RuntimeError(f"Declared table returned {table_result!r}")
    if result != [(11,)]:
        raise RuntimeError(f"Declared SQL returned {result!r}")
    print("SQLite executed the emitted fragment with its three physical occurrences.")
