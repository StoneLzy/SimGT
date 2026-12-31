#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../.."
sdk=/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/Resources/Scripting/DotNetSdk
if [[ -x $sdk/dotnet ]]; then export PATH="$sdk:$PATH"; fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
dir="$PWD/.work/nx/mac"
py=${NX_PYTHON:-.work/venv/bin/python}
mkdir -p "$dir/include"
"$py" Switch/tools/harbour.py --check
"$py" Switch/tools/atlas.py --check
dotnet build Switch/drive/Drive.csproj -c Release -p:NX=false -o "$dir"
if [[ ${1:-} == --replay ]]; then
    NX_REPLAY=${2:?supply frames.csv} exec dotnet "$dir/SimGTNX.dll"
fi
if [[ ! -f "$dir/include/glm/glm.hpp" ]]; then
    docker run --rm --network none --pull never --platform linux/arm64 -v "$dir/include:/sdk" \
        "$(cat "${NX_DEV_ROOT:-../Switch_Games_Devs}/scripts/image")" \
        cp -R /opt/devkitpro/portlibs/switch/include/glm /sdk/
fi
"$py" Switch/tools/pack.py "$dir/circuits.pack"
NX_LAPS_TEST=1 dotnet "$dir/SimGTNX.dll" > "$dir/all-laps.csv"
NX_MOTION_TEST=1 dotnet "$dir/SimGTNX.dll"
NX_REPLAY=Switch/tests/save-0.2.2.csv dotnet "$dir/SimGTNX.dll"
clang++ -std=c++17 -O2 -dynamiclib -Wall -I"$dir/include" -I/opt/homebrew/include -I/opt/homebrew/include/freetype2 -L/opt/homebrew/lib \
    -lfreetype -lpng16 -lzstd -lz -framework OpenGL -framework CoreFoundation -framework CoreGraphics -framework ImageIO \
    Switch/drive/{renderer,platform,audio,trace,lab,probes,journal}.cpp -o "$dir/libsimdrive.dylib"
book=$(mktemp -d "$dir/journal.XXXXXX")
trap 'rm -rf "$book"' EXIT
NX_DRIVER_DIR="$book/records" NX_BOOK_TEST=1 dotnet "$dir/SimGTNX.dll"
"$py" Switch/tests/ghost.py "$dir"
if [[ ${1:-} == --features ]]; then
    # Rule, save, input, screen and classification checks only.
    export NX_CHECK_TYPE=1
    "$py" Switch/tests/smoke.py "$dir"
    "$py" Switch/tests/workshop.py "$dir"
    "$py" Switch/tests/identity.py "$dir"
    "$py" Switch/tests/catalogue.py "$dir"
    "$py" Switch/tests/tuner.py "$dir"
    "$py" Switch/tests/paint.py "$dir"
    "$py" Switch/tests/circuits.py "$dir"
    NX_DRIVER_DIR="$book/school" NX_SCHOOL_TEST=all dotnet "$dir/SimGTNX.dll" > "$dir/school-all.log"
    NX_DRIVER_DIR="$book/guides" NX_SCHOOL_TEST=guides dotnet "$dir/SimGTNX.dll" > "$dir/guides-all.log"
    NX_TEST_TV=1 "$py" Switch/tests/sprint.py "$dir" ui
    "$py" Switch/tests/sprint.py "$dir" ui school guides mastery roadgrain paintwork fleet grid climate cup career enduro
    "$py" Switch/tests/roadgrain.py "$dir"
    exit 0
fi
clang++ -std=c++17 -Wall -Wextra -O2 Switch/tests/resolution.cpp -o "$dir/resolution"
"$dir/resolution"
"$py" Switch/tests/power.py
"$py" Switch/tests/terrain.py
"$py" Switch/tests/smoke.py "$dir"
"$py" Switch/tests/workshop.py "$dir"
"$py" Switch/tests/identity.py "$dir"
"$py" Switch/tests/catalogue.py "$dir"
"$py" Switch/tests/tuner.py "$dir"
"$py" Switch/tests/paint.py "$dir"
"$py" Switch/tests/circuits.py "$dir"
"$py" Switch/tests/sprint.py "$dir"
"$py" Switch/tests/bench.py "$dir"
