#!/bin/zsh
# Build a new player without overwriting the installed or archived release.
set -eu
cd "${0:A:h}/.."
version=$(awk '/^m_EditorVersion:/ {print $2;exit}' ProjectSettings/ProjectVersion.txt)
editor="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
export SIMGT_BUILD="${SIMGT_BUILD:-$PWD/Builds/Local/SimGT.app}"
[[ "$SIMGT_BUILD" == /* ]] || SIMGT_BUILD="$PWD/$SIMGT_BUILD"
[[ "$SIMGT_BUILD" == *.app && ! -e "$SIMGT_BUILD" && ! -L "$SIMGT_BUILD" ]] || {
    echo "Choose a new .app path with SIMGT_BUILD. Refusing to replace $SIMGT_BUILD" >&2
    exit 2
}
[[ -x "$editor" ]] || { echo "Set UNITY_EDITOR to the Unity $version executable." >&2; exit 2; }
python3 Tools/restore.py --check
mkdir -p "${SIMGT_BUILD:h}" .work/logs
log="$PWD/.work/logs/build-macos.log"
if ! "$editor" -batchmode -quit -projectPath "$PWD" -buildTarget StandaloneOSX \
    -executeMethod SimGT.Editor.ClubBuild.Player -logFile "$log"; then
    echo "Unity build failed. See $log" >&2
    exit 1
fi
python3 Tests/Release.py "$SIMGT_BUILD" --log "$log"
echo "Built $SIMGT_BUILD"
