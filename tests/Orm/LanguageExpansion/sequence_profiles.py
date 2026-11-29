"""Verify sequence flags against catalogued metadata and the emitted values."""


def verify_sequence_options(family, directory, execute, prefix):
    create, defaults, alter, reset, drop, drop_if = (directory / (family + ".options.sql")).read_text().splitlines()
    postgres = family == "PostgreSql"
    info = ("SELECT concat_ws('/',seqstart,seqincrement,seqmin,seqmax,seqcache,seqcycle::int) "
            "FROM pg_sequence WHERE seqrelid='ddl_option_sequence'::regclass;" if postgres else
            "SELECT concat_ws('/',start_value,increment,minimum_value,maximum_value,cache_size,cycle_option) FROM ddl_option_sequence;")
    advance = "SELECT nextval('ddl_option_sequence');" if postgres else "SELECT NEXT VALUE FOR ddl_option_sequence;"
    sql = [prefix, create + ";", create + ";", defaults + ";", info, advance, alter + ";", info, advance,
           reset + ";", advance, drop + ";", drop_if + ";", drop_if + ";"]
    if postgres:
        sql.append("ROLLBACK;")
    rows = execute("\n".join(sql))
    assert rows == ["3/2/1/11/2/1", "3", "4/1/2/14/3/1", "6", "4"], (family, rows)
