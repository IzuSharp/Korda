#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../../.."
bash tests/Orm/Generation/SchemaEmission/check.sh
python3 tests/Orm/Generation/verify_registrars.py
python3 tests/Orm/Generation/verify_mappings.py
python3 tests/Orm/Generation/verify_schema_inputs.py
python3 tests/Orm/Generation/verify_schema_diagnostics.py
