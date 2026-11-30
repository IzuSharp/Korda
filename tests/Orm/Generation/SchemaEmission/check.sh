#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../../../.."
output="$(mktemp -d)"
trap 'rm -rf "$output"' EXIT
fixture=tests/Orm/Generation/SchemaEmission
dotnet run --project "$fixture/SchemaEmission.csproj" -c Release -- tests/Orm/Schema/Archive.korda-schema.json "$output"
dotnet publish "$fixture/Consumer/Consumer.csproj" -c Release -r linux-x64 -p:PublishAot=true -p:GeneratedSchemaDirectory="$output" -o "$output/native"
"$output/native/Consumer"
