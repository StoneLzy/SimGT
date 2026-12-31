#!/bin/bash
set -euo pipefail
export MONO_NX_ROOT=/sdk/dotnet_runtime ICU_NX_INSTALL_DIR=/sdk/icu/libnx
cd /work
mkdir -p native/aot/source native/aot/romfs
cp -r /mono/native/shared native/
cp /mono/native/aot/Makefile native/aot/
cp /mono/LICENSE output/*.dll "$ICU_NX_INSTALL_DIR/share/icu/77.1/icudt77l.dat" native/aot/romfs/
cp icon.jpg native/aot/
# Use upstream initialization, module registration and cleanup.
sed '/io_debugf("Loading assembly/d' /mono/native/aot/source/main.c >native/aot/source/main.c
sed -i '/^    heap_debug();/d' native/shared/core.c
if [[ ${1:-M1} == Drive ]]; then
    cp /src/drive/*.{cpp,h} native/aot/source/
    cp /src/drive/aot_config.ini circuits.pack native/aot/romfs/
    sed -i 's/-pthread -lnx -lm -lstdc++/-pthread -lfreetype -lbz2 -lpng16 -lharfbuzz -lzstd -lz -lglad -lEGL -lglapi -ldrm_nouveau -lnx -lm -lstdc++/' native/aot/Makefile
    sed -i 's@-I$(ICU_NX_INSTALL_DIR)/include@-I$(ICU_NX_INSTALL_DIR)/include -I$(DEVKITPRO)/portlibs/switch/include/freetype2@' native/aot/Makefile
    target=SimGT-NX-Drive
    version=$(awk -F'"' '/^#define SIMGT_NX_VERSION/ { print $2 }' /src/drive/version.h)
    title="SimGT NX - Drive $version"
else
    cp /src/capture.h native/aot/
    cp /src/m1/screen.c native/aot/source/
    cp /src/m1/aot_config.ini native/aot/romfs/
    sed -i '/MonoDomain \*domain = NULL;/i\    extern void nx_begin(void); nx_begin();' native/aot/source/main.c
    target=SimGT-NX-M1
    title='SimGT NX M1 - Physics'
    version=0.1.1
fi
sed -n "s/^Linking symbol: '\\([^']*\\)'\\./STATIC_MONO_SYM(\\1);/p" mono_aot.log >native/aot/source/mono_symbols.h
test "$(wc -l <native/aot/source/mono_symbols.h)" = "$(ls output/*.dll | wc -l)"
cd native/aot
ln -sfn ../../output output
make -j4 TARGET="$target" APP_TITLE="$title" APP_AUTHOR=SimGT APP_VERSION="$version"
