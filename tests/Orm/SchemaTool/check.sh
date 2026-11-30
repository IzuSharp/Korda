#!/usr/bin/env bash
set -euo pipefail
[[ $# == 1 && $1 == --offline ]]
root="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$root"
dotnet build src/Orm/SchemaTool -c Release -p:RestoreLockedMode=true
python3 tests/Orm/SchemaTool/offline.py
