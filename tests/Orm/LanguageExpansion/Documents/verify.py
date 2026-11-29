"""Execute the document, array and routine checks from the Linux x64 Native AOT consumer."""

from pathlib import Path
import platform
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Document expression verification requires Linux x64.")
    with tempfile.TemporaryDirectory(prefix="orm-document-sql-") as work:
        subprocess.run(["dotnet", "publish", HERE / "Documents.csproj", "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", work], check=True)
        subprocess.run([Path(work) / "Korda.Orm.LanguageExpansion.Tests"], check=True)


if __name__ == "__main__":
    main()
