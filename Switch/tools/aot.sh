#!/bin/bash
set -euo pipefail
export PATH=$DEVKITPRO/devkitA64/bin:$PATH
compiler=/sdk/dotnet_runtime/artifacts/bin/mono/linux.x64.Debug/cross/linux-x64/libnx-arm64/mono-aot-cross
cd /work
: >mono_aot.log
for file in output/*.dll; do
    echo "AOT $file"
    "$compiler" --path=output/ --aot=full,static,direct-icalls,direct-pinvoke,tool-prefix=aarch64-none-elf- "$file" >> mono_aot.log
    test -s "$file.o"
done
