#!/bin/bash
set -euo pipefail
export PATH="$DEVKITPRO/devkitA64/bin:$DEVKITPRO/tools/bin:$PATH"
name=SimGT-NX-M0
cd /out
aarch64-none-elf-gcc -march=armv8-a+crc+crypto -mtune=cortex-a57 -mtp=soft -fPIE \
    -D__SWITCH__ -O2 -g -Wall -Wextra -Werror -ffunction-sections \
    -I"$DEVKITPRO/libnx/include" -L"$DEVKITPRO/libnx/lib" \
    -specs="$DEVKITPRO/libnx/switch.specs" /src/m0/main.c -lnx -o "$name.elf"
nacptool --create 'SimGT NX M0 - Input & SD' 'SimGT' '0.1.1' "$name.nacp"
elf2nro "$name.elf" "$name.nro" --icon=icon.jpg --nacp="$name.nacp"
