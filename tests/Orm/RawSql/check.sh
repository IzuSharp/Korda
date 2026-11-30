#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
case "$*" in
    "--mode contracts") exec python3 compile.py contracts ;;
    "--mode generator") exec python3 compile.py generator ;;
    "--mode native --provider sqlite") project=Native/Sqlite/RawSqlite.csproj ;;
    *) exit 2 ;;
esac
output="$(mktemp -d)"
trap 'rm -rf "$output"' EXIT
for consumer in Contracts/Contracts.csproj "$project"; do
    dotnet publish "$consumer" -c Release -r linux-x64 -p:PublishAot=true -p:IlcTreatWarningsAsErrors=true -o "$output"
    "$output/$(basename "$consumer" .csproj)"
done
