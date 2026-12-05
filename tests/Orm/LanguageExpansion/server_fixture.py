"""Execute a single Native AOT language fixture against its selected CI database."""

import argparse
import json
from importlib import import_module
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

from native_fixture import published
from Scalar import server_checks

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE / "Documents"))
import maria_json, mysql_document_paths, mysql_json_value, mysql_temporal_precision, ordered_json_arrays

sys.path.insert(0, str(ROOT / "eng/ci"))
from modules.orm_language_servers import SERVER_SUITES
from Documents.verify import verify_postgres

ENGINE = {"postgres": "PostgreSql", "mysql": "MySql", "mariadb": "MariaDb"}
# ADO.NET connection strings quote values by doubling the enclosing quote.
PAIR = re.compile(r"""\s*([^=;\s][^=;]*?)\s*=\s*(?:"((?:[^"]|"")*)"|'((?:[^']|'')*)'|([^;'"][^;]*|))\s*(?:;|$)""")


def properties(value):
    result = {}
    position = 0
    while position < len(value):
        if value[position] in "; \t\r\n":
            position += 1
            continue
        match = PAIR.match(value, position)
        if match is None:
            raise ValueError("Invalid database endpoint connection string")
        key, double, single, bare = match.groups()
        key = "".join(key.lower().split())
        result[key] = (double.replace('""', '"') if double is not None else
                       single.replace("''", "'") if single is not None else bare.strip())
        position = match.end()
    return result


def executable(family):
    binary = {"postgres": "psql", "mysql": "mysql", "mariadb": "mariadb"}[family]
    if family == "postgres":
        tools = Path(os.environ.get("NW_POSTGRES_BIN", ROOT / "artifacts/postgres-tools/install/bin"))
    else:
        lock = json.loads((ROOT / "eng/ci/orm-services.lock.json").read_text())
        home = os.environ.get("KORDA_ORM_" + family.upper() + "_HOME",
                              ROOT / "artifacts/orm-service-tools" / lock["archives"][family]["id"])
        tools = Path(home) / "bin"
    location = tools / binary
    if location.is_file():
        return str(location.resolve())
    if path := shutil.which(binary):
        return path
    raise FileNotFoundError(f"The selected {family} client {binary} is unavailable")


