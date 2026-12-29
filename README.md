# Don't Bite — D-Day Beachfront Cover-Shooter

Built for **Cloud9 × JetBrains: Sky's The Limit Hackathon 2026** (*Category 3: Event Mini Game*).

A fast, zero-tutorial third-person cover-shooter set on a stormy Normandy beachfront, built in **Unity `6000.7.1f1` (URP)** targeting **WebGL / WebAssembly** at 60 FPS (plus an optional standalone Three.js prototype in `Web/`).

---

## Gameplay & Modes

- **Zero-tutorial booth loop:** `Attract → Play → Score → Auto-Reset` (`10s`)
- **Two fixed-length competitive modes (no early death):**
  - **Booth Mode:** `75s` (`1:15`)
  - **Competitive Mode:** `150s` (`2:30`)
- **Fixed-length scoring:** Taking suppression hits or shooting a fake peek triggers a brief **stagger + streak multiplier reset** (refilling health at `0 HP`) so every player finishes the full clock and scores are strictly comparable.
- **Tactical rhythm:** **6-round magazine** (`Ammo 6 / 6`), reload (`R` or button) behind cover, watch for the **red optic glint** warning before enemy suppression fire, and aim for **headshots** (`50 dmg`, `180` base crit points, red X hit-marker + helmet dink SFX).
- **Final 15s surge:** `2×` score multiplier during the final 15 seconds.
- **Offline persistent leaderboard:** Separate Top 5 lists for `75s` and `150s` saved via `PlayerPrefs`.

## Controls

| Action | Desktop | Mobile (WebGL / Portrait) |
| --- | --- | --- |
| Duck behind cover | Hold `Space` / `Right-Click` / `S` | Hold `▼ HOLD DUCK` button |
| Peek & aim | Release duck key | Release duck button (`▲ PEEK`) |
| Fire | `Left-Click` crosshair (or release `Space`) | Tap enemy / screen |
| Shift along cover | `A` / `D` | On-screen `A` / `D` pads |
| Reload (`6 / 6`) | `R` | Tap `Reload (R)` button |
| Zoom toggle | `Z` | Tap `Zoom (Z)` button |

## Project Layout

- `Runner/` — Unity `6000.7.1f1` (URP `17.7.0`, Input System `6.7.0`, uGUI `2.7.0`) project
  - `Runner/Assets/DontBite.cs` — Core game loop, 75s/150s modes, 6-round mag, hitboxes, glint telegraph, suppression tracers, leaderboard
  - `Runner/Assets/BeachDiorama.cs` — Stormy Normandy beachfront (damaged brick wall, concrete bunker with warm amber slit & roof MGs, sandbagged MG pit, Czech hedgehogs, barbed wire, reflective puddles, choppy ocean & surf foam)
  - `Runner/Assets/BeachScenery.cs` — Runtime `.bytes` mesh loader (`Resources.UnloadAsset`), PBR material cache, tight duck→peek camera & character pose
  - `Runner/Assets/FrontAtmosphere.cs` — Consolidated ACES post-processing `Volume`, billowing oil smoke, embers, hero & distant WWII warships
  - `Runner/Assets/FrontHud.cs` — Responsive procedural uGUI HUD (`1280×720` + safe-area portrait layout), slanted 10-segment health bars, 4-tick crosshair, red X hit-marker, overhead enemy health bar, floating popups, radial reload ring
  - `Runner/Assets/FrontAudio.cs` — Zero-asset procedural WebGL-friendly SFX bank (gunshot, enemy fire, headshot dink, ricochet, reload click/rack, warning glint, wind)
  - `Runner/Assets/Resources/Front/` — Runtime models, custom HLSL shaders (`Dusk.shader`, `Smoke.shader`), emissive tracer material, and seamless PBR textures (`brick`, `concrete`, `sandmud`, `rust`, `weave`, `wood`, `post`, `earth`)
  - `Runner/Assets/Editor/` — `FrontMaterials.cs` (URP mask swizzling) & `TrenchLighting.cs` (GI baking utility + `FrontSource/Trench*.bytes` moved out of `Resources/`)
- `Web/`, `Tools/`, `Dont-Bite.html`, `Beach-Assault-WASD.html` — Parallel standalone web prototype & mesh/texture build scripts
- `Previews/` — Reference screenshots

## WebGL Optimizations

- Moved `Trench.bytes` / `TrenchLow.bytes` (`~11.1 MB`) out of `Resources/Front/` into `Editor/FrontSource/`
- Unloads runtime `TextAsset` bytes after GPU mesh upload
- Single global URP `Volume` (ACES tonemapping, Bloom `highQualityFiltering: false`, Vignette)
- `1024px` WebGL texture cap, Brotli compression with decompression fallback, dedicated `TracerEmissive.mat` to preserve `_EMISSION` shader variants
- Procedural UI sprites & synthesized SFX keep bundle overhead near zero

## Opening & Running

1. Open `Runner/` in **Unity `6000.7.1f1`** (pair with **JetBrains Rider** for C# editing).
2. Open `Assets/Scenes/CoastalFront.unity` and press **Play**.
3. For WebGL builds: `File → Build Profiles → WebGL → Build`.

## Branches & Tags

- `main` — Stable hackathon build
- `develop` — Integration branch
- `feature/normandy-beachfront` — Beach diorama, PBR textures & warship horizon
- `feature/hud-and-ux` — Angled health bars, crosshair, hit-markers, popups & audio
- `feature/webgl-optimization` — Bundle trimming, ACES Volume & Brotli settings
- Tags: `v0.1.0-initial-audit`, `v1.0.0-hackathon`
