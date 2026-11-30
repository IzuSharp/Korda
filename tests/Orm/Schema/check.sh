#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../../.."
test "$(uname -sm)" = "Linux x86_64"
dotnet build tests/Orm/Schema/Portable/Portable.csproj -c Release
output="$(mktemp -d)"
trap 'rm -rf "$output"' EXIT
dotnet publish tests/Orm/Schema/Korda.Orm.Schema.Tests.csproj -c Release -r linux-x64 -p:PublishAot=true -o "$output"
"$output/Korda.Orm.Schema.Tests" tests/Orm/Schema/Archive.korda-schema.json
dotnet run --project tests/Orm/Schema/MetadataHost/MetadataHost.csproj -c Release -- tests/Orm/Schema/Archive.korda-schema.json
