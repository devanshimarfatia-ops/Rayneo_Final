# RayNeo X3 Pro - Device Findings

Facts verified on real hardware. Read this before relying on any SDK feature.
Add a new entry whenever a device test confirms or disproves something (date + ARDK version).

Hardware / SDK: RayNeo X3 Pro, RayNeo OpenXR ARDK 1.1.2, Unity 2022.3.36f1.

## Project setup (required, or the app breaks)
| Setting | Value | Symptom if wrong |
|---|---|---|
| Launch activity | `com.rayneo.openxradapter.UnityOpenXrActivity` + meta-data `com.rayneo.mercury.app = true` in `Assets/Plugins/Android/AndroidManifest.xml` | App starts as a flat "phone app" |
| `Assets/XR/RayNeoGeneralSettings.asset` touchConfigs key | `platformType` (lowercase) | `SimpleTouchForLite` throws `KeyNotFoundException 'X2_Normal'`, touchpad dead |
| Player > Active Input Handling | **Both** | XR Plugin's `XRInputModule` uses legacy Input and fails |
| Camera Attitude Type (XR Plug-in Management > OpenXR > RayNeoSupport) | SLAM for anchor features | No 6DoF position |

## SLAM / tracking
- (2026-10-11) `Algorithm.GetSlamStatus()` always returns 0 (`FFVINS_INITIALIZING`), even while the
  6DoF pose clearly tracks walking. The runtime only logs `FFVINS state = 0` at startup.
  -> Do not gate features on SLAM status. Keep `Ignore Slam Status` ON in `AnchorZoneBootstrap`.
- (2026-10-18) RayNeo system screenshot / screen recording takes the camera away from SLAM:
  tracking is lost and world-locked content vanishes. To demo anchors, film the lenses with a phone.
- When visual tracking is lost the pose can run away on IMU only (fast jumps). The drift guard in
  `SlamSessionController` treats head speed > 3 m/s as "lost".

## Not available on X3 Pro (ARDK 1.1.2)
- (2026-10-18) Plane detection: `EnablePlaneDetection()` gets no runtime response, `GetPlaneInfo()` always 0.
- No depth, no hit test, no object recognition. Camera is unavailable while SLAM runs.
  -> Anchors are placed at the user's own position, not at a gazed object.
- No persistent spatial anchor / relocalization API.

## System To-do app provider (2026-10-18, undocumented, from the on-device RayNeoNotes.apk)
May change with any firmware update.
- Authority `com.rayneo.notes.TodoContentProvider`, exported, no permission needed.
  Needs a `<queries><provider android:authorities="..."/></queries>` entry on Android 11+.
- No query/insert/update/delete: everything goes through `ContentResolver.call(uri, method, arg, extras)`.
  Result Bundle: `callResult` (bool), `callErrorMessage` (string), `result` (JSON string or bool).
- Methods: `getTodoUnfinished`, `getTodoFinished` (-> `{"list":[...]}`), `todoSetFinished`,
  `todoSetUnfinished`, `deleteTodo` (arg = timestamp), `todoEdit` (arg = item JSON, edits text only),
  `startTodo` (asks the notes app to start its own voice-create flow; only works in some foreground states).
- **No add/create method** (`addTodo` -> `UnSupport Method`).
- (2026-10-19) **`startTodo` works from a 3rd-party app** while it is in the foreground: it opens
  `com.rayneo.notes/.ui.TodoCreateActivity` on top (our app loses focus / pauses), records, recognises
  in the RayNeo cloud (`vui-platform-p.rayneo.com`, language = system language, en-US here), saves the
  todo and returns to our app by itself. Detect the new item by re-reading `getTodoUnfinished` on focus
  and diffing timestamps. Needs network. The system app's own spoken prompt can end up in the
  transcript ("Please describe what to do in a single sentence. ...") when audio plays from the speaker.
- (2026-11-07) **`todoEdit` works from a 3rd-party app**: the game rewrites "(Zone)-text" prefixes (D3); the system
  To-do app shows the new text. **`startTodo` also works while the app runs in SLAM mode**: the voice screen
  opens, returns by itself, SLAM keeps tracking and anchors stay valid.
- Item JSON: `{ "timestamp": long, "updateTimestamp": long, "text": string, "finished": bool }`; key = `timestamp`.
- adb check: `adb shell content call --uri content://com.rayneo.notes.TodoContentProvider --method getTodoUnfinished`

## Speech recognition
- (2026-10-19) **Android `SpeechRecognizer` does NOT work.** The only `RecognitionService`,
  `com.rayneo.live.ai/.wakeup.RayNeoRecognitionService`, is an empty stub (exists only so the
  VoiceInteractionService is valid): `onStartListening` / `onStopListening` / `onCancel` just log and
  never call back. `isRecognitionAvailable` = true and `createSpeechRecognizer` succeeds, but no
  ready / rms / result / error ever arrives.
  -> For voice todos use the system To-do `startTodo` flow (above). For free in-game speech a
  custom engine is needed (Unity Microphone + cloud STT, or offline Vosk).

