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

## Supplied compiler archive (`PPGModCompiler.rar`)

Treated as untrusted. Listed and extracted with path-traversal protection into an empty directory. Nothing from it was executed. Only the archive's own SHA256 and static strings/metadata were examined.

| Item | Value |
| --- | --- |
| Archive size / SHA256 | 26127340 bytes / `c0ef398c07484b7459585fc88a4a57638ac466cfba5b15c47f58b0d56ab79ad3` |
| `PPGModCompiler/PPGModCompiler` | Mach-O x86_64 (**macOS**) .NET single-file bundle, 70517584 bytes, dated 2023-09-27, SHA256 `5f4b2684980391b3672df512ea83626e410a591375bf3cf871056b32bc601b05` |
| Other files | `PPGModCompiler.pdb` and seven macOS `.dylib` runtime libraries (dated 2022-04-14); no Windows files |
| Dependencies seen in the bundle manifest | `ModModels` 1.0.0.0, `WatsonTcp` 5.1.7, Roslyn (`Microsoft.CodeAnalysis`) |

Findings:

- The identifiers `RejectShadyCode`, `ModCompileInstructions` and `CompilerReply` are present, and the transport (WatsonTcp) matches the game's `ModCompilerSockets`. So it is the same family of compiler.
- It is a macOS build. The game on Windows starts `ppgModCompiler\PPGModCompiler.exe` (plus `config.json`). This archive has no such file and cannot be used on Windows.
- Provenance is not verified. A 2023 build is not shown to speak the protocol of game 1.28.61; this was not tested.
- The scanner rules themselves were not reviewed, so nothing here supports equivalence claims about them.
- Repackaging the managed code out of the macOS bundle into a Windows `.exe` was not done. It would be an unverified modification of a third-party component and would not be a verified original.

## Still not verified

Everything about runtime behaviour. The game was not run, and the compiler was not run.

## Needed to continue

The Windows `ppgModCompiler` folder from the same game distribution as 1.28.61a: `PPGModCompiler.exe` and all files next to it. Please send it as a zip, with the SHA256 of `PPGModCompiler.exe` if available. With it, the next steps are a static check of the Windows build against the 1.28.61 protocol, then a hash-checked local installer for the stubs with backup and rollback.
