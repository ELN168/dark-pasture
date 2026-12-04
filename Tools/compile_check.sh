#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
STUB_FILE="${PROJECT_ROOT}/Tools/Stubs/UnityEngineStubs.cs"
SCRIPTS_DIR="${PROJECT_ROOT}/Assets/Scripts"

if ! command -v mcs >/dev/null 2>&1; then
    echo "[compile_check] 'mcs' (Mono C# compiler) is not installed on this host."
    echo "[compile_check] Skipping syntax compilation against stubs. Run inside Unity 6 LTS or install mono-mcs to verify."
    exit 0
fi

mapfile -t CS_FILES < <(find "${SCRIPTS_DIR}" -type f -name '*.cs' | sort)
if [ "${#CS_FILES[@]}" -eq 0 ]; then
    echo "[compile_check] No C# files found under ${SCRIPTS_DIR}."
    exit 1
fi

OUT_DLL="$(mktemp /tmp/dark_pasture_check_XXXXXX.dll)"
trap 'rm -f "${OUT_DLL}"' EXIT

echo "[compile_check] Compiling ${#CS_FILES[@]} scripts + UnityEngineStubs.cs with mcs..."
mcs -target:library -define:UNITY_EDITOR -warn:4 -out:"${OUT_DLL}" "${STUB_FILE}" "${CS_FILES[@]}"
echo "[compile_check] SUCCESS: 0 compile errors."
