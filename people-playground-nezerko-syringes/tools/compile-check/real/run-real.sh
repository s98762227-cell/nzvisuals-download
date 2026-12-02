#!/bin/sh
# Компиляция мода против НАСТОЯЩЕЙ Assembly-CSharp.dll игры (+ справочные UnityEngine*.dll). Это проверка типов и членов API,
# но НЕ запуск игры. DLL игры проприетарна и в репозиторий/ZIP не входит: путь передаётся параметрами.
# Использование: run-real.sh /путь/Assembly-CSharp.dll /путь/к/UnityEngine/dll
set -e
GAME="$1"; UNITY="$2"; D="$(cd "$(dirname "$0")" && pwd)"; MOD="$D/../../../build/NezerkoSyringes360"
dotnet build "$D/real.csproj" -p:GameDll="$GAME" -p:UnityDir="$UNITY" -p:ModDir="$MOD" -o /tmp/ppg-real -v q --nologo 2>&1 | grep -E "error|Build succeeded" | sort -u
if dotnet build "$D/real.csproj" -p:GameDll="$GAME" -p:UnityDir="$UNITY" -p:ModDir="$MOD" -p:Neg=1 -o /tmp/ppg-real-neg -v q --nologo 2>&1 | grep -q "CS0200.*MotorStrength"; then
  echo "OK: против настоящей DLL запись в MotorStrength отвергается (CS0200)"
else echo "FAIL: настоящая DLL не отвергает запись в MotorStrength"; exit 1; fi
rm -rf "$D/obj" "$D/bin"
