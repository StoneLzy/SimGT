#!/bin/bash
# Run from anywhere. No SD mount, personal files or network inside the compilers.
set -euo pipefail
cd "$(dirname "$0")/.."
target=${1:-all}
case $target in all|M0|M1|Drive|host) ;; *) echo 'Usage: Switch/build.sh [M0|M1|Drive|host|all]' >&2; exit 2;; esac
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
sdk=/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/Resources/Scripting/DotNetSdk
if [[ -x $sdk/dotnet ]]; then export PATH="$sdk:$PATH"; fi
if [[ $target == host || $target == all || $target == M1 ]]; then
    dotnet run --project Switch/m1/Physics.csproj -c Release -p:NX=false
    if [[ $target == host ]]; then exit 0; fi
fi
image=$(cat "${NX_DEV_ROOT:-../Switch_Games_Devs}/scripts/image")
cache="$PWD/.work/nx"
out="$PWD/Builds/NX"
mkdir -p "$out" "$cache"
sips -s format jpeg -s formatOptions 90 -z 256 256 Assets/Art/SimGT.png --out "$out/icon.jpg" >/dev/null
container=(docker run --rm --network none --pull never -v "$PWD/Switch:/src:ro")
if [[ $target == M0 || $target == all ]]; then
    "${container[@]}" --platform linux/arm64 -v "$out:/out" "$image" bash /src/tools/m0.sh
    python3 Switch/tools/check.py M0
fi
for app in M1 Drive; do
    if [[ $target != "$app" && $target != all ]]; then continue; fi
    if [[ ! -x "$cache/runtime/dotnet" || ! -d "$cache/sdk/dotnet_runtime" || ! -d "$cache/mono-nx/.git" ]]; then
        echo 'Missing AOT inputs. Run Switch/tools/bootstrap.sh first.' >&2
        exit 1
    fi
    test "$(git -C "$cache/mono-nx" rev-parse HEAD)" = fec057748af9121d5cf363e772e817908d57c191
    # Isolate old DLLs and objects, including anything removed by the linker.
    work=$(mktemp -d "$cache/build.XXXXXX")
    project=Switch/m1/Physics.csproj
    if [[ $app == Drive ]]; then
        project=Switch/drive/Drive.csproj
        "${NX_PYTHON:-.work/venv/bin/python}" Switch/tools/pack.py "$work/tsukuba.pack"
    fi
    dotnet build "$project" -c Release -p:NX=true -o "$work/managed"
    bash Switch/tools/trim.sh "$work"
    cp "$out/icon.jpg" "$work/"
    managed=("${container[@]}" -v "$cache/sdk:/sdk:ro" -v "$work:/work")
    "${managed[@]}" --platform linux/amd64 "$image" bash /src/tools/aot.sh
    "${managed[@]}" --platform linux/arm64 -v "$cache/mono-nx:/mono:ro" "$image" bash /src/tools/link.sh "$app"
    NX_WORK="$work" NX_OUT="$work/native/aot" python3 Switch/tools/check.py "$app"
    cp "$work/native/aot/SimGT-NX-$app."{elf,nro} "$out/"
    cp "$work/mono_aot.log" "$out/$app-aot.log"
    printf '%s\n' "$work" > "$out/$(echo "$app" | tr A-Z a-z)-work.txt"
done
