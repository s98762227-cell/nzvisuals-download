#!/usr/bin/env bash
# Builds dist/ppgcs-win-x64.zip (self-contained, no .NET install needed on Windows). Needs the .NET 8 SDK and NuGet access.
set -euo pipefail
cd "$(dirname "$0")"
OUT=dist/ppgcs-win-x64
rm -rf "$OUT" dist/ppgcs-win-x64.zip
dotnet publish src/PpgCs.Tool -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "$OUT"
cp docs/README-WINDOWS.ru.md "$OUT/README-WINDOWS.ru.md"
cp docs/LICENSE-THIRD-PARTY.txt "$OUT/LICENSE-THIRD-PARTY.txt"
( cd "$OUT" && sha256sum ppgcs.exe PpgCs.Loader.dll > SHA256SUMS.txt )
python3 -I -c "import shutil; shutil.make_archive('dist/ppgcs-win-x64', 'zip', 'dist', 'ppgcs-win-x64')"
sha256sum dist/ppgcs-win-x64.zip
