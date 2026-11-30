"""Execute the generated nested mapper against the selected MariaDB endpoint."""
from pathlib import Path
import subprocess


def main():
    root = Path(__file__).resolve().parents[4]
    output = root / 'artifacts/orm/nested-mariadb'
    subprocess.run(['dotnet', 'publish', Path(__file__).with_name('MariaDb.csproj'), '-c', 'Release',
                    '-r', 'linux-x64', '-p:PublishAot=true', '-o', output], cwd=root, check=True)
    subprocess.run([output / 'Korda.Orm.Nested.Tests'], cwd=root, check=True)


if __name__ == '__main__':
    main()
