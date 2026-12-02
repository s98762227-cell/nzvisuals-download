#!/usr/bin/env bash
# Builds the Windows x64 portable ZIP.  Needs Godot 4.4.1 + matching export templates.
#   GODOT=/path/to/godot tools/build_windows.sh
set -euo pipefail
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot}
OUT=build/TacOps
rm -rf "$OUT" && mkdir -p "$OUT" dist
mise exec blender@latest -- blender -b -P tools/make_models.py -- assets/models 2>/dev/null || echo "blender not available: using committed .glb files"
"$GODOT" --headless --path . --import
"$GODOT" --headless --path . --export-release "Windows Desktop" "$OUT/TacOps.exe"
cp docs/README_PLAYER.txt "$OUT/README.txt"
cp docs/THIRD_PARTY.txt "$OUT/THIRD_PARTY.txt"
rm -f dist/TacOps-win64.zip
python3 -c "import shutil;shutil.make_archive('dist/TacOps-win64','zip','build','TacOps')"
ls -la dist