## Debugging
- The glasses have no log viewer. Read logs over USB: `adb logcat -s Unity`.
- (2026-12-06) adb path on the current PC: `D:/Unity/Hub/Editor/2022.3.36f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`
  (the old PC used `D:/UnityHub/...`).
- (2026-12-06) If `adb devices` lists nothing although the glasses show up as a file device, Windows has not bound the
  glasses' ADB USB interface to the Android driver: register the interface for the driver, replug, accept the prompt.
- (2026-12-06) An APK built on another PC has a different debug key: `adb install -r` fails with
  `INSTALL_FAILED_UPDATE_INCOMPATIBLE`. Uninstall first (deletes the saves; pull them first if needed).
- Project log tags: `[ZoneDetector]`, `[SlamSession]`, `[ModeManager]`, `[SystemTodo]`, `[VoiceTest]`.
- Touchpad taps can be simulated for testing: `adb shell input tap 320 240` fires `OnSimpleTap`.
- (2026-11-07) If the glasses screen is dozing, a launched app sits before rendering (only RayNeoXR / IL2CPP init
  lines). `adb shell input keyevent KEYCODE_WAKEUP` wakes it and the app continues.
- (2026-11-07) For device tests stream the log to the PC: `adb logcat -v time -s Unity:I > device_log.txt`.
- Device logcat ring buffer is only 64 KiB and the touchpad SDK logs every swipe step, so app logs
  scroll away within seconds: read `adb logcat` right after the action, or filter on the PC side.

## Touchpad (SimpleTouchForLite)
- (2026-10-19) Vertical swipe on the X3 Pro temple: physical swipe up fires `OnSwipeUp`, swipe down
  fires `OnSwipeDown` (per-step events, no inversion needed). Used for list navigation in `Test-Voice`.
- (2026-10-19) Horizontal swipe: a physical FORWARD swipe fires `OnSwipeRight`, back fires `OnSwipeLeft`
  (the ARDK maps `LEFT_SWIPE_STEP` -> `OnSwipeRight`). No system setting for swipe direction exists in the ARDK.
  Project convention (forward = left / previous) is in `Assets/Scripts/Common/SwipeMap.cs`.
- (2026-11-07) One swipe on the temple fires 2 step events, usually < 40 ms apart but sometimes > 120 ms;
  `InputAdapter.swipeRepeatGuardSeconds` = 0.18 s keeps it to one move.
- (2026-11-21) A single tap (`OnSimpleTap`) arrives about 0.4-0.6 s after `OnTouchStart` (finger down): the SDK waits
  `MulitTapSpacing` = 0.4 s (`Assets/XR/RayNeoGeneralSettings.asset`, SDK default) to rule out a double tap.
  `OnTouchStart` itself has no delay. In 2 of 11 aim-test taps the head had already left the object when the tap
  arrived, so aim-based selection should use the target at `OnTouchStart`.

## Gaze pointer (XR Plugin LaserBeamDot)
- (2026-11-21) The dot in the middle of the view is the SDK gaze pointer: `XR Plugin` prefab > LaserBeam >
  `LaserBeamDot` (MeshRenderer) + `BeamGraphic` (LineRenderer). It follows head direction, not the eyes.
- Hiding works on device: switch both renderers off in `Camera.onPreCull` every frame (`UI/GazeDotHider.cs`). Unticking
  them once is not enough, the closed-source LaserBeam may switch them back on.
- Every game canvas has an `XRGraphicRaycaster`, so the SDK ray hits our UI and a temple tap sends UI click events to
  what the dot is on. The game has no Button / IPointerClickHandler, so nothing runs twice; keep it that way.
- Head-aim selection with our own reticle on the map works and is usable (aim test, `Assets/Scenes/AimTest.unity`).
  Near object edges the highlight flickers with small head movements (left an object within 0.1-0.5 s).
- (2026-11-22) Same pointer in the game map (`UI/MapAimController`) works for chests and 48 small trash pieces at map
  size M (2.4 m). The map at 2.9 m (about 69% of the view) felt small; 2.4 m was preferred, 2.0 m fills the view and
  the head-locked toolbar overlaps the map bottom.

## Open questions (to test)
- Does the SLAM origin reset per app session? (AnchorZone test 3) Note 2026-11-07: an anchor placed near the
  start point is always "entered" on the next launch, which proves nothing; start elsewhere and walk back.
- How much does the pose drift over 10+ minutes? (test 2)
- Battery / heat cost of continuous SLAM over 20 min? (test 4)
- Does `deleteTodo` work from our app? (used by the anchor voice rename, not checked on device yet)
