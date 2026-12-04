# 暗夜牧場 (Dark Pasture) — Phase 1 Gray-Box Prototype Task

You are writing code ONLY. You cannot operate the Unity Editor GUI and there is no
Unity installed on this host. Write all files below into
`/home/hatch/workspace/game-dark-pasture/`. Do NOT modify any file outside that folder.
Do NOT switch accounts or models. Work in small steps and report file-by-file progress.

## Locked specs (must follow exactly)

- Unity 6 LTS, URP, C#. Mobile portrait first. 3D isometric, 45-degree camera follow.
- Low-Poly / stylized fantasy. **NO art in Phase 1 — gray boxes only** (capsules, cubes,
  flat planes, Unity primitives). No textures, no imported models.
- Everything FREE. No paid assets. No new packages beyond URP + Input System (use
  Unity's built-in Input System if needed; otherwise implement touch UI with plain
  Unity UI + `Input.touches` — prefer the simplest approach that compiles).
- **Copyright red lines:** NEVER use Diablo 2 names, art, music, or numbers. NEVER write
  the words "Diablo 2 style" anywhere. Class = generic "Ranger" (遊俠). Map = original
  "dark pasture". All names/text 100% original.
- Code style: clean C#, one class per file, `[SerializeField]` tunables, no magic numbers
  in logic (expose them as fields). All gameplay tuning numbers live in a single
  `BalanceConfig` ScriptableObject-style static class or asset so tuning is one place.

## What to build (all under Assets/Scripts/)

### Core/
- `GameManager.cs` — game states (Playing / GameOver), kill counter, wave/timer,
  references Player + Spawner + Camera. Singleton-lite (static Instance, no DontDestroyOnLoad).
- `PoolManager.cs` — generic object pool for arrows (and later projectiles). Pre-warm,
  Get/Release, auto-expand with a cap. No per-frame allocations in combat paths.
- `BalanceConfig.cs` — ALL tuning numbers in one place: player move speed, arrow speed,
  multishot arrow counts (5/7/9/11 by level), spread angles, pierce counts, cooldowns,
  monster stats (HP/speed/damage per type), spawn interval + density, knockback force,
  potion heal + count. Comment every value with what it does.

### Player/
- `PlayerController.cs` — movement: virtual joystick (left) + WASD/arrows (desktop test).
  CharacterController-based, frame-rate independent, clamped to map bounds. Facing =
  movement or aim direction. No rotation snapping.
- `PlayerCombat.cs` — normal attack (single arrow, auto-aim at nearest monster in range,
  fire rate), Multishot (fan of N piercing arrows, cooldown, object-pooled), dodge roll
  (short i-frames + speed burst, cooldown), potion (heal, limited count, cooldown).
  All attacks use the pool. No `Instantiate`/`Destroy` in combat.
- `PlayerHealth.cs` — HP, damage intake with brief invulnerability window, death event.
- `PlayerStats.cs` — level/XP stub (Phase 3 will fill it; keep a minimal XP counter +
  level-up hook that does nothing yet, clearly marked TODO Phase 3).

### Combat/
- `Arrow.cs` — pooled projectile: straight flight, speed, pierce count (passes through N
  monsters), lifetime, hit → DamageSystem. Straight-line flight (no homing).
- `MultishotSystem.cs` — fan spread: N arrows across a total spread angle (30–45 deg),
  even angular spacing, fired from player toward aim direction. Expose arrow count,
  spread angle, pierce, speed, cooldown as BalanceConfig values.
- `DamageSystem.cs` — static helpers: ApplyDamage(target, amount, knockbackDir, force),
  crit roll (small chance, 1.5x), floating damage numbers hook (keep the hook; actual
  UI text is optional in Phase 1 — do NOT build a full damage-number UI yet, just the
  event + a simple world-space TextMesh fallback if trivial).

### Monsters/
- `MonsterBase.cs` — abstract: HP, speed, damage, knockback resistance, chase player
  (straight-line steering, no pathfinding in Phase 1), attack on contact with cooldown,
  take knockback, flash-white on hit (material color swap, pooled/shared material-safe),
  die → return to pool / deactivate + drop nothing yet (TODO Phase 3).
