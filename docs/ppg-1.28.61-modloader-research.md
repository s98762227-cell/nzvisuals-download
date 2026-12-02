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

## Alternative compile/load paths in this assembly (re-checked)

Searched the 1.28.61 `Assembly-CSharp.dll` (same SHA256 as above) for other ways to compile or load C# code:

- Assembly references: no `Microsoft.CodeAnalysis`/Roslyn, no `Microsoft.CSharp`/CodeDom, no `System.Reflection.Emit`, no Mono.CSharp. The only mod-related references are `ModModels` and `WatsonTcp` (the legacy compiler protocol).
- No calls to `Assembly.Load`, `Assembly.LoadFrom`, `Assembly.LoadFile` or `AssemblyBuilder`. No plugin or bootstrap discovery.
- `HappyTypeBinder` (contraption deserialisation) blocks `System.Reflection`, `System.IO`, `Microsoft` and similar namespaces. It is a safety measure, not a loader.
- The new architecture is `IModLoader` / `IModSource` / `ModLoaderRegistry` with `mod.json`. The only registered loader is `LuaModLoader`, named "Lua (inactive)"; `LuaModInfo` describes Lua modules, not C# scripts. Nothing in this assembly adds other loaders. Other assemblies in `Managed` could call `ModLoaderRegistry.AddLoader`; that is not known.
- Conclusion for this DLL: **no built-in C# compiler exists**. The only compile path is the legacy `[Obsolete]` request to an external process, and its callers are dead. The absence applies to this DLL only; other `Managed` assemblies were not seen.

## Public evidence on intent (developer posts, Steam news API, app 1118200)

- 2026-09-24 "Incident recap": malware spread through Workshop C# mods. The developer states that the game "relied on internal checks to detect suspicious mods. This system has failed", that C# mods are no longer supported, and that existing mods "will no longer be loaded natively". A Lua layer is planned, extendable later.
- 2026-10-27 "1.28 - Careful reopening": "the most recent version of the game prevents the loading of mods or any C# code" and "The old modding system has been disabled permanently". It also warns against third-party loaders and older versions.
- 2026-11-27 update summary: mods are not back yet; the Lua layer is in progress.

Correction of the earlier conclusion: the stubs in 1.28.61 are a deliberate removal by the developer, not a missing external component. The earlier request for `PPGModCompiler.exe` was withdrawn. The supplied macOS archive is not used. A Windows `PPGModCompiler.exe` would only revive the legacy scanner that the developer says failed.

## Decision: local opt-in loader (experimental)

The project owner explicitly allowed re-enabling C# mods locally, while keeping licence, DRM, anti-cheat, Steam/Workshop restrictions and all other checks. The stock scanner/compiler cannot be restored (the developer calls it failed, and the compiler component is not available in a usable form), so a new, separate chain was built. It is **not equivalent** to the original protection. See `tools/ppgcs/` and `tools/ppgcs/docs/README-WINDOWS.ru.md`.

Findings that shaped the design (all from the supplied 1.28.61 DLL):

- The legacy hooks (`ModificationManager.Invoke`, `InvokeMain`, `ModLoader.Compile/LoadModAt`) have no callers, and nothing consumes `ModificationManager.Modifications`. Calling a mod's `Main()` alone would not add any item. The new catalog code does have a private `CatalogBehaviour.ApplyModification(SpawnableModification, IModInfo, SpawnableAsset)` with no caller.
- Chosen hook: end of `CatalogBehaviour.Populate()`. There the loader runs `OnLoad`/`Main` and feeds the registered modifications to `ApplyModification`.
- The assembly contains an MD5 self-check class (`Managed\tcmdh`, no callers inside this assembly). It is neither bypassed nor modified; whether the game acts on it is unverified.
- The loader never uses `TrustCache`/`RejectShadyCode`. Trust is a separate explicit local approval bound to SHA256 of the sources and of the compiled DLL.

## Verified without the game (private copy of the DLL, automated tests)

- Exact SHA256, required members/signatures and an IL fingerprint of `Populate` are checked before any write; anything else is refused.
- Patch applied to a private copy: the only method whose IL changed is `Populate` (one call appended); install twice is a no-op; rollback is byte-identical.
- Crash injection at every install stage leaves the original DLL and no temp files; corrupt/conflicting backups are never overwritten.
- Chain on a stand-in game assembly (own test code): discover `mod.json` -> Roslyn compile -> scan -> explicit approval -> load -> `OnLoad` once -> `Main` per population -> modification applied -> `AfterSpawn` with valid metadata. Tampered DLL, edited sources, missing approval, `DISABLED`, revoked approval, corrupt approval file and a throwing mod all fail closed.

## Not verified

- Running inside the real game (Unity Mono), on Windows, with the real `tcmdh` check, Unity references, or the Nezerko mod (it targets 1.28.54 and was not compiled against 1.28.61).
- The Windows executable was cross-built and not run on Windows.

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
