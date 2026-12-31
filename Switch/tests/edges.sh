#!/bin/bash
# Run after mac.sh. Use the exact host pack and compiled shaders it checked.
set -euo pipefail
cd "$(dirname "$0")/../.."
sdk=/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/Resources/Scripting/DotNetSdk
if [[ -x $sdk/dotnet ]]; then export PATH="$sdk:$PATH"; fi
base="$PWD/.work/nx/mac"
out=$(mktemp -d "$PWD/.work/nx/edges.XXXXXX")
echo "Pre-HUD images and scores in $out"
for mode in test ref; do
    mkdir "$out/$mode"
    (
        cd "$out/$mode"
        ln -s "$base/circuits.pack" circuits.pack
        unset NX_AA_REFERENCE NX_LAB_FD
        if [[ $mode == test ]]; then
            NX_COMPARE_HIGH=1 NX_FRAMES=8930 NX_LAB=sg-aa dotnet "$base/SimGTNX.dll" >run.log
        else
            NX_AA_REFERENCE=1 NX_FRAMES=2150 NX_LAB=sg-aa dotnet "$base/SimGTNX.dll" >run.log
        fi
    )
done
"${NX_PYTHON:-.work/venv/bin/python}" Switch/tests/edges.py "$out"
