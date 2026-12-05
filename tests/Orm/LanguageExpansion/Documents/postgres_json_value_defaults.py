"""Compare the selected SQL/JSON outcome and the evaluation of volatile defaults."""
import json


def verify(directory, run):
    verify_null_rows(directory, run)
    verify_integer_ranges(directory, run)
    verify_arrays(directory, run)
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

    verify_typed_values(directory, run, paths, documents, literal)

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
        END $$;
        CREATE FUNCTION pg_temp.selected_default(v text) RETURNS text VOLATILE LANGUAGE plpgsql AS $$
        BEGIN RETURN v; END $$;"""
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
    for label, clauses in (("empty-array", "EMPTY ARRAY ON EMPTY DEFAULT 7 ON ERROR"),
                           ("error-object", "DEFAULT 7 ON EMPTY EMPTY OBJECT ON ERROR")):
        expression = (directory / f"postgres-correlated-int-query-{label}.sql").read_text()
        native = f"JSON_QUERY(d,'$.n' RETURNING integer {clauses})"
        for data in (None, "{}", '{"n":73}', '{"n":"x"}', '[{"n":7},{"n":1}]'):
            source = f" FROM (VALUES ({literal(data)}::json,7,7)) input(d,e,r)"
            observed = literal(f"SELECT ({expression})::text" + source)
            expected = literal(f"SELECT ({native})::text" + source)
            comparisons.append(f"SELECT pg_temp.observed({observed}) = pg_temp.observed({expected})")
    for storage in ("json", "jsonb"):
        for function, suffix in (("JSON_VALUE", ""), ("JSON_QUERY", "-without")):
            prefix = "typed" if function == "JSON_VALUE" else "typed-query"
            expression = (directory / f"postgres-correlated-{prefix}-{storage}-text2-0{suffix}.sql").read_text()
            for document in (None, "{}", '{"n":1}', '{"n":123}', '{"n":null}'):
                for fallback in (None, "a", "abc", "ab  ", "🐾x  ", "ab\t"):
                    value = literal(fallback) + "::text"
                    source = f" FROM (VALUES ({literal(document)}::{storage},{value},{value})) input(d,e,r)"
                    # Keep the native DEFAULT unevaluated until the same outcome
                    # selects it. PostgreSQL can otherwise coerce an invalid literal
                    # while planning, even for a NULL document or successful item.
                    selected = f"pg_temp.selected_default({value})"
                    native = f"{function}(d,'$.n' RETURNING varchar(2) DEFAULT {selected} ON EMPTY DEFAULT {selected} ON ERROR)"
                    observed = literal(f"SELECT ({expression})::text" + source)
                    expected = literal(f"SELECT ({native})::text" + source)
                    comparisons.append(f"SELECT pg_temp.observed({observed}) = pg_temp.observed({expected})")
    assert run(setup + ";".join(comparisons)).splitlines() == ["t"] * len(comparisons)


def verify_typed_values(directory, run, paths, documents, literal):
    types = [
        ("text", "text", "E", ""), ("text2", "varchar(2)", "E", ""),
        ("bytea", "bytea", "e", ""), ("json", "json", "[]", "null"), ("jsonb", "jsonb", "[]", "null"),
        ("bool", "boolean", "true", "false"),
        ("i16", "smallint", "-97", "0"), ("i32", "integer", "-97", "0"), ("i64", "bigint", "-97", "0"),
        ("decimal", "numeric", "1.23450", "0"), ("decimal3", "numeric(3)", "-17", "0"),
        ("decimal6s2", "numeric(6,2)", "-4.25", "0"), ("decimal38s23", "numeric(38,23)", "1e-23", "-1e-23"),
        ("decimalint", "numeric", "9223372036854775808", "0"),
        ("f32", "real", "-0.7333333", "0"), ("f64", "double precision", "-0.73333333333333339", "0"),
        ("uuid", "uuid", "3631eff1-06fa-4990-a944-afc2c66e11b6", "00000000-0000-0000-0000-000000000000"),
        ("date", "date", "2024-02-29", "2000-01-01"),
    ]
    for p in range(7):
        types.extend([(f"time{p}", f"time({p})", "23:59:59.555555", "12:00:00"),
                      (f"timetz{p}", f"time({p}) with time zone", "23:59:59.555555-03", "12:00:00+00"),
                      (f"stamp{p}", f"timestamp({p})", "2024-12-31 23:59:59.555555", "2000-01-01 12:00:00"),
                      (f"stamptz{p}", f"timestamp({p}) with time zone", "2024-12-31 23:59:59.555555-03", "2000-01-01 12:00:00+00")])
    additional = [0, False, -32769, 32767, 2147483648, 9223372036854775808, 0.7333333333333334,
                  "NaN", "Infinity", "00:00:00.444444", "23:59:59.999999-09", "00000000-0000-0000-0000-000000000000"]
    controls = documents + [json.dumps({"n": v}) for v in additional]
    for name, target, e, r in types:
        for storage in ("json", "jsonb"):
            queries, identities = [], []
            for i, path in enumerate(paths):
                expression = (directory / f"postgres-correlated-typed-{storage}-{name}-{i}.sql").read_text()
                rows = ",".join(f"({literal(d)}::{storage})" for d in controls)
                for empty, error in ((e, r), (None, e)):
                    ef, rf = f"{literal(empty)}::{target}", f"{literal(error)}::{target}"
                    native = f"JSON_VALUE(d,{literal(path)} RETURNING {target} DEFAULT {ef} ON EMPTY DEFAULT {rf} ON ERROR)"
                    cast = "::text" if target == "json" else ""
                    # PG 18.0 can carry a preceding NULL into a native JSON expression in a predicate.
                    # The result of a SQL NULL document is defined independently of its outcome defaults.
                    def compare(actual, expected, wrapper):
                        queries.append(f"SELECT count(*) FROM (VALUES {rows}) docs(d) CROSS JOIN (SELECT {ef} AS e,{rf} AS r) defaults "
                                       f"WHERE ({actual}){cast} IS DISTINCT FROM (CASE WHEN d IS NOT NULL THEN {expected} END){cast}")
                        identities.append((path, empty, error, wrapper))
                    compare(expression, native, "scalar")
                    for label, wrapping in (("without", "WITHOUT WRAPPER"), ("conditional", "WITH CONDITIONAL WRAPPER"),
                                            ("unconditional", "WITH UNCONDITIONAL WRAPPER")):
                        query = (directory / f"postgres-correlated-typed-query-{storage}-{name}-{i}-{label}.sql").read_text()
                        oracle = f"JSON_QUERY(d,{literal(path)} RETURNING {target} {wrapping} DEFAULT {ef} ON EMPTY DEFAULT {rf} ON ERROR)"
                        compare(query, oracle, label)
            result = run("SET DateStyle='SQL, DMY'; SET timezone='Europe/Paris'; SET extra_float_digits=-2; " + ";".join(queries)).splitlines()
            assert len(result) == len(queries)
            for count, identity in zip(result, identities, strict=True):
                assert count == "0", (storage, target, identity, count)


def verify_null_rows(directory, run):
    setup = """
        CREATE TEMP TABLE error_events(v integer);
        CREATE FUNCTION pg_temp.observed_default(v integer) RETURNS integer VOLATILE LANGUAGE plpgsql AS
            $$ BEGIN INSERT INTO error_events VALUES(v); RETURN v; END $$;
    """
    rows = """ FROM (VALUES (1,'{"n":[1,2]}'::json,3,-7),(2,NULL::json,3,-7),
        (3,NULL::json,3,-7),(4,'{"n":9}'::json,3,-7),(5,'{}'::json,3,-7),(6,NULL::json,3,-7)) t(i,d,e,r)"""
    for receiver in ("value", "query"):
        for correlated in (False, True):
            name = ("column-" if correlated else "") + receiver
            expression = (directory / ("postgres-correlated-row-null-" + name + ".sql")).read_text()
            sql = setup + "SELECT json_agg((" + expression + ") ORDER BY i)" + rows + "; SELECT count(*) FROM error_events"
            assert run(sql).splitlines() == ["[-7, null, null, 9, 3, null]", "0" if correlated else "1"]

def verify_integer_ranges(directory, run):
    documents = [None, {}, {"n": None}, {"n": "empty"}, {"n": "[1,4]"}, {"n": [1, 4]},
                 {"n": "(,5)"}, {"n": "[9007199254740993,)"}, {"n": [9007199254740993, 9007199254740998]},
                 {"n": "[2147483647,2147483647]"}, {"n": "[3,1]"}, {"n": [None, 4]}]
    for type_name in ("int4range", "int8range"):
        for bounds in (("'empty'", "'(,9)'"), ("NULL", "'[0,4)'")):
            rows = []
            for i, document in enumerate(documents):
                literal = "NULL" if document is None else "'" + json.dumps(document) + "'"
                rows.append(f"({i},{literal}::json,{bounds[0]}::{type_name},{bounds[1]}::{type_name})")
            for receiver in ("value", "query"):
                rendered = (directory / f"postgres-integer-range-{type_name}-{receiver}.sql").read_text()
                native = (f"JSON_{receiver}(d,'$.n' RETURNING pg_catalog.{type_name} "
                          f"DEFAULT {bounds[0]} ON EMPTY DEFAULT {bounds[1]} ON ERROR)")
                sql = (f"SELECT i FROM (VALUES {','.join(rows)}) input(i,d,e,r) "
                       f"WHERE ({rendered}) IS DISTINCT FROM ({native}) ORDER BY i")
                assert run(sql) == "", (type_name, receiver, bounds)


def verify_arrays(directory, run):
    documents = [None, {}, {"n": None}, {"n": []}, {"n": [1, None, 2]}, {"n": "[0:1]={7,8}"},
                 {"n": [[1, 2], [3, 4]]}, {"n": [[1], [2, 3]]}, {"n": [9007199254740993, -9]},
                 {"n": ["", 'q,"', "NULL", None]}, {"n": "{NULL,9}"}, {"n": False}]
    for name, element in (("int4", "int4"), ("optional-int4", "int4"), ("int8", "int8"),
                          ("optional-int8", "int8"), ("text", "text")):
        target = "pg_catalog." + element + "[]"
        for receiver in ("value", "query"):
            expression = (directory / f"postgres-array-{name}-{receiver}.sql").read_text()
            for empty, error in (("'[0:1]={7,8}'", "'{{1,2},{3,4}}'"), ("NULL", "'{}'")):
                ref = (f"JSON_{receiver}(d,'$.n' RETURNING {target} DEFAULT {empty}::{target} ON EMPTY "
                       f"DEFAULT {error}::{target} ON ERROR)")
                statements = []
                for document in documents:
                    literal = "NULL" if document is None else "'" + json.dumps(document) + "'"
                    statements.append(f"SELECT ({expression}) IS NOT DISTINCT FROM ({ref}) FROM "
                                      f"(VALUES ({literal}::json,{empty}::{target},{error}::{target})) input(d,e,r)")
                assert run(";".join(statements)).splitlines() == ["t"] * len(documents), (name, receiver, empty, error)
