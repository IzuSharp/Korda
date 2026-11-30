#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
case "$*" in
    "--mode contracts") project=Contracts/Contracts.csproj ;;
    *) exit 2 ;;
esac
output="$(mktemp -d)"
trap 'rm -rf "$output"' EXIT
dotnet publish "$project" -c Release -r linux-x64 -p:PublishAot=true -p:IlcTreatWarningsAsErrors=true -o "$output"
"$output/$(basename "$project" .csproj)"
