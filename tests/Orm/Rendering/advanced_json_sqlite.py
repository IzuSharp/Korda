"""Execute the native renderer's actual JSON value, text and existence SQL on an in-memory database."""
import json
import sqlite3
import sys


def main(value_sql, text_sql, exists_sql):
    # Each physical occurrence has a separate provider binding, even for one logical slot.
    db = sqlite3.connect(":memory:")
    try:
        for document, expected_value, expected_text, present in (
            (None, None, None, False),
            ("{}", None, None, False),
            ('{"n":null}', "null", None, True),
            ('{"n":"null"}', '"null"', "null", True),
            ('{"n":true}', "true", "true", True),
            ('{"n":false}', "false", "false", True),
            ('{"n":"word"}', '"word"', "word", True),
            ('{"n":42}', "42", "42", True),
            ('{"n":[1,2]}', "[1,2]", None, True),
            ('{"n":{"a":3}}', '{"a":3}', None, True),
        ):
            physical = {"p0": document, "p1": document}
            result = db.execute(value_sql, physical).fetchone()[0]
            assert (result is None) == (expected_value is None), (document, result)
            if result is not None:
                assert json.loads(result) == json.loads(expected_value), (document, result)
            assert db.execute(text_sql, physical).fetchone()[0] == expected_text, document
            assert (db.execute(exists_sql, physical).fetchone() is not None) == present, document
        large = "9007199254740993000000000001"
        document = '{"n":' + large + '}'
        assert db.execute(value_sql, {"p0": document, "p1": document}).fetchone()[0] == large
    finally:
        db.close()


if __name__ == "__main__":
    main(*sys.argv[1:])
