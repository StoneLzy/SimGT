#!/bin/bash
# Run from anywhere. No SD mount, personal files or network inside the compilers.
set -euo pipefail
cd "$(dirname "$0")/.."
target=${1:-all}
fast=0
case $target in
    Drive-fast) target=Drive; fast=1 ;;
    all|M0|M1|Drive|host) ;;
    *) echo 'Usage: Switch/build.sh [M0|M1|Drive|Drive-fast|host|all]' >&2; exit 2 ;;
esac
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
    if [[ $app == Drive ]]; then project=Switch/drive/Drive.csproj; "${NX_PYTHON:-.work/venv/bin/python}" Switch/tools/harbour.py --check; "${NX_PYTHON:-.work/venv/bin/python}" Switch/tools/atlas.py --check; fi
    # Desktop tests can compile at the same time. Never share apphost,
    # generated assembly attributes or intermediate DLLs across platforms.
    dotnet build "$project" -c Release -p:NX=true -p:UseAppHost=false \
        -p:BaseIntermediateOutputPath="$cache/obj/$app-nx/" -o "$work/managed"
    cp "$out/icon.jpg" "$work/"
    managed=("${container[@]}" -v "$cache/sdk:/sdk:ro" -v "$work:/work")
    reused=0
    if [[ $app == Drive ]]; then
        py=${NX_PYTHON:-.work/venv/bin/python}
        "$py" Switch/tools/reuse.py "$work/managed/SimGTNX.dll" "$image" > "$work/inputs.sha256"
        if [[ $fast == 1 && -f $out/drive-work.txt ]]; then
            prior=$(cat "$out/drive-work.txt")
            if [[ $prior == "$cache"/build.* && -f $prior/reuse.sha256 ]] &&
               cmp -s "$prior/inputs.sha256" "$work/inputs.sha256" &&
               (cd "$prior" && shasum -a 256 -c -s reuse.sha256); then
                echo "Reusing verified Drive pack and AOT objects"
                mkdir "$work/output"
                cp "$prior"/output/*.dll{,.o} "$work/output/"
                cp "$prior"/{mono_aot.log,circuits.pack} "$work/"
                reused=1
            fi
        fi
        if [[ $reused == 0 ]]; then "$py" Switch/tools/pack.py "$work/circuits.pack"; fi
    fi
    if [[ $reused == 0 ]]; then
        bash Switch/tools/trim.sh "$work"
        "${managed[@]}" --platform linux/amd64 "$image" bash /src/tools/aot.sh
    fi
    "${managed[@]}" --platform linux/arm64 -v "$cache/mono-nx:/mono:ro" "$image" bash /src/tools/link.sh "$app"
    NX_WORK="$work" NX_OUT="$work/native/aot" python3 Switch/tools/check.py "$app"
    if [[ $app == Drive ]]; then
        (cd "$work" && shasum -a 256 inputs.sha256 circuits.pack mono_aot.log output/*.dll{,.o} > reuse.sha256)
        # The managed assembly is keyed by its bytes. Record native source
        # provenance separately so shader-only commits can reuse its AOT.
        git rev-parse HEAD > "$work/revision.txt" 2>/dev/null || echo "unknown" > "$work/revision.txt"
        if ! git diff --quiet HEAD -- Switch Assets/Scripts/Simulation Assets/Scripts/Game/{Pilot,CommandSeason,SeasonProgress,SchoolProgress,Recorder,DriverCard,Registration,ShowroomStock,ShowroomCatalogue,TunerOrders,WeekendPlan,Collection,TyreInventory,TyreStock,WorkshopSession}.cs Assets/Scripts/View/{ChaseResponse,Sunlight,Atmosphere}.cs Assets/Resources/Radiance/{Air,Front,Light}.bytes Assets/Resources/School/*.bytes Assets/Scripts/Frontend/DriverDisplay.cs Assets/Resources/FX/ShiftDial.cginc Assets/Resources/Style/MenuGlyphs.bytes Assets/Resources/FX/{MenuGlyphs,ShiftArc}.shader 2>/dev/null; then
            echo "local changes" >> "$work/revision.txt"
        fi
        cp "$work/revision.txt" "$out/drive-revision.txt"
    fi
    cp "$work/native/aot/SimGT-NX-$app."{elf,nro} "$out/"
    cp "$work/mono_aot.log" "$out/$app-aot.log"
    printf '%s\n' "$work" > "$out/$(echo "$app" | tr A-Z a-z)-work.txt"
done
