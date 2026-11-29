"""Execute the Native AOT nested language fixtures and optional prepared database CLIs."""

import os
from pathlib import Path
import platform
import shlex
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Nested language checks require Linux x64.")
    with tempfile.TemporaryDirectory(prefix="orm-nested-language-") as tmp:
        out, sql = Path(tmp) / "publish", Path(tmp) / "sql"
        subprocess.run(["dotnet", "publish", HERE / "Nested.csproj", "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", out], check=True)
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql], check=True)
        profiles = (("PostgreSql", "KORDA_NESTED_POSTGRES_CLIENT", ["-X", "-qAt", "-F", "\t", "-v", "ON_ERROR_STOP=1"], "SHOW server_version;", "18."),
                    ("MySql", "KORDA_NESTED_MYSQL_CLIENT", ["--batch", "--raw", "--skip-column-names"], "SELECT VERSION();", "8.4."),
                    ("MariaDb", "KORDA_NESTED_MARIADB_CLIENT", ["--batch", "--raw", "--skip-column-names"], "SELECT VERSION();", "11.8."))
        for family, var, flags, ver, prefix in profiles:
            if not os.environ.get(var):
                continue
            command = shlex.split(os.environ[var]) + flags
            def run(query):
                return subprocess.run(command, text=True, check=True, input=query, stdout=subprocess.PIPE).stdout.splitlines()
            assert run(ver)[0].startswith(prefix)
            actual = run((sql / (family + ".sql")).read_text())
            assert actual == ["1\t1", "2\t2", "-1\t3"], actual
            if family == "PostgreSql":
                assert run((sql / "xml.sql").read_text()) == ["1\t1","2\t2"]
                assert run((sql / "udt-sequence.sql").read_text()) == ["kept", "11", "11", "12"]
            print(f"{family} {prefix} verified document table values, ordinality and missing-path defaults.")


if __name__ == "__main__":
    main()
