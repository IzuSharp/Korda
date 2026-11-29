#!/usr/bin/env python3
"""Run the Native AOT returning/collection proof and verify its generated SQL on PostgreSQL 18."""
import argparse
import os
import pathlib
import subprocess
import tempfile

parser = argparse.ArgumentParser()
parser.add_argument("--postgres-container", default=os.environ.get("KORDA_RETURNING_POSTGRES_CONTAINER"))
args = parser.parse_args()
project = pathlib.Path(__file__).parent / "Returning" / "Returning.csproj"
psql = ["docker", "exec", "-i", args.postgres_container, "psql", "-X", "-qAt", "-v", "ON_ERROR_STOP=on", "-U", "postgres"]
def check_sql(before, query, after, expected):
    sql = "BEGIN; CREATE TEMP TABLE book(id int primary key,title text);\n" + before + "\n" + query + ";\n" + after + "\nROLLBACK;"
    actual = subprocess.run(psql,input=sql,text=True,check=True,capture_output=True).stdout.splitlines()
    if actual != expected:
        raise AssertionError((actual,expected))

with tempfile.TemporaryDirectory(prefix="korda-returning-") as temp:
    root = pathlib.Path(temp)
    out = root/"out"
    subprocess.run(["dotnet","publish",str(project),"-c","Release","-r","linux-x64","-p:PublishAot=true","-p:RestoreLockedMode=true","-o",str(out)],check=True)
    subprocess.run([str(out/"Korda.Orm.LanguageExpansion.Tests"),"--emit",str(root)],check=True)
    if not args.postgres_container:
        print("Native returning and statement collection checks passed.")
        raise SystemExit(0)
    def generated(name):
        return (root/(name+".sql")).read_text()
    row = "INSERT INTO book VALUES (1,'before');"
    # BEFORE alters the proposed image. AFTER emits a separate UPDATE: the
    # mutation's own NEW and the final stored row are observably different.
    trigger = """
    CREATE FUNCTION pg_temp.edit_before() RETURNS trigger LANGUAGE plpgsql AS $$
    BEGIN NEW.title := NEW.title || '_before'; RETURN NEW; END $$;
    CREATE TRIGGER modify_before BEFORE INSERT OR UPDATE ON book FOR EACH ROW
      WHEN (pg_trigger_depth() = 0) EXECUTE FUNCTION pg_temp.edit_before();
    CREATE FUNCTION pg_temp.edit_after() RETURNS trigger LANGUAGE plpgsql AS $$
    BEGIN UPDATE book SET title = title || '_after' WHERE id=NEW.id; RETURN NULL; END $$;
    CREATE TRIGGER modify_after AFTER INSERT OR UPDATE ON book FOR EACH ROW
      WHEN (pg_trigger_depth() = 0) EXECUTE FUNCTION pg_temp.edit_after();
    """
    read = "SELECT id,title FROM book ORDER BY id;"
    check_sql(row+trigger, generated("old-update"),read,["1|before","1|new_before_after"])
    check_sql(row+trigger, generated("new-update"),read,["1|new_before","1|new_before_after"])
    check_sql(trigger, generated("new-insert"),read,["1|new_before","1|new_before_after"])
    check_sql("",generated("final-insert"),read,["1|new","1|new"])
    check_sql(row,generated("old-delete"),"SELECT count(*) FROM book;",["1|before","0"])
    check_sql(row+trigger,generated("twice-read"),read,["before|before","1|new_before_after"])
    source = row + """INSERT INTO book VALUES(2,'removed');
    CREATE TEMP TABLE incoming(id int,title text); INSERT INTO incoming VALUES(1,'matched'),(3,'added');"""
    # ORDER BY belongs to the observer, so only the exposed CTE's rows are sorted.
    check_sql(source,generated("old-merge")+" ORDER BY 1",read,["1|before","2|removed","1|matched","3|added"])
    check_sql(source,generated("new-merge")+" ORDER BY 1",read,["1|matched","3|added","1|matched","3|added"])
print("PASS: PostgreSQL 18 emitted OLD/NEW/FINAL, AFTER trigger difference, alias reuse and mixed MERGE actions")
