#!/bin/sh
# Компиляция мода против ЗАГЛУШЕК (не настоящих библиотек игры) + негативный тест на read-only MotorStrength.
set -e
D="$(cd "$(dirname "$0")" && pwd)"; MOD="$D/../../build/NezerkoSyringes360"
dotnet build "$D/check.csproj" -p:ModDir="$MOD" -o /tmp/ppg-cc -v q --nologo 2>&1 | grep -E "error|Warn|Error" || true
dotnet build "$D/check.csproj" -p:ModDir="$MOD" -o /tmp/ppg-cc -v q --nologo >/dev/null
echo "OK: мод компилируется против заглушек"
if dotnet build "$D/check.csproj" -p:ModDir="$MOD" -p:Neg=1 -o /tmp/ppg-cc-neg -v q --nologo 2>&1 | grep -q "CS0200"; then
  echo "OK: негативный тест — присваивание MotorStrength отвергается (CS0200)"
else echo "FAIL: заглушки не ловят запись в MotorStrength"; exit 1; fi
dotnet build "$D/check.csproj" -p:ModDir="$MOD" -p:Run=1 -o /tmp/ppg-run -v q --nologo 2>&1 | grep -E "error" || true
dotnet /tmp/ppg-run/check.dll "$MOD"
rm -rf "$D/obj" "$D/bin"
