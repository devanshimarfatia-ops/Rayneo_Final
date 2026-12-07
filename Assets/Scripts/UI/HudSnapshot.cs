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
            // Exploration income: the chest timer runs live on its own; one manual search tap as on a "?".
            session.Island.TryManualSearch(session.Island.NearestFreeArea(0.5f, 0.5f), out _);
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
                host.Get<ProfilePanel>().ShowSectionForTest(0);
                yield return null;
                Capture(cam, "panel_profile_look");
                host.Get<ProfilePanel>().ShowSectionForTest(1);
                yield return null;
                Capture(cam, "panel_profile_pets");
                host.Current.Close();
            }

            yield return SidebarSequence(session, demo, map, head, cam);
            yield return TrashSequence(session, demo, map, head, cam);
            yield return ExploreSequence(session, demo, map, head, cam);
            yield return BuildingsSequence(session, demo, map, head, cam);
            yield return PetsSequence(session, demo, map, head, cam);

            demo.SetActive(false);
            Debug.Log($"{LogTag} DONE");
            Finish();
        }

        /// <summary>
        /// P3-W2 map sidebar: 900 coins (coin rate level 2 = 730 and exploration 800 affordable, luck 1,000 not),
        /// the whole map with the sidebar, aim at the coin rate box, tap = buy, then aim at the luck box (too dear).
        /// </summary>
        private IEnumerator SidebarSequence(GameSession session, DemoMode demo, TreasureMapView map, Transform head, Camera cam)
        {
            demo.SetTier(0);
            var sidebar = map.GetComponent<UpgradeSidebar>();
            var input = GameInput.InputAdapter.Instance;
            if (sidebar == null || !sidebar.Built || input == null) { Debug.LogError($"{LogTag} no upgrade sidebar"); yield break; }
            // The snapshot scene has no head-aim pointer; add it for these shots (reticle, highlight, tap = buy).
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>();
            session.Core.State.coins = 900;
            head.rotation = Quaternion.Euler(6f, 58f, 0); // a bit down and right: map + sidebar in the shot
            yield return new WaitForSecondsRealtime(0.4f);
            Capture(cam, "sidebar_map");

            yield return AimAt(map, head, UpgradeSidebar.BoxRectTexels(Idle.UpgradeKind.CoinRate).center);
            Capture(cam, "sidebar_aim_coinrate");
            input.Send(GameInput.GameAction.Confirm);
            yield return null; yield return null; yield return null;
            Capture(cam, "sidebar_bought_coinrate");

            yield return new WaitForSecondsRealtime(1.6f); // result hint fades
            yield return AimAt(map, head, UpgradeSidebar.BoxRectTexels(Idle.UpgradeKind.Luck).center);
            Capture(cam, "sidebar_aim_luck_too_dear");
            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(0.3f);
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; }
            yield return null;
        }

        /// <summary>
        /// P3-W6 buildings and ages: the Buildings box + empty plots, the Wilderness list, the three Wilderness buildings,
        /// then for every later age the System line right after the landmark, that age's list (with "Replaces ...") and
        /// the map with its three buildings and landmark. Files: buildings_*, age<N>_*.
        /// </summary>
        private IEnumerator BuildingsSequence(GameSession session, DemoMode demo, TreasureMapView map, Transform head, Camera cam)
        {
            demo.SetTier(0);
            var host = FindObjectOfType<PanelHost>();
            var input = GameInput.InputAdapter.Instance;
            var box = map.GetComponent<BuildingsBox>();
            if (host == null || input == null || box == null || !box.Built) { Debug.LogError($"{LogTag} no Buildings box"); yield break; }
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>();
            var b = session.Buildings;
            session.Trash.SetPieces(6); // a little trash, so the plots stay readable
            session.Core.State.coins = 600;
            head.rotation = Quaternion.Euler(6f, 58f, 0);
            yield return new WaitForSecondsRealtime(0.4f);
            Capture(cam, "buildings_age0_empty");

            yield return AimAt(map, head, BuildingsBox.BoxTexels.center);
            Capture(cam, "buildings_aim_box");
            input.Send(GameInput.GameAction.Confirm);
            yield return null; yield return null; yield return null;
            Capture(cam, "buildings_list_age0");
            host.Buildings.Close();

            string[] slug = { "wilderness", "stone", "iron", "gunpowder", "cyber" };
            for (int age = 0; age < 5; age++)
            {
                if (age > 0)
                {
                    session.Core.State.coins = b.NextLandmarkCost;
                    b.TryBuyLandmark();
                    head.rotation = Quaternion.identity;
                    yield return new WaitForSecondsRealtime(0.3f);
                    Capture(cam, $"buildings_age{age}_system_line");
                    host.SystemLine.Clear();
                    // Open the new age's list before anything is built: rows + "Replaces ..." detail.
                    session.Core.State.coins = b.BuildingCost;
                    host.OpenBuildings();
                    yield return null; yield return null;
                    Capture(cam, $"buildings_list_age{age}");
                    host.Buildings.Close();
                }
                session.Core.State.coins = 3 * b.BuildingCost;
                for (int p = 0; p < 3; p++) b.TryBuyBuilding(p);
                head.rotation = Quaternion.Euler(6f, 58f, 0);
                yield return new WaitForSecondsRealtime(1.5f); // the green flash of the new buildings ends
                Capture(cam, $"buildings_age{age}_{slug[age]}");
            }
            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(0.3f);
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; }
            yield return null;
        }

        /// <summary>
        /// Pets (2026-12-06 review): Profile > Pets with Dog owned and Cat with the Player (Bird not owned), the map sidebar
        /// with the Pet upgrade box (Lv 2), then the map with a little trash at 1800x:
        /// only the Cat beside the Player, walking to a piece, the "+5" after a pickup. Files: pets_*.
        /// </summary>
        private IEnumerator PetsSequence(GameSession session, DemoMode demo, TreasureMapView map, Transform head, Camera cam)
        {
            demo.SetTier(0);
            var host = FindObjectOfType<PanelHost>();
            var view = map.GetComponent<PetsView>();
            if (host == null || view == null) { Debug.LogError($"{LogTag} no PetsView"); yield break; }
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>();
            Profile.Cosmetic Pet(string id) => System.Array.Find(Profile.ProfileSystem.Pets, c => c.id == id);
            session.Trash.SetPieces(0);
            session.Core.State.coins = 1500 + 1500 + 500 + 750;
            session.Profile.BuyAndEquip(Pet("dog"));
            session.Profile.BuyAndEquip(Pet("cat"));
            session.Core.TryBuyUpgrade(Idle.UpgradeKind.Pet);
            session.Core.TryBuyUpgrade(Idle.UpgradeKind.Pet);
            session.Core.State.coins = 1200;
            host.Open(MainHud.ToolId.Profile);
            yield return null; yield return null;
            Capture(cam, "pets_profile_overview");
            var profile = host.Get<ProfilePanel>();
            profile.ShowSectionForTest(1);
            profile.FocusPetForTest("cat");
            yield return null;
            Capture(cam, "pets_profile_cat_with_you");
            profile.FocusPetForTest("none");
            yield return null;
            Capture(cam, "pets_profile_no_pet_row");
            profile.FocusPetForTest("bird");
            yield return null;
            Capture(cam, "pets_profile_bird_locked");
            host.Current.Close();
            yield return AimAt(map, head, UpgradeSidebar.BoxRectTexels(Idle.UpgradeKind.Pet).center);
            Capture(cam, "pets_sidebar_pet_box");

            head.rotation = Quaternion.Euler(6f, 55f, 0);
            yield return new WaitForSecondsRealtime(1.5f); // pets reach their spots beside the Player
            Capture(cam, "pets_map_idle");
            session.Trash.SetPieces(8);
            demo.SetTier(2);
            float t0 = Time.realtimeSinceStartup;
            while (view.WalkingCount == 0 && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            Capture(cam, "pets_map_walking");
            int walked = view.WalkedPickups;
            t0 = Time.realtimeSinceStartup;
            while (view.WalkedPickups == walked && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            yield return new WaitForSecondsRealtime(0.2f);
            Capture(cam, "pets_map_cleared");
            demo.SetTier(0);
            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(0.3f);
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; }
            yield return null;
        }

        /// <summary>Turns the head at a map texel (sidebar boxes included) and waits for the aim pointer to settle.</summary>
        public static IEnumerator AimAt(TreasureMapView map, Transform head, Vector2 texel)
        {
            var rt = map.MapRect;
            Vector3 world = rt.TransformPoint(rt.rect.min + texel * TreasureMapView.TexelPx);
            head.rotation = Quaternion.LookRotation(world - head.position, Vector3.up);
            yield return new WaitForSecondsRealtime(0.4f); // map view needs 0.2 s of looking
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

        /// <summary>
        /// P3-W5 manual + auto exploration: a fresh demo slot after the onboarding (Player waits: "?" on the free areas,
        /// "Tap a ? to explore", the Auto box with its price), aim at a "?", tap = trip (the area blinks, the Player
        /// walks there), aim at the Auto box, tap = bought (box gone, the search keeps running).
        /// </summary>
        private IEnumerator ExploreSequence(GameSession session, DemoMode demo, TreasureMapView map, Transform head, Camera cam)
        {
            demo.SetTier(0);
            var input = GameInput.InputAdapter.Instance;
            session.ResetSlot();
            session.Core.StartChestSearch();
            session.Island.OnSearchStarted();
            session.Core.State.coins = 1200;
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>();
            head.rotation = Quaternion.Euler(6f, 55f, 0);
            yield return new WaitForSecondsRealtime(0.4f);
            Capture(cam, "explore_manual_idle");

            int area = session.Island.NearestFreeArea(0.5f, 0.2f); // bottom-center area
            yield return AimAt(map, head, map.AreaRectTexels(area).center);
            Capture(cam, "explore_aim_area");
            input.Send(GameInput.GameAction.Confirm);
            yield return null; yield return null;
            yield return new WaitForSecondsRealtime(1.2f); // the Player walks over, the area blinks
            yield return WaitForBlink(0.8f);
            Capture(cam, "explore_trip_running");

            yield return new WaitForSecondsRealtime(1.6f);
            yield return AimAt(map, head, AutoExploreButton.BoxTexels.center + new Vector2(0, 1));
            Capture(cam, "explore_aim_auto");
            input.Send(GameInput.GameAction.Confirm);
            yield return null; yield return null; yield return null;
            head.rotation = Quaternion.Euler(6f, 55f, 0);
            yield return new WaitForSecondsRealtime(0.3f);
            Capture(cam, "explore_auto_bought");
            // Auto column switched OFF (review decision 2026-12-06), then back ON.
            var autoCol = map.GetComponent<AutoExploreButton>();
            if (autoCol != null && autoCol.TryTap(out _))
            {
                yield return new WaitForSecondsRealtime(0.3f);
                Capture(cam, "explore_auto_off");
                autoCol.TryTap(out _);
            }
            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(0.3f);
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; }
            yield return null;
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