def connection(family):
    key = "KORDA_TEST_" + family.upper()
    if not os.environ.get(key):
        raise ValueError(f"Physical {family} verification requires {key} from the worker or caller")
    options = properties(os.environ[key])
    def take(*names, default=None):
        for name in names:
            if name in options:
                return options.pop(name)
        return default

    pg = family == "postgres"
    host = take("host", "server", "datasource")
    database = take("database", "initialcatalog")
    user = take("username", "userid", "uid", "user")
    if not all((host, database, user)):
        raise ValueError(f"{key} requires a host, database and user for the physical fixture")
    port = int(take("port", default="5432" if pg else "3306"))
    if not 0 < port <= 65535:
        raise ValueError(f"Invalid port in {key}")
    password = take("password", "pwd")
    ssl = take("sslmode")
    env = {k:v for k,v in os.environ.items() if not k.startswith(("PG", "MYSQL_"))}
    argv = [executable(family)]
    if pg:
        argv += [f"--host={host}", f"--port={port}", f"--dbname={database}", f"--username={user}"]
        if password is not None:
            env["PGPASSWORD"] = password
        if ssl:
            mode = ssl.lower().replace("-", "")
            env["PGSSLMODE"] = {"disable":"disable", "allow":"allow", "prefer":"prefer", "require":"require",
                                "verifyca":"verify-ca", "verifyfull":"verify-full"}[mode]
        for name, variable in {"rootcertificate":"PGSSLROOTCERT", "sslcertificate":"PGSSLCERT", "sslkey":"PGSSLKEY",
                               "timeout":"PGCONNECT_TIMEOUT", "options":"PGOPTIONS", "applicationname":"PGAPPNAME"}.items():
            if name in options:
                env[variable] = options.pop(name)
    else:
        argv += ["--no-defaults", "--protocol=TCP", f"--host={host}", f"--port={port}", f"--user={user}",
                 f"--database={database}"]
        if password is not None:
            env["MYSQL_PWD"] = password
        if ssl:
            mode = ssl.lower().replace("-", "")
            if family == "mysql":
                modes = {"none":"DISABLED", "disabled":"DISABLED", "preferred":"PREFERRED", "required":"REQUIRED",
                         "verifyca":"VERIFY_CA", "verifyfull":"VERIFY_IDENTITY"}
                argv.append("--ssl-mode=" + modes[mode])
            elif mode in {"none", "disabled"}:
                argv.append("--skip-ssl")
            elif mode == "required":
                argv += ["--ssl", "--disable-ssl-verify-server-cert"]
            elif mode == "verifyfull":
                argv += ["--ssl", "--ssl-verify-server-cert"]
            elif mode != "preferred":
                raise ValueError(f"MariaDB CLI cannot represent SSL mode {mode} exactly")
        for name, flag in {"sslca":"--ssl-ca", "sslcert":"--ssl-cert", "sslkey":"--ssl-key",
                           "connectiontimeout":"--connect-timeout"}.items():
            if name in options:
                argv.append(flag + "=" + options.pop(name))
        if family == "mysql" and take("allowpublickeyretrieval", default="false").lower() == "true":
            argv.append("--get-server-public-key")
        # This controls MySqlConnector parameter escaping. The CLI executes SQL in the server's SQL mode.
        take("nobackslashescapes")
    # These driver modes do not govern a command-line client's text result or session.
    unused = set(options) - {"pooling", "allowpublickeyretrieval", "treattinyasboolean", "guidformat",
                              "datetimekind", "allowzerodatetime", "convertzerodatetime", "ignorecommandtransaction"}
    if unused:
        raise ValueError(f"Unmapped {family} endpoint option: " + ", ".join(sorted(unused)))
    return argv, env


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--suite", required=True, choices=sorted({s.partition(".")[0] for s in SERVER_SUITES}))
    parser.add_argument("--family", required=True, choices=ENGINE)
    parser.add_argument("--low-packet", action="store_true",
                        help="Exercise a dedicated 4096-byte document endpoint with temporary table privileges")
    args = parser.parse_args()
    if args.low_packet and (args.suite != "documents" or args.family not in ("mysql", "mariadb")):
        parser.error("--low-packet requires a MySQL or MariaDB documents fixture")
    if f"{args.suite}.{args.family}" not in SERVER_SUITES:
        parser.error(f"{args.suite} has no dedicated {args.family} fixture")
    client, env = connection(args.family)
    if args.suite not in ("documents", "scalar"):
        pg = args.family == "postgres"
        version = subprocess.check_output([*client, *(["-XqAtc", "SHOW server_version"] if pg else
                                            ["-BN", "-e", "SELECT VERSION()"])], env=env, text=True).strip()
        if not version.startswith({"postgres":"18.", "mysql":"8.4.", "mariadb":"11.8."}[args.family]) or (
                not pg and ("MariaDB" in version) != (args.family == "mariadb")):
            raise ValueError(f"Unexpected {args.family} server version {version}")
        runner = import_module(args.suite.capitalize() + ".server_cases")
        runner.verify_server(args.family, client, env)
        return
    project = HERE / ("Documents/Documents.csproj" if args.suite == "documents" else "Scalar/Scalar.Tests.csproj")
    with published(project) as (work, binary):
        if args.suite == "scalar":
            cases = work / "server.json"
            subprocess.run([binary, "--server", args.family, cases], check=True)
            server_checks.verify_engine(cases, ENGINE[args.family], client, env, probe_server_key=True)
        elif args.family == "postgres":
            directory = work / "sql"
            subprocess.run([binary, directory], check=True)
            verify_postgres(client, directory, env)
        else:
            directory = work / "sql"
            mysql = args.family == "mysql"
            subprocess.run([binary, "--mysql-json-value" if mysql else "--maria-json", directory], check=True)
            def run(sql):
                return subprocess.run([*client, "--batch", "--raw", "--skip-column-names", "--default-character-set=utf8mb4"],
                                      input=sql, text=True, env=env, stdout=subprocess.PIPE, check=True).stdout.rstrip("\n")
            version = run("SELECT VERSION()")
            if mysql and (not version.startswith("8.4.") or "MariaDB" in version):
                raise ValueError(f"Expected MySQL 8.4, found {version}")
            if not mysql and (not version.startswith("11.8.") or "MariaDB" not in version):
                raise ValueError(f"Expected MariaDB 11.8, found {version}")
            if args.low_packet:
                if mysql:
                    ordered_json_arrays.verify_low_packet(client, directory, env)
                mysql_document_paths.verify_packet(client, args.family, directory, env)
                return
            ordered_json_arrays.verify(client, args.family, directory, env)
            if mysql:
                mysql_json_value.verify(client, directory, env)
            else:
                maria_json.verify(client, run, directory, env)
                print(f"MariaDB {version} verified guarded JSON aggregation and its cardinality errors.", flush=True)
            mysql_temporal_precision.verify(client, args.family, directory, env)
            mysql_document_paths.verify(client, args.family, directory, env)


if __name__ == "__main__":
    main()
