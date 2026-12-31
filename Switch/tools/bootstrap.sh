#!/bin/bash
# Mac arm64 host. All downloaded inputs stay under .work/nx.
set -euo pipefail
cd "$(dirname "$0")/../.."
mkdir -p .work/nx
cd .work/nx
fetch_checked() {
    local file=$1 url=$2 sum=$3
    if [[ ! -f $file ]]; then
        curl -fLSs --retry 2 "$url" -o "$file.partial"
        echo "$sum  $file.partial" | shasum -a 256 -c -
        mv "$file.partial" "$file"
    fi
    echo "$sum  $file" | shasum -a 256 -c -
}
fetch_checked sdk.zip https://github.com/exelix11/mono-nx/releases/download/rel-3/mono-nx-sdk-linux-x64.zip \
    3248d136503e50af337b0ba373771d471fb48a85bf777b5010e570f47de2c098
fetch_checked runtime.tgz https://builds.dotnet.microsoft.com/dotnet/Runtime/9.0.23/dotnet-runtime-9.0.23-osx-arm64.tar.gz \
    293d2fe26d43d731ab03b9bd9f97ce9a75095febaf26abc61db4bc294d943d15
mkdir -p sdk runtime
unzip -qo sdk.zip -d sdk
tar -xzf runtime.tgz -C runtime
if [[ ! -d mono-nx/.git ]]; then
    git clone --depth 1 --branch rel-3 https://github.com/exelix11/mono-nx.git mono-nx
fi
test "$(git -C mono-nx rev-parse HEAD)" = fec057748af9121d5cf363e772e817908d57c191
image=$(cat "${NX_DEV_ROOT:-../../../Switch_Games_Devs}/scripts/image")
for platform in linux/arm64 linux/amd64; do
    docker pull --platform "$platform" "$image"
done
