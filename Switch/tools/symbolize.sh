#!/bin/bash
# Give an ELF path from the exact build that crashed and module-relative PCs.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
elf=${1:?Usage: symbolize.sh binary.elf 0xOFFSET...}
shift
test -f "$elf" && test "$#" -gt 0 || exit 2
for addr in "$@"; do
    [[ $addr =~ ^(0x)?[[:xdigit:]]+$ ]] || exit 2
done
path=$(cd "$(dirname "$elf")" && pwd)/$(basename "$elf")
image=$(cat "${NX_DEV_ROOT:-$root/../Switch_Games_Devs}/scripts/image")
docker run --rm --network none --pull never --platform linux/arm64 -v "$path:/test.elf:ro" \
    "$image" /opt/devkitpro/devkitA64/bin/aarch64-none-elf-addr2line -f -C -i -e /test.elf "$@"
