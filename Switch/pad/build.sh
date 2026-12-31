#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../.."
image=$(cat "${NX_DEV_ROOT:-../Switch_Games_Devs}/scripts/image")
umask 077
dest="$PWD/.work/nx/pad"
mkdir -p "$dest/exefs"
python3 Switch/pad/configure.py "${1:?supply the Macs private IPv4}" "$dest"
docker run --rm --pull never --platform linux/arm64 --network none -v "$PWD/Switch/pad:/src:ro" \
    -v "$dest:/out" -v "$PWD/Builds/NX/icon.jpg:/icon.jpg:ro" "$image" bash -ec '
cd /out
export PATH="$DEVKITPRO/devkitA64/bin:$DEVKITPRO/tools/bin:$PATH"
sdk="$DEVKITPRO/portlibs/switch"
cc=(aarch64-none-elf-gcc -march=armv8-a+crc+crypto -mtune=cortex-a57 -mtp=soft -fPIE
    -D__SWITCH__ -O2 -Wall -Wextra -Werror -ffunction-sections -fdata-sections
    -I. -I"$DEVKITPRO/libnx/include" -I"$sdk/include" -L"$sdk/lib" -L"$DEVKITPRO/libnx/lib"
    -specs="$DEVKITPRO/libnx/switch.specs")
"${cc[@]}" /src/module.c -lsodium -lnx -o pad.elf
aarch64-none-elf-size pad.elf
elf2nso pad.elf exefs/main
npdmtool module.json exefs/main.npdm
build_pfs0 exefs exefs.nsp
"${cc[@]}" /src/start.c -lnx -o start.elf
nacptool --create "SimGT NX - Pad test" "SimGT" "0.1.0" start.nacp
elf2nro start.elf SimGT-NX-Pad.nro --icon=/icon.jpg --nacp=start.nacp
'
chmod 600 "$dest"/{exefs.nsp,pad.elf,pair.h,key}
