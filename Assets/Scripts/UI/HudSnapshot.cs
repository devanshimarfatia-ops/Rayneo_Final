using System.Collections;
using System.IO;
using RayneoIdle.Game;
using UnityEngine;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Editor tool: plays a short scripted scene in the DEMO slot and renders the head camera to PNG files
    /// (Temp/hud_forward.png, hud_map.png, hud_map_open.png) at the glasses' 30 deg view, for layout review.
    /// Started by SmokeTestLauncher (Tools > RayneoIdle > HUD Snapshot, or Temp/hud-snapshot.request).
    /// </summary>
    public class HudSnapshot : MonoBehaviour
    {
        private const string LogTag = "[HudSnapshot]";
        private const int Width = 960, Height = 720; // 4:3 like the 640x480 canvas, 1.5x for readability

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return null;
            yield return null;

            var session = GameSession.Instance;
            var demo = FindObjectOfType<DemoMode>();
            var map = FindObjectOfType<TreasureMapView>();
            var head = UiFactory.FindHead();
            var cam = head != null ? head.GetComponent<Camera>() : null;
            if (session == null || demo == null || map == null || cam == null)
            {
                Debug.LogError($"{LogTag} missing GameSession / DemoMode / TreasureMapView / camera");
                Finish();
                yield break;
            }
            cam.fieldOfView = UiFactory.VerticalFovDeg();

            // Launch flow: offline earnings window (the main slot has a save) -> Start screen -> game.
            var launchHost = FindObjectOfType<PanelHost>();
            if (launchHost != null && launchHost.StartScreen != null && launchHost.StartScreen.IsOpen)
            {
                yield return null;
                Capture(cam, "start_settle");
                GameInput.InputAdapter.Instance.Send(GameInput.GameAction.Confirm);
                yield return new WaitForSecondsRealtime(0.3f);
                Capture(cam, "start_button");
                GameInput.InputAdapter.Instance.Send(GameInput.GameAction.Confirm);
                yield return null; yield return null;
            }

            // Scripted state in the demo slot (never touches the real save).
            demo.SetActive(true);
            session.ResetSlot();
            session.Core.RewardTodo();
            session.Core.AddCoins(1000, Idle.CoinSource.Debug);
            session.Core.TryBuyCoinRate();
            session.Island.PlaceTutorialChest();
            session.Core.StartChestSearch();
            session.Island.OnSearchStarted();
            demo.SetTier(2); // 1800x: first chest in ~10 s
            float t0 = Time.realtimeSinceStartup;
            while (session.Core.State.chestsWaiting < 1 && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);

            // Forward view: capture while the map arrow blink is "on".
            yield return WaitForBlink(0.6f);
            Capture(cam, "hud_forward");

            // Look right at the map.
            head.rotation = Quaternion.Euler(0, 55f, 0);
            yield return null;
            yield return null;
            yield return WaitForBlink(0.8f);
            Capture(cam, "hud_map");

            map.OpenFocused();
            yield return null;
            yield return new WaitForSecondsRealtime(1.2f); // rewards appear one by one
            Capture(cam, "reward_chest");

            // Panels (forward view). Input goes through InputAdapter like the touchpad would.
            head.rotation = Quaternion.identity;
            demo.SetTier(0);
            yield return null;
            var host = FindObjectOfType<PanelHost>();
            var input = GameInput.InputAdapter.Instance;
            if (host != null && input != null)
            {
                var todos = FindObjectOfType<Todo.ZoneTodoService>();
                if (todos != null) { todos.SetZone(Todo.TodoZone.Work); todos.StartVoiceCreate(); }
                host.Open(MainHud.ToolId.Todo);
                input.Send(GameInput.GameAction.Down);
                yield return null; yield return null;
                Capture(cam, "panel_todo");
                host.Current.Close();

                // Make sure there are cards and a pack: open the tutorial chest if it is still on the map.
                for (int i = 0; i < session.Island.State.spots.Count; i++)
                    if (session.Island.State.spots[i].isTutorial) session.Island.OpenAt(i);
                yield return new WaitForSecondsRealtime(1.2f);
                host.Rewards.OpenNextPackForTest();
                yield return new WaitForSecondsRealtime(0.2f);
                Capture(cam, "reward_pack");
                host.Open(MainHud.ToolId.Collection);
                input.Send(GameInput.GameAction.Next);
                yield return null; yield return null;
                Capture(cam, "panel_collection");
                host.Get<CollectionPanel>().ShowPageForTest(1);
                yield return null;
                Capture(cam, "panel_collection_page");
                host.Get<CollectionPanel>().OpenPackForTest();
                yield return null;
                Capture(cam, "panel_pack");
                host.Current.Close();

                host.Open(MainHud.ToolId.Settings);
                input.Send(GameInput.GameAction.Down);
                input.Send(GameInput.GameAction.Confirm);
                input.Send(GameInput.GameAction.Confirm);
                yield return null; yield return null;
                Capture(cam, "panel_settings");
                host.Current.Close();

                host.Open(MainHud.ToolId.Anchors);
                yield return null; yield return null;
                Capture(cam, "panel_anchors");
                input.Send(GameInput.GameAction.Confirm);
                yield return null; yield return null;
                Capture(cam, "panel_anchor_slot");
                host.Current.Close();

                host.Open(MainHud.ToolId.Profile);
                yield return null; yield return null;
                Capture(cam, "panel_profile");
                host.Get<ProfilePanel>().ShowSectionForTest(1);
                yield return null;
                Capture(cam, "panel_profile_look");
                host.Get<ProfilePanel>().ShowSectionForTest(2);
                yield return null;
                Capture(cam, "panel_profile_pets");
                host.Current.Close();
            }

            yield return TrashSequence(session, demo, map, head, cam);

            demo.SetActive(false);
            Debug.Log($"{LogTag} DONE");
            Finish();
        }

        /// <summary>
        /// P3-W1 trash: empty island, then Demo "Skip 8 hours" three times (16 / 32 / 48 pieces, the last one full =
        /// exploring paused), then one piece cleared (exploring resumed).
        /// </summary>
        private IEnumerator TrashSequence(GameSession session, DemoMode demo, TreasureMapView map, Transform head, Camera cam)
        {
            demo.SetTier(0);
            if (map.GetComponent<TrashView>() == null) map.gameObject.AddComponent<TrashView>();
            session.Trash.SetPieces(0);
            head.rotation = Quaternion.Euler(6f, 55f, 0); // look a bit down so the whole map is in the shot
            yield return null; yield return null; yield return null;
            Capture(cam, "trash_0h");
            for (int i = 1; i <= 3; i++)
            {
                demo.SkipOffline();
                yield return null; yield return null;
                if (i == 3) yield return new WaitForSecondsRealtime(3.5f); // let the queued toasts reach "exploring paused"
                Capture(cam, $"trash_skip_{i * 8}h");
            }
            session.Trash.Clear(session.Trash.FirstOccupied(), Idle.TrashClearer.Player);
            yield return null; yield return null;
            yield return new WaitForSecondsRealtime(3f); // "Exploring resumed" toast
            Capture(cam, "trash_cleared_one");
            head.rotation = Quaternion.identity;
        }

        // Waits until Repeat(t, 2*half) is in the first half (the blink "on" phase), plus a small offset.
        private static IEnumerator WaitForBlink(float half)
        {
            while (Mathf.Repeat(Time.unscaledTime, half * 2) > half * 0.6f) yield return null;
        }

        public static void Capture(Camera cam, string name)
        {
            var rt = new RenderTexture(Width, Height, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;

            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", name + ".png"));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
            Debug.Log($"{LogTag} saved {path}");
        }

        private static void Finish()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#endif
        }
    }
}
