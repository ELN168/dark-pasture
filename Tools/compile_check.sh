#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
STUB_FILE="${PROJECT_ROOT}/Tools/Stubs/UnityEngineStubs.cs"
SCRIPTS_DIR="${PROJECT_ROOT}/Assets/Scripts"

mapfile -t CS_FILES < <(find "${SCRIPTS_DIR}" -type f -name '*.cs' | sort)
if [ "${#CS_FILES[@]}" -eq 0 ]; then
    echo "[compile_check] No C# files found under ${SCRIPTS_DIR}."
    exit 1
fi

OUT_DLL="$(mktemp /tmp/dark_pasture_check_XXXXXX.dll)"
trap 'rm -f "${OUT_DLL}"' EXIT

# Locate local Unity Editor install (prefer explicit override, ~/workspace/unity-editor, or sibling ../unity-editor)
UNITY_EDITOR_ROOT=""
for candidate in \
    "${UNITY_EDITOR_DIR:-}" \
    "${HOME}/workspace/unity-editor" \
    "${PROJECT_ROOT}/../unity-editor"; do
    if [ -n "${candidate}" ] && [ -x "${candidate}/Editor/Data/MonoBleedingEdge/bin/mcs" ]; then
        UNITY_EDITOR_ROOT="${candidate}"
        break
    fi
done

if [ -n "${UNITY_EDITOR_ROOT}" ]; then
    MCS="${UNITY_EDITOR_ROOT}/Editor/Data/MonoBleedingEdge/bin/mcs"
    UDIR="${UNITY_EDITOR_ROOT}/Editor/Data/Managed/UnityEngine"
    NETSTD="${UNITY_EDITOR_ROOT}/Editor/Data/NetStandard/ref/2.1.0/netstandard.dll"
    UI_DLL="${UNITY_EDITOR_ROOT}/Editor/Data/Resources/PackageManager/ProjectTemplates/libcache/com.unity.template.3d-cross-platform-17.0.12/ScriptAssemblies/UnityEngine.UI.dll"
    if [ ! -f "${UI_DLL}" ]; then
        UI_DLL="$(find "${UNITY_EDITOR_ROOT}/Editor/Data/Resources/PackageManager/ProjectTemplates" -name "UnityEngine.UI.dll" 2>/dev/null | head -n 1 || true)"
    fi

    echo "[compile_check] Compiling ${#CS_FILES[@]} scripts with Unity MonoBleedingEdge mcs + real Unity DLLs..."
    "${MCS}" -nostdlib -target:library -define:UNITY_EDITOR -warn:4 -out:"${OUT_DLL}" \
        -r:"${NETSTD}" \
        -r:"${UDIR}/UnityEngine.CoreModule.dll" \
        -r:"${UDIR}/UnityEngine.AudioModule.dll" \
        -r:"${UDIR}/UnityEngine.PhysicsModule.dll" \
        -r:"${UDIR}/UnityEngine.ParticleSystemModule.dll" \
        -r:"${UDIR}/UnityEngine.ImageConversionModule.dll" \
        -r:"${UDIR}/UnityEngine.InputLegacyModule.dll" \
        -r:"${UDIR}/UnityEngine.TextRenderingModule.dll" \
        -r:"${UDIR}/UnityEngine.UIModule.dll" \
        -r:"${UDIR}/UnityEngine.IMGUIModule.dll" \
        -r:"${UDIR}/UnityEngine.AnimationModule.dll" \
        -r:"${UDIR}/UnityEditor.CoreModule.dll" \
        -r:"${UI_DLL}" \
        "${CS_FILES[@]}"
    echo "[compile_check] SUCCESS: 0 compile errors (${#CS_FILES[@]} scripts, real Unity DLLs)."
    exit 0
fi

if ! command -v mcs >/dev/null 2>&1; then
    echo "[compile_check] Neither Unity Editor MonoBleedingEdge mcs nor system 'mcs' was found on this host."
    echo "[compile_check] Skipping syntax compilation against stubs. Run inside Unity 6 LTS or install mono-mcs to verify."
    exit 0
fi

echo "[compile_check] Compiling ${#CS_FILES[@]} scripts + UnityEngineStubs.cs with system mcs..."
mcs -target:library -define:UNITY_EDITOR -warn:4 -out:"${OUT_DLL}" "${STUB_FILE}" "${CS_FILES[@]}"
echo "[compile_check] SUCCESS: 0 compile errors."
