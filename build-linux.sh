#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD="${HOME}/dungeon-explorer-build"
DIST="${ROOT}/dist/linux"
VERSION="${1:-1.0.0}"

command -v cmake >/dev/null || { echo "cmake nao encontrado" >&2; exit 1; }
pkg-config --exists sdl2 || { echo "libsdl2-dev nao encontrado (sudo apt install libsdl2-dev)" >&2; exit 1; }
test -f "${ROOT}/local/vendor/libchdr/CMakeLists.txt" || { echo "libchdr nao encontrado" >&2; exit 1; }
test -f "${ROOT}/local/recomp/de1-usa/translated.hpp" || { echo "translated.hpp ausente: rode tools/recompile-boot.mjs primeiro" >&2; exit 1; }

echo "==> Preparando arvore de build em ${BUILD}"
rm -rf "${BUILD}"
mkdir -p "${BUILD}/local/vendor" "${BUILD}/local/recomp"
cp -a "${ROOT}/native" "${BUILD}/native"
cp -a "${ROOT}/local/vendor/libchdr" "${BUILD}/local/vendor/libchdr"
cp -a "${ROOT}/local/recomp/de1-usa" "${BUILD}/local/recomp/de1-usa"

echo "==> Compilando runtime nativo e frontend SDL2"
cmake -S "${BUILD}/native/linux" -B "${BUILD}/build" \
  -DCMAKE_BUILD_TYPE=Release \
  -DCMAKE_INSTALL_PREFIX="${BUILD}/AppDir/usr" \
  -DDE_GENERATED="${BUILD}/local/recomp/de1-usa"
cmake --build "${BUILD}/build" --parallel "$(nproc)"
cmake --install "${BUILD}/build"

echo "==> Montando AppDir"
mkdir -p "${BUILD}/AppDir/usr/share/applications" \
         "${BUILD}/AppDir/usr/share/icons/hicolor/256x256/apps"
cp "${ROOT}/linux/dungeon-explorer.desktop" "${BUILD}/AppDir/usr/share/applications/"
cp "${ROOT}/linux/dungeon-explorer.desktop" "${BUILD}/AppDir/dungeon-explorer.desktop"
cp "${ROOT}/linux/dungeon-explorer.png" "${BUILD}/AppDir/usr/share/icons/hicolor/256x256/apps/"
cp "${ROOT}/linux/AppRun" "${BUILD}/AppDir/AppRun"
chmod +x "${BUILD}/AppDir/AppRun"
ln -sf usr/share/icons/hicolor/256x256/apps/dungeon-explorer.png "${BUILD}/AppDir/.DirIcon"

echo "==> Gerando AppImage"
TOOLS="${HOME}/.cache/dungeon-explorer-tools"
mkdir -p "${TOOLS}"
if [ ! -x "${TOOLS}/appimagetool-x86_64.AppImage" ]; then
  curl -fsSL --retry 3 \
    -o "${TOOLS}/appimagetool-x86_64.AppImage" \
    https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage
  chmod +x "${TOOLS}/appimagetool-x86_64.AppImage"
fi
mkdir -p "${DIST}"
ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 \
  "${TOOLS}/appimagetool-x86_64.AppImage" "${BUILD}/AppDir" \
  "${DIST}/DungeonExplorer-${VERSION}-x86_64.AppImage"
chmod +x "${DIST}/DungeonExplorer-${VERSION}-x86_64.AppImage"

echo "==> Pronto: ${DIST}/DungeonExplorer-${VERSION}-x86_64.AppImage"
