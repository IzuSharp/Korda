"""Compare the selected SQL/JSON outcome and the evaluation of volatile defaults."""
import json


def verify(directory, run):
    paths = ["$.n", "strict $.n", "$.n[*]", "strict $.n[*]", "$[*].n", "$ ? (@.x == 1)", "$.*",
             "$.n.date()", "$.n.datetime()", "$.n.double()", "$.n.string()", "$.n.boolean()", "$.n.integer()", "$.n.timestamp_tz()", "$.n.type()"]
    documents = [None, 'null', '{}', '{"n":null}', '{"n":"empty"}', '{"n":""}', '{"n":true}', '{"n":1.2300}',
                 '{"n":{"x":1}}', '{"n":[2,4]}', '[{"n":3},{"n":null}]', '[{}]', '{"n":"2001-04-02"}', '{"n":"2024-12-31T01:02:03+02:00"}',
                 '{"n":"TRUE"}', '{"n":123456789012345678909876543210.0050}', '{"n":"a\\nb"}']
    def literal(value):
        return "NULL" if value is None else "'" + value.replace("'", "''") + "'"

    for storage in ("json", "jsonb"):
        for i, path in enumerate(paths):
            expression = (directory / f"postgres-correlated-{storage}-{i}.sql").read_text()
            for empty, error in ((None, None), ("empty", "error"), ("", "empty")):
                rows = ",".join(f"({literal(d)}::{storage},{literal(empty)}::text,{literal(error)}::text)" for d in documents)
                reference = (f"JSON_VALUE(d,{literal(path)} RETURNING text DEFAULT {literal(empty)}::text ON EMPTY "
                             f"DEFAULT {literal(error)}::text ON ERROR)")
                comparison = ("SET DateStyle='SQL, DMY'; SET timezone='Europe/Paris'; "
                              f"SELECT count(*) FROM (VALUES {rows}) input(d,e,r) WHERE ({expression}) IS DISTINCT FROM {reference}")
                assert run(comparison) == "0", (storage, path, empty, error)

            for result in ("json", "jsonb"):
                for mode, wrapper in (("without", "WITHOUT WRAPPER"), ("conditional", "WITH CONDITIONAL WRAPPER"),
                                      ("unconditional", "WITH UNCONDITIONAL WRAPPER")):
                    expression = (directory / f"postgres-correlated-{storage}-{result}-{i}-{mode}.sql").read_text()
                    controls = []
                    for empty, error in ((None, None), ("[]", "{}"), ("null", "[2,1,2]")):
                        rows = ",".join(f"({literal(d)}::{storage},{literal(empty)}::{result},{literal(error)}::{result})" for d in documents)
                        reference = (f"JSON_QUERY(d,{literal(path)} RETURNING {result} {wrapper} "
                                     f"DEFAULT {literal(empty)}::{result} ON EMPTY DEFAULT {literal(error)}::{result} ON ERROR)")
                        controls.append(f"SELECT count(*) FROM (VALUES {rows}) input(d,e,r) WHERE ({expression})::text IS DISTINCT FROM ({reference})::text")
                    sql = "SET DateStyle='SQL, DMY'; SET timezone='Europe/Paris'; " + ";".join(controls)
                    assert run(sql).splitlines() == ["0"] * len(controls), (storage, result, path, wrapper)

    expression = (directory / "postgres-correlated-calls.sql").read_text()
    setup = "CREATE TEMP TABLE ticks(outcome text);\n"
    for name in ("empty", "error"):
        setup += (f"CREATE FUNCTION pg_temp.{name}_tick(v text) RETURNS text VOLATILE LANGUAGE plpgsql AS $$ "
                  f"BEGIN INSERT INTO ticks VALUES ('{name}'); RETURN v; END $$;\n")
    inputs = [None, '{}', '{"n":null}', '{"n":"empty"}', '{"n":[1,2]}', '{}']
    rows = ",".join(f"({i},{literal(d)}::json,'E'::text,'R'::text)" for i, d in enumerate(inputs))
    result, empty, error = run(setup + f"SELECT json_agg(({expression}) ORDER BY i) FROM (VALUES {rows}) input(i,d,e,r); "
                               "SELECT count(*) FROM ticks WHERE outcome='empty'; SELECT count(*) FROM ticks WHERE outcome='error';").splitlines()
    assert json.loads(result) == [None, "E", None, "empty", "R", "E"] and (empty, error) == ("2", "1")

    # Compare the original SQLSTATE as well as successful text, including after
    # an error on the same connection. The inner exception handler observes the
    # server error without aborting the next case.
    setup = """CREATE FUNCTION pg_temp.observed(statement text) RETURNS text VOLATILE LANGUAGE plpgsql AS $$
        DECLARE result text;
        BEGIN
            EXECUTE statement INTO result;
            RETURN 'value:' || coalesce(result, '<SQL NULL>');
        EXCEPTION WHEN OTHERS THEN RETURN 'error:' || SQLSTATE;
        END $$;"""
    comparisons = []
    for kind, function, target in (("value", "JSON_VALUE", "text"), ("query", "JSON_QUERY", "json")):
        default = "'fallback'" if target == "text" else """'{"fallback":2}'"""
        pairs = [("empty-error", "ERROR", f"DEFAULT {default}::{target}"),
                 ("error-error", f"DEFAULT {default}::{target}", "ERROR")]
        if kind == "query":
            pairs += [("empty-array", "EMPTY ARRAY", f"DEFAULT {default}::{target}"),
                      ("error-object", f"DEFAULT {default}::{target}", "EMPTY OBJECT")]
        for label, empty_policy, error_policy in pairs:
            expression = (directory / f"postgres-correlated-{kind}-{label}.sql").read_text()
            reference = (f"{function}(d,'$.n' RETURNING {target} {empty_policy} ON EMPTY {error_policy} ON ERROR)")
            for document in (None, "{}", '{"n":null}', '{"n":"match"}', '{"n":[1,2]}', '[{"n":1},{"n":2}]'):
                source = f" FROM (VALUES ({literal(document)}::json, {default}::{target},{default}::{target})) input(d,e,r)"
                observed = literal(f"SELECT ({expression})::text" + source)
                expected = literal(f"SELECT ({reference})::text" + source)
                comparisons.append(f"SELECT pg_temp.observed({observed}) = pg_temp.observed({expected})")
    assert run(setup + ";".join(comparisons)).splitlines() == ["t"] * len(comparisons)
