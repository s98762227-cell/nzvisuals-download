# TacOps Bodycam (Godot 4.4, GDScript)

Original offline tactical FPS with a bodycam look: bots, 10 modes, cases, gold/silver,
inventory with weapon skins and a local market (no real payments, no online services).
Not affiliated with Standoff 2 or Bodycam; no assets from them. Godot replaced Unity (Unity needs a licence
activation that was not available).

* Engine: Godot 4.4.1, **GDScript only (no .NET)**, Compatibility renderer (OpenGL 3.3, wide hardware support).
* Models: `tools/make_models.py` generates weapons, bot and case with Blender Python → `assets/models/*.glb`.
* Run from source: open the folder in Godot 4.4.x, or `godot --path .`
* Build Windows ZIP: `GODOT=/path/to/godot tools/build_windows.sh` (needs 4.4.1 export templates) → `dist/TacOps-win64.zip`
* Tests: `godot --headless --path . tests/tests.tscn` (72 logic checks);
  bot-match simulation per mode: `godot --headless --path . scenes/match.tscn -- --no-save --autotest=<mode> [--peaceful]`

## Modes - what is really implemented
| Mode | Engine |
|---|---|
| tdm, ffa, arms, capture | own rules each (kill score / free-for-all / weapon ladder of 8 / zone holding) |
| bomb, defuse | shared round engine: plant+timer+defuse, win by elimination/time/explosion; defuse starts with a planted bomb and player on defence |
| survival | bot waves, healing between waves |
| snipers, pistols, shotguns | **TDM rules with weapon restriction** (not separate engines) |

## Limits
One arena, no navmesh (probe-ray avoidance), no multiplayer, placeholder low-poly art and generated sounds,
dead player in round modes just waits for the round end, bomb *explosion* path is simple (timer → round lost),
no in-match economy, Windows executable was exported but **not run on Windows** by the author.
