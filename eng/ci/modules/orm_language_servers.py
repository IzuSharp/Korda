"""Physical language checks selected only by their dedicated source or client verifier."""

SERVER_SUITES = {
    "documents.mariadb": "mariadb",
    "scalar.postgres": "postgres",
    "scalar.mysql": "mysql",
    "scalar.mariadb": "mariadb",
}

_FIXTURES = {
    "Documents/MariaJsonCases.cs": ("documents.mariadb",),
    "Documents/maria_json.py": ("documents.mariadb",),
    "Scalar/ServerCases.cs": ("scalar.postgres", "scalar.mysql", "scalar.mariadb"),
    "Scalar/server_checks.py": ("scalar.postgres", "scalar.mysql", "scalar.mariadb"),
    "server_fixture.py": tuple(SERVER_SUITES),
}


def server_suites(path):
    prefix = "tests/Orm/LanguageExpansion/"
    return _FIXTURES.get(path[len(prefix):], ()) if path.startswith(prefix) else ()
