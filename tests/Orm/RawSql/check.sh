#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
list=false
if [[ ${1:-} == --list ]]; then list=true; shift; fi
if [[ ${!#:-} == --list ]]; then list=true; set -- "${@:1:$#-1}"; fi
run() {
    if $list; then printf '%q ' "$@"; printf '\n'; else "$@"; fi
}
case "$*" in
    "--mode contracts") run python3 compile.py contracts; exit ;;
    "--mode generator") run python3 compile.py generator; exit ;;
    "--mode native --provider sqlite") projects=(Contracts/Contracts.csproj Native/Sqlite/RawSqlite.csproj) ;;
    "--mode native --provider postgresql") projects=(Native/Postgres/RawPostgres.csproj) ;;
    "--mode native --provider mysql") projects=(Native/MySql/RawMySql.csproj) ;;
    "--mode native --provider mariadb") projects=(Native/MariaDb/RawMariaDb.csproj) ;;
    *) exit 2 ;;
esac
output="$(mktemp -d)"
trap 'rm -rf "$output"' EXIT
for consumer in "${projects[@]}"; do
    run dotnet publish "$consumer" -c Release -r linux-x64 -p:PublishAot=true -p:IlcTreatWarningsAsErrors=true -o "$output"
    run "$output/$(basename "$consumer" .csproj)"
done