- `MonsterChaser.cs`, `MonsterSkitter.cs`, `MonsterBrute.cs` — 3 variants by stats only:
  Chaser (balanced), Skitter (fast, low HP, low damage), Brute (slow, high HP, high
  damage, high knockback resistance). Distinct gray-box sizes/colors per type.
- `MonsterSpawner.cs` — spawns groups at map edges, staggered intervals (density is the
  fun lever: groups of 4–8, interval shrinking over time), cap on live monsters,
  stops when player dies. Expose all numbers in BalanceConfig.

### UI/
- `TouchControls.cs` — Canvas (portrait): left virtual joystick (drag to move, dynamic
  origin), right buttons: Attack (hold to auto-fire), Multishot, Dodge, Potion.
  Buttons show cooldown radial fill. Must work with mouse in editor for testing too.
- `HUD.cs` — HP bar, potion count, kill count, elapsed time, wave/group counter.
  Minimal, no fancy art (plain Unity UI, default font is fine for gray-box).

### Camera/
- `IsometricCameraFollow.cs` — 45-degree pitch isometric follow, smooth damp, portrait
  framing (orthographic preferred for stable gray-box feel — use orthographic with a
  tunable size; clamp to map bounds).

## Editor bootstrap (no manual editor work allowed)

- `Assets/Scripts/Editor/BootstrapGrayBox.cs` — an Editor menu item
  `DarkPasture/Build Gray-Box Scene` that generates `Assets/Scenes/Main.unity` ENTIRELY
  from code: flat ground plane (dark green-gray), boundary walls (low gray boxes),
  player capsule (green), a MonsterSpawner, main camera with IsometricCameraFollow,
  one directional light + ambient, EventSystem + Canvas with TouchControls + HUD.
  It must be re-runnable (delete + rebuild the scene). Do NOT hand-write .unity text.

## Project settings

- `ProjectSettings/ProjectVersion.txt` — pin a Unity 6 LTS version that GameCI
  currently supports (verify with a web search first; e.g. 6000.0.x LTS — use the exact
  patch you confirm). Also write minimal `ProjectSettings/ProjectSettings.asset` ONLY if
  you can do it safely (company name "Dark Pasture", portrait orientation, URP);
  if unsure, leave it out and say so — do NOT guess binary/asset formats.
- `ASSET_LICENSES.md` — empty license table template (filename, source URL, license,
  attribution) with one example row filled for Mixamo (free, commercial OK).

## GameCI workflow draft

- `.github/workflows/build-webgl.yml` — GameCI `unity-builder` WebGL build, pinned to the
  SAME Unity version as ProjectVersion.txt, with `allowDirtyBuild: false`, build
  artifact upload, and a comment at the top explaining the repo needs these GitHub
  secrets before it can run: `UNITY_LICENSE` (or `UNITY_EMAIL` + `UNITY_PASSWORD` for
  activation). Keep it minimal and correct; do not invent secret names beyond the
  standard GameCI ones.

## Verification you must do before finishing

1. Re-read every .cs file you wrote and fix: missing `using` directives, undefined
   types, mismatched braces, wrong method signatures.
2. Write `Tools/Stubs/UnityEngineStubs.cs` — MINIMAL stubs ONLY for the UnityEngine /
   UnityEngine.UI / UnityEngine.EventSystems types your scripts reference, so the
   scripts can be syntax-checked with a plain C# compiler on this host (which has no
   Unity). Mark the file clearly: "STUBS FOR LOCAL SYNTAX CHECK ONLY — never include
   in the Unity build" and add a `Tools/compile_check.sh` that compiles
   `Assets/Scripts/**/*.cs` + the stub with `mcs` if present (if `mcs` is missing,
   just note that in your report).
3. Report: list every file created (path + one-line purpose), the Unity version pinned,
   and anything you could NOT verify (e.g. "not compiled against real UnityEngine").

## Do NOT do

- Do NOT create art, import models, or write 2D sprite code.
- Do NOT build Phase 2 (art/VFX/SFX) or Phase 3 (loot/equipment/levelling) systems.
- Do NOT touch anything outside /home/hatch/workspace/game-dark-pasture/.
- Do NOT use the words "Diablo 2 style" anywhere, in any file or prompt.
