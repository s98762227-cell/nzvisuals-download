# People Playground 1.28.61a: C# mod loader research

Status: **blocked, no patcher is shipped.** This file only records facts; it contains no game code or binaries.

Applies only to the `Assembly-CSharp.dll` below. Findings for 1.28.54 do not transfer.

| Item | Value |
| --- | --- |
| Source | `D:\People Playground v1.28.61a` (user-supplied) |
| Size | 1193472 bytes |
| SHA256 | `b8483ba2824a98cebc348d4515ab3b43e0773503df9bdb3c3c03133f184951eb` |
| `GameInfo.Version` | 1.28.61 |

The hash was computed from the supplied file. The static analysis was done on that file only. The game was not run.

## What the assembly does

- `ModLoadStep` registers `LuaModLoader` and a `ModFolderSource` on `./Mods`.
- `LuaModLoader` extends `EmptyModLoader`. Its `TryLoadAsync` always returns `false`. Nothing is loaded from `./Mods`.
- `ModificationManager.Invoke(methodName, meta)` returns `false` unconditionally. Entry points (`OnLoad`, `Main`, `OnUnload`) are never called. `ModScript.LoadedAssembly` is never assigned.
- `ModLoader.LoadModAt` and `ModLoader.Compile` have no callers in the assembly.
- The compile path (`ModLoader.TryCompileMod`) is still present. It sends `ModCompileInstructions` to an external process, `PPGModCompiler.exe`. The process is started from the `ppgModCompiler` folder by `CompilerClient` and `ModCompilerSockets`, with the game PID as argument.
- `RejectShadyCode` is a user preference. It is only a flag in the request. The scanner is not in `Assembly-CSharp.dll`; it runs inside `PPGModCompiler.exe`.
- `TrustCache` is a separate, user-driven trust list. It must not be filled automatically.

## Why no loader was written

1. Restoring the stock chain needs two things: patching the stubs above, and the original `PPGModCompiler.exe`. Without the compiler, the shady-code scan cannot run.
2. A home-made compiler and scanner would not be equivalent to the original scan. Shipping it would weaken the checks the task requires to keep. It would also mean running arbitrary mod code with a weaker gate.

## Needed to continue

Whether `ppgModCompiler\PPGModCompiler.exe` exists in the 1.28.61a folder. If it exists, its SHA256 is also needed. Command (PowerShell):

```powershell
Get-ChildItem -Recurse -Filter 'PPGModCompiler*' 'D:\People Playground v1.28.61a' | Get-FileHash | Format-List Path,Hash
```

If nothing is found, the original compiler must come from a legitimate source (the game's own distribution). Only then can a hash-checked local installer with backup and rollback be built.
