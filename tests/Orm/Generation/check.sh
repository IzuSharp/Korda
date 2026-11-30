#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../../.."
python3 tests/Orm/Generation/verify_registrars.py
dotnet run --project tests/Orm/Generation/Discovery/Discovery.csproj -c Release
python3 tests/Orm/Generation/verify_mappings.py
