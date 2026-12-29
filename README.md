# DON'T BITE — 3D Tactical Peek-Discipline Booth Trainer

> **Cloud9 × JetBrains: Sky's The Limit Hackathon 2026 — Category 3: Event Mini Game**
> **Built with Unity 6 (URP / WebGL) & JetBrains Rider 2026.3.2.1**

**[▶ Play Live (WebGL)](https://naanman-git.github.io/dont-bite-dday-shooter/)** · **[Booth Leaderboard (`board.html`)](https://naanman-git.github.io/dont-bite-dday-shooter/board.html)** · **[GitHub Repository](https://github.com/Naanman-git/dont-bite-dday-shooter)**

![Don't Bite 3D Normandy beachfront cover-shooter gameplay](docs/media/gameplay.png)

*Note: Run `Tools → Coastal Front → Build WebGL (GitHub Pages)` inside Unity to publish/refresh the WebGL build in `docs/`.*

---

## What It Is

**Don't Bite** turns classic esports **peek discipline & trigger timing** (inspired by tactical shooters like VALORANT and CS) into a fast, zero-tutorial **3D beachfront cover-shooter** for live event booths.

One player takes cover behind a shell-damaged red-brick wall facing a Normandy coastal bunker, sandbag nest, and ruined brick wall—complete with **animated skeletal soldiers**, **3D ocean wave shaders**, **layered gunfire acoustics**, **Free Cam spectator mode (`V`)**, **3-letter player callsigns (`ACE`)**, and a **zero-Wi-Fi dual-screen leaderboard (`BroadcastChannel`)**.

---

## 30-Second Judge Quickstart

1. Open the live WebGL link (or press **▶ Play** in `Runner/Assets/Scenes/CoastalFront.unity`).
2. Enter an optional 3-letter **Player Tag** (auto-assigns `P01`–`P99` if blank).
3. Pick **PLAY BOOTH • 1:15** (approachable kiosk mode) or **COMPETITIVE • 2:30** (strict aim, 15 enemies, tougher scoring).
4. **Hold `Space` / `S` / Right-Click** to duck safely behind cover; **release or Left-Click** to peek and fire (`6`-round mag, `R` to reload, `Z` to zoom, `A`/`D` to strafe).
5. Watch for the **red glint warning** before enemies fire—getting hit costs clock time and resets your streak!
6. Press **`B`** (or open [`board.html`](https://naanman-git.github.io/dont-bite-dday-shooter/board.html) on a second monitor) for the live **Booth Leaderboard**, **`C`** for **Controls & Rules**, and **`V`** to fly around the **150m × 82m Normandy coast in Free Cam** while 8 AI skirmishers fight!

---

## Booth Mode (`1:15`) vs Competitive Mode (`2:30`)

Every player finishes with a strictly comparable fixed-length clock (no early death—`0 HP` triggers a stagger reset and clock penalty).

| Rule | Booth Mode (`1:15`) | Competitive Mode (`2:30`) |
|---|---|---|
| Total Enemies | `9` (`3 × 3` spawns, `100 HP`) | **`15` (`3 × 5` spawns, `125 HP`)** |
| Aim Assist | Magnetic fallback enabled | **Off (strict hitbox raycast)** |
| Body / Headshot / Kill | `100 / 180 / 250` | **`60 / 135 / 150`** |
| Streak Multiplier Cap | `×5` (`+50/100/150/250` bonus) | **`×3` (`+25/50/90/150` bonus)** |
| Final 15s Surge | `×2` on hits & streak bonus | `×2` on hits & streak bonus |
| Armored Helmet *(final spawn)* | `+75` crack bonus | **`+50` crack bonus** |
| Victory Speed Bonus | `+50 pts/s` remaining | **`+30 pts/s` remaining** |
| Miss Penalty | Streak reset | **Streak reset + `-20 pts`** |
| Hit / Stagger Penalty | `-20 HP`, `-4s` (`-6s` stagger) | **`-25 HP`, `-6s` (`-9s` stagger)** |
| Peek Speed & Fake Rate | `1.85→1.25s`, `25%` fakes | **`1.30→0.85s`, `38%` fakes** |
| Danger Glint & Fake Cue | `0.58s` glint | **`0.38s` glint, no chevron on fakes** |

---

## Controls

| Action | Desktop | Mobile / Touch |
|---|---|---|
| Duck / Peek | Hold `Space` / `S` / Right-Click | Hold `HOLD DUCK` button |
| Fire (`6 / 6` mag) | Release `Space` or Left-Click | Tap targets |
| Move Behind Cover | `A` / `D` | Touch D-pad |
| Reload (`1.25s`) | `R` | Tap `Reload (R)` button |
| Scope / ADS Zoom | `Z` | Tap `Zoom (Z)` button |
| Controls & Rules | `C` | Tap `?` button |
| Booth Board (`BroadcastChannel`) | `B` (or open `board.html`) | — |
| Free Cam Spectator | `V` (`WASD` fly, drag look, `Q`/`E`, `Shift`) | — |

---

## Technical Highlights & JetBrains Rider Workflow

- **JetBrains Rider 2026.3.2.1** connected as Unity's External Script Editor (`com.unity.ide.rider`), used for C# gameplay engineering (`DontBite.cs`, `FrontHud.cs`, `FrontAudio.cs`, `BeachDiorama.cs`, `BeachScenery.cs`, `FrontAtmosphere.cs`), HLSL shader authoring (`Ocean.shader`, `FireGlow.shader`, `SoftGlow.shader`, `Dusk.shader`, `Smoke.shader`), Roslyn build checks, and Unity Play Mode debugging.
- **Custom URP Shaders (WebGL-safe GLSL ES 3.0):**
  - `Ocean.shader`: Multi-directional 3D vertex wave swells, Fresnel sky reflection, crest & shoreline surf foam (zero horizontal striping).
  - `FireGlow.shader` & `SoftGlow.shader`: Additive flickering flame tongues, muzzle star flashes, ballistic sparks, translucent rain, and low coastal sea mist.
  - `Dusk.shader`: Overcast Normandy skybox with layered cloud break.
- **Procedural Skeletal Fixes & Optimization:**
  - `LateUpdate()` two-hand rifle lock (`AlignWeaponRig`) with high-ready `portArms` crouch stance so rifles never clip cover walls.
  - Drift-free procedural lateral crouch/walk leg stride (`UndoPlayerWalkStride` / `ApplyPlayerWalkStride`).
  - Runtime mesh cleanup removing inner bare-leg bleed and cross-leg bridging triangles on `BritishSoldier`.
  - Brotli WebGL compression with JS decompression fallback for zero-config **GitHub Pages** hosting.
- **Zero-Wi-Fi Dual-Screen Booth Sync:** `BoothSync.jslib` broadcasts live score/round snapshots over `BroadcastChannel('dont-bite-booth')` (+ `localStorage` fallback) to `board.html`.
- **Synthesized Ballistic Audio (`FrontAudio.cs`):** 3 layered rifle-crack variants (supersonic snap, powder boom, bolt ping, dual coastal echoes, soft-clip saturation, pitch jitter) plus surf/wind ambience and lazy hot-reload-safe clip initialization.

---

## Architecture

- `Runner/Assets/DontBite.cs` — Core fixed-length loop, scoring, weapon-in-hand rig, walk stride, armored enemies, AI skirmish squads, Free Cam, callsigns, and `BroadcastChannel` sync.
- `Runner/Assets/BeachDiorama.cs` — Sculpted `150m × 82m` Normandy beachfront (`BeachTerrain.bytes`), 3D ocean, crater pools, burning Higgins boat wreck, flanking bunkers & landing craft.
- `Runner/Assets/BeachScenery.cs` — PBR material cache, lighting/fog setup, duck/peek camera & Attract Mode parallax drift.
- `Runner/Assets/FrontAtmosphere.cs` — ACES post-processing, sky-fill light, oil smoke plumes, sea mist, rain, sparks, brass casings.
- `Runner/Assets/FrontAudio.cs` — Procedural multi-layered gunfire & coastal SFX.
- `Runner/Assets/FrontHud.cs` — Responsive uGUI HUD (10-segment angled health bars, target chevron, stance pill, controls modal, callsign inputs, live Booth Board overlay).
- `Runner/Assets/Plugins/WebGL/BoothSync.jslib` — WebGL `BroadcastChannel` bridge.
- `Runner/Assets/Editor/WebGlBuilder.cs` — 1-click WebGL exporter targeting `docs/` for GitHub Pages.
- `Tools/build-beach-props.cjs` — Procedural 3D prop & terrain builder generating all `.bytes` meshes under `Runner/Assets/Resources/Front/`.
- `Web/board.html` — Standalone second-monitor booth leaderboard.
