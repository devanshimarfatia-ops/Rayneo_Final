# Docs

The design master is the **GDD** Google Doc (English):
https://docs.google.com/document/d/1neT60ecY91JCXXXcK3oA2VLGAo85USD44nZEfYv5wss
Tabs: GDD (whole game), MVP Scope (complete), Prototype 2 Scope (complete), Prototype 3 Scope, Economy Design, Usability Test. The files in `design/` mirror those
tabs and are kept in sync with it.

| Path | What |
| --- | --- |
| `design/GDD.md` | Whole-game design (GDD tab), with the open items table (Q#) |
| `design/MVP_Scope.md` | MVP scope (complete 2026-11-22): demo path, decisions D#, work W#, risks R# |
| `design/Prototype2_Scope.md` | Prototype 2 scope (complete): trash and gradual automation, decisions P#, work P-W#, acceptance |
| `design/Prototype3_Scope.md` | Prototype 3 scope: the build catches up with GDD 2.0, decisions P3-D#, work P3-W#, risks P3-R#, dialogue |
| `design/Usability_Test.md` | Usability test of the Notion to-do integration |
| `design/Economy_Design.md` | Economy design, updated continuously; derivation notes in the appendix |
| `design/Economy.xlsx` | Economy workbook: the source for every number (Params sheet drives the rest) |
| `DEVLOG.md` | Session log, newest first (Done / Decisions / Device findings / Open issues / Next) |
| `DEVICE_FINDINGS.md` | Confirmed RayNeo X3 Pro hardware and SDK facts; read before using any SDK feature |
| `RAYNEO_TODO_PROVIDER.md` | Reverse-engineered interface of the system To-do app content provider |
| `iteration-log/2026-11-07.en.html` | Prototype iteration log with screenshots (open in a browser) |
| `iteration-log/screenshots/` | Screenshots per version: V1 parchment, V2 panels, V3 first APK, latest build |

Scope docs describe one phase each; once a phase is done, its lasting rules belong in `GDD.md`.

The RayNeo OpenXR ARDK is embedded in `Packages/com.unity.xr.rayneo.openxr/` (v1.1.2), so the project
opens on any machine without a local package path.

## Editor controls

Play the `Game` scene in the Editor to test without the glasses. The mouse and keyboard stand in for the head and
the touchpad. None of this is compiled into device builds (`UNITY_EDITOR` / `Application.isEditor`).

| Input | Stands in for | Script |
| --- | --- | --- |
| W / S (hold) | Look up / down, pitch clamped to ±60° | `UI/EditorHeadLook.cs` |
| A / D (hold) | Turn the head left / right | `UI/EditorHeadLook.cs` |
| Right mouse button held + move | Free head look | `UI/EditorHeadLook.cs` |
| Q / E | Snap: look forward / look right at the map (55°) | `UI/EditorHeadLook.cs` |
| Left click, Space, Enter | Tap (Confirm). On the map it taps the target under the reticle | `Input/InputAdapter.cs` |
| Short right click (< 0.3 s, no drag), Esc, Backspace | Double tap (Back) | `Input/InputAdapter.cs` |
| Mouse wheel up, Left arrow | Swipe forward (Prev) | `Input/InputAdapter.cs` |
| Mouse wheel down, Right arrow | Swipe back (Next) | `Input/InputAdapter.cs` |
| Shift + wheel, Up / Down arrows | Swipe up / down | `Input/InputAdapter.cs` |

The cyan dot at the centre of the Game view is the head ray (where the map pointer aims). Keep the Game view
focused (click it once) so it gets the keys.

Debug keys (`Game/IdleDebugKeys.cs`, only in scenes that have it) never use W / A / S / D / Q / E: chest search
moved to F6 and demo slot to F7; the rest are listed in its header and its on-screen help line.
