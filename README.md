# 暗夜牧場 (Dark Pasture)

A Diablo-like mobile action game — similar mechanics, 100% original content.
**NOT a Diablo clone. Copyright non-infringement is the highest principle.**

## Locked specs (Step 0)

- **Engine:** Unity 6 LTS, URP pipeline, C#
- **View:** 3D isometric, 45-degree camera follow, mobile portrait first
- **Art direction:** Low-Poly / stylized fantasy (NOT realistic, NOT 2D 8-direction sprites)
- **Assets:** FREE CC0 only — Quaternius, Kenney.nl, Unity Asset Store free packs, Mixamo
  (free animations). Every asset gets a license entry in `ASSET_LICENSES.md`.
- **Audio:** CC0 SFX only (Sonniss GDC, Freesound CC0, OpenGameArt) — never CapCut/剪映
  library sounds, never any Diablo audio.
- **Fonts:** Noto Sans TC / Noto Serif TC only (open-source, commercial OK).
  NEVER package Windows/macOS built-in fonts.
- **Monetisation:** none in MVP. Single-player offline only. No multiplayer, no backend.

## Copyright red lines (never do these)

- NEVER use Diablo 2 place / NPC / monster / equipment / set / rune names
  (e.g. Blood Moor, Rogue Encampment, Horadric Cube, Stone of Jordan, Andariel, Diablo).
- NEVER copy Diablo 2 art, models, signature HUD (blood/mana orbs with demon/angel
  statues), music, SFX, or numerical tables.
- NEVER write "Diablo 2 style" in any AI prompt or asset description.
- NEVER claim to be a Diablo remake / mobile version. No "Diablo" / "D2" in the
  game name, icon, or store copy.
- Class names use generic words only (e.g. 遊俠 / 獵手 / Ranger).

## Game (MVP scope)

- **Working title:** 暗夜牧場 (Dark Pasture)
- **Class 1:** original archer (Ranger) — normal shot / Multishot / dodge roll / potion
- **Map 1:** one fixed dark pasture map (original layout, own "cursed pasture" theme)
- **Monsters:** 3 types + 1 boss (added in Phase 3)
- **Core loop:** move + kite, Multishot fan (5–11 piercing arrows), kill groups,
  XP/level, loot with random affixes (white/blue/yellow/orange rarity + loot beams)

## Phases

- **Phase 1 (current): GRAY-BOX prototype, NO art.** Capsule archer, flat square map,
  square monsters. Tune the core fun: kiting + one Multishot clearing a group.
- **Phase 2:** free 3D art + Mixamo actions + VFX + SFX; WebGL build for browser test
  + real-phone touch/FPS test.
- **Phase 3:** loot + equipment + levelling loop + 1 elite/mini-boss (5–10 min loop).
- **Phase 4:** expand ONLY if the small version is fun enough to replay.

## Controls (mobile)

- Left: virtual joystick (move)
- Right: normal attack / Multishot / dodge roll / potion buttons
- Desktop (testing only): WASD + mouse aim, Space = Multishot, Shift = dodge

## Build

- Unity 6 LTS + URP. WebGL via GitHub Actions + GameCI (`.github/workflows/`).
- No GPU needed for headless builds. Unity Editor visual work is NOT done on this VM.

## Asset license list

See `ASSET_LICENSES.md` — every model/image/SFX/font gets: filename, source URL,
license type (CC0 / CC BY / self-made), attribution needed?
Anything with unclear origin NEVER enters the release build.
