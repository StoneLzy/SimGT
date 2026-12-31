#!/bin/bash
set -euo pipefail
root=$PWD/.work/nx
mono=$root/sdk/dotnet_runtime
core=$mono/src/mono/System.Private.CoreLib/src/ILLink
cd "${1:?expected M1 staging directory}"
"$root/runtime/dotnet" "$mono/artifacts/bin/Mono.Linker/Debug/net9.0/illink.dll" \
  -x "$core/ILLink.Descriptors.xml" -x "$core/ILLink.LinkAttributes.xml" \
  --feature System.Resources.UseSystemResourceKeys true \
  -d "$mono/artifacts/bin/mono/libnx.arm64.Debug" \
  -d "$mono/artifacts/bin/runtime/net9.0-libnx-Debug-arm64" \
  --trim-mode link -a managed/SimGTNX.dll
