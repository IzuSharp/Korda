#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$root"
case "$*" in
    --offline)
        dotnet build src/Orm/SchemaTool -c Release -p:RestoreLockedMode=true
        exec python3 tests/Orm/SchemaTool/offline.py ;;
    "--provider postgresql"|"--provider sqlite"|"--provider mysql"|"--provider mariadb")
        dotnet build src/Orm/SchemaTool -c Release -p:RestoreLockedMode=true
        dotnet build tests/Orm/SchemaTool/LiveFixture -c Release -p:RestoreLockedMode=true
        exec python3 tests/Orm/SchemaTool/live.py "$2" ;;
    *) exit 2 ;;
esac
