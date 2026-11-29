"""Route database-specific fixtures and shared native entry points to their consuming checks."""

SERVER_SUITES = {
    "documents.mariadb": "mariadb",
    "scalar.postgres": "postgres",
    "scalar.mysql": "mysql",
    "scalar.mariadb": "mariadb",
}

_SCALAR = ("scalar.postgres", "scalar.mysql", "scalar.mariadb")

_FIXTURES = {
    "Documents/MariaJsonCases.cs": ("documents.mariadb",),
    "Documents/maria_json.py": ("documents.mariadb",),
    "Scalar/ServerCases.cs": _SCALAR,
    "Scalar/server_checks.py": _SCALAR,
    "Scalar/Program.cs": ("scalar", *_SCALAR),
    "Scalar/Scalar.Tests.csproj": ("scalar", *_SCALAR),
    "Scalar/packages.linux-x64.aot.lock.json": ("scalar", *_SCALAR),
    "Documents/Program.cs": ("documents", "documents.mariadb"),
    "Documents/Documents.csproj": ("documents", "documents.mariadb"),
    "Documents/packages.linux-x64.aot.lock.json": ("documents", "documents.mariadb"),
    "server_fixture.py": tuple(SERVER_SUITES),
}


def fixture_suites(path):
    if path == "src/Orm/Rendering/Expansion/Documents/MariaJsonAggregateWriter.cs":
        return ("documents", "documents.mariadb")
    prefix = "tests/Orm/LanguageExpansion/"
    return _FIXTURES.get(path[len(prefix):], ()) if path.startswith(prefix) else ()
