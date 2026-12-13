#if DAWN_DEVICE_VERIFICATION
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieRoad
{
    // The normal player does not contain this driver. Launch QA packages without flags for
    // manual review. Automated routes use only isolated QA keys, never a player's profile.
    public sealed class DevicePlaythrough : MonoBehaviour
    {
        static string route, output, run;
        public static bool Enabled => route != null;
        static bool TakeBest => route != "weak";
        static int Opening => route == "late" ? 100 : 1;
        readonly List<float> frames = new List<float>(5000);
        static readonly List<RaycastResult> Hits = new List<RaycastResult>(12);
        static string transcript;
        bool finished;
        float deadline;

        static string Argument(string env, string extra)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                return intent.Call<string>("getStringExtra", extra);
#else
            return Environment.GetEnvironmentVariable(env);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Configure()
        {
            route = null;
            transcript = "";
            string requested = Argument("DAWN_TEST_ROUTE", "dawnRoute");
            if (Argument("DAWN_PLAYTHROUGH", "dawnVerify") != "1") return;
            if (requested != "late" && requested != "best" && requested != "weak" && requested != "resume") return;
            run = Argument("DAWN_RUN", "dawnRun") ?? "";
            if (run.Length < 1 || run.Length > 50) throw new ArgumentException("Missing or invalid run id");
            foreach (char c in run)
                if (!char.IsLetterOrDigit(c) && c != '-' && c != '_') throw new ArgumentException("Invalid run id");
            route = requested;
            output = Path.Combine(Application.persistentDataPath, "DawnProof", run);
            if (Directory.Exists(output)) throw new InvalidOperationException("Use a fresh DAWN_RUN id");
            Directory.CreateDirectory(output);
            if (route != "resume")
            {
                foreach (var suffix in new[] { "Camp","Front","Music","Effects","Still","Kit","Best.1","Best.100" })
                    PlayerPrefs.DeleteKey("Dawn.Verify." + suffix);
                PlayerPrefs.SetInt("Dawn.Verify.Level", Opening);
                PlayerPrefs.Save();
            }
            Application.logMessageReceived += CaptureError;
        }

        static void CaptureError(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Assert && type != LogType.Exception) return;
            string failure = Path.Combine(output, "failed.txt");
            if (!File.Exists(failure)) File.WriteAllText(failure, transcript + "\n" + message + "\n" + stack);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if (Enabled) new GameObject("Device verification").AddComponent<DevicePlaythrough>();
        }

        void Update()
        {
            var game = GameManager.I;
            if (!finished && game != null && game.State == GameState.Playing)
                frames.Add(Time.unscaledDeltaTime * 1000f);
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(1.6f);
            deadline = Time.realtimeSinceStartup + 155;
            var gm = GameManager.I;
            Record("run=" + run + " route=" + route + " build=" + Application.buildGUID +
                   " unity=" + Application.unityVersion + " platform=" + Application.platform +
                   " screen=" + Screen.width + "x" + Screen.height + " safe=" + Screen.safeArea);
            Check(gm != null && gm.Squad != null && gm.State == GameState.Ready, "cold start");
            if (route == "resume")
            {
                Check(gm.CurrentLevel == 2 && gm.Furthest == 2 && gm.StarsFor(1) == 3, "saved route and medals restored");
                Check(gm.Camp.FireSupport == 1, "saved depot restored");
                Click("任务地图");
                yield return Capture("resume-map");
                Click("任务 0");
                Check(gm.CurrentLevel == 1 && gm.Furthest == 2, "replay leaves frontier intact");
                Finish();
                yield break;
            }

            Check(gm.CurrentLevel == Opening && gm.Squad.Count == 1 && gm.Squad.tierIndex == 0, "isolated opening");
            yield return Capture("home");
            Click("音乐"); Click("音效"); Click("减弱动效");
            Check(!Preferences.Music && !Preferences.Effects && Preferences.ReducedMotion, "accessibility toggles");
            Click("音乐"); Click("音效"); Click("减弱动效");
            if (route == "late") Click("减弱动效");
            Click("基地经营");
            Check(GameObject.Find("管理中心") != null && GameObject.Find("领取库存") != null, "management page");
            yield return Capture("management");
            Click("返回营地");
            Click("任务地图");
            yield return Capture("map");
            if (Opening == 1)
                Check(!GameObject.Find("任务 1").GetComponent<Button>().interactable, "unreached stages locked");
            Click("回到首页");
            Click("前往战场");
            Check(gm.State == GameState.Ready && gm.Squad.Count == 1, "ready after base visit");
            var data = gm.Data;
            Check(data.gates.Count == (Opening == 1 ? 3 : 8) && data.gates[0].z == 12, "opening layout");
            Click(route == "late" ? "勘探" : "强攻");
            yield return Capture("briefing");
            Click("StartPanel");
            Click("暂停");
            float pauseAt = gm.Squad.LeaderZ;
            yield return new WaitForSecondsRealtime(.35f);
            Check(gm.State == GameState.Paused && gm.Squad.LeaderZ == pauseAt && Time.timeScale == 0, "pause freezes motion");
            yield return Capture("pause");
            Click("继续");
            Check(gm.State == GameState.Playing && Time.timeScale == 1, "resume");
            for (int i = 0; i < data.gates.Count; i++)
            {
                if (gm.State != GameState.Playing) break;
                var gate = data.gates[i];
                int before = gm.Squad.Count;
                int left = GameBalance.Through(before,gate,true), right = GameBalance.Through(before,gate,false);
                bool goLeft = TakeBest ? left > right : left < right;
                Drag(goLeft);
                if (i == 0)
                {
                    yield return Until(gate.z - 7f);
                    yield return Capture("lane");
                }
                yield return Until(gate.z + .48f);
                if (gm.State != GameState.Playing) break;
                Check(gm.Squad.Count == (goLeft ? left : right), "gate " + (i+1) + " result " + gm.Squad.Count);
                if (route == "best" && i <= 1)
                {
                    yield return Until(gate.z + 5.2f);
                    yield return null;
                    Check(gm.Skills.CanAssist, "skills available during wave");
                    Click(i == 0 ? "寒潮" : "脉冲");
                    if (i == 0) yield return Capture("combat");
                }
                CrateInfo cache = gm.NextCache;
                if (cache != null && cache.afterWave == i)
                {
                    Drag(TakeBest ? cache.x < 0 : cache.x >= 0);
                    int n = gm.Kit.Collected;
                    if (i == 0 && TakeBest)
                    {
                        yield return Until(cache.z - 7);
                        yield return Capture("supply");
                    }
                    yield return Until(cache.z + .65f);
                    if (gm.State == GameState.Playing)
                        Check(gm.Kit.Collected == n + (TakeBest ? 1 : 0), "cache lane " + cache.kind);
                }
                else yield return Until(gate.z + 31f);
            }
            if (gm.State == GameState.Playing)
            {
                while (gm.State == GameState.Playing && !gm.Combat.IsBoss) { Guard(); yield return null; }
                if (gm.State == GameState.Playing)
                {
                    Check(!gm.Skills.CanAssist, "no skill in finale");
                    yield return Capture("boss");
                }
            }
            while (gm.State == GameState.Playing) { Guard(); yield return null; }
            bool won = gm.State == GameState.Won;
            Check(gm.State == (TakeBest ? GameState.Won : GameState.Lost), "settled " + gm.State);
            Check(PlayerPrefs.GetInt("Dawn.Verify.Level") == Opening, "no early progression");
            Check(gm.Stars == (TakeBest ? 3 : 0), "merit " + gm.Stars);
            Record("elapsed=" + gm.Elapsed.ToString("F2",CultureInfo.InvariantCulture) + " reward=" + gm.Camp.LastReward);
            yield return Capture("settlement");
            Click("基地经营");
            Check(GameObject.Find("管理中心") != null, "management from result");
            if (won)
            {
                Click("扩建补给站");
                Check(gm.Camp.FireSupport == 1 && PlayerPrefs.GetString("Dawn.Verify.Camp").Contains("\"depot\":2"),
                    "upgraded depot saved");
            }
            Click("返回营地"); Click("前往战场"); Click(won ? "WinPanel" : "LosePanel");
            int expected = won && Opening < 100 ? Opening + 1 : 1;
            Check(gm.State == GameState.Ready && gm.CurrentLevel == expected &&
                  gm.Squad.Count == 1 && gm.Squad.tierIndex == 0, "next run reset at " + expected);
            Check(PlayerPrefs.GetInt("Dawn.Verify.Level") == expected, "progress saved");
            if (Opening == 100) Check(gm.Furthest == 100 && gm.StarsFor(100) == 3, "finale preserves progress");
            yield return Capture("next");
            Finish();
        }

        void Guard()
        {
            if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("DAWN_TEST deadline: " + route);
        }

        IEnumerator Until(float z)
        {
            var gm = GameManager.I;
            while (gm.State == GameState.Playing && gm.Squad.LeaderZ < z) { Guard(); yield return null; }
        }

        static IEnumerator Capture(string title)
        {
            yield return new WaitForEndOfFrame();
            if (title == "boss") CheckBossFraming();
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            if (frame == null || frame.width < 1) throw new InvalidOperationException("No framebuffer for " + title);
            try { File.WriteAllBytes(Path.Combine(output, title + ".png"), frame.EncodeToPNG()); }
            finally { Destroy(frame); }
        }

        static void CheckBossFraming()
        {
            var actor = Zombie.All.Find(z => z != null && z.Alive && z.type == ZombieType.Boss);
            Check(actor != null && Camera.main != null, "visible boss actor and camera");
            var hud = GameObject.Find("Telemetry");
            Check(hud != null && actor.transform.Find("HPBar") == null, "single HUD boss meter");
            var corners = new Vector3[4];
            ((RectTransform)hud.transform).GetWorldCorners(corners);
            Vector3 crown = actor.transform.TransformPoint(Vector3.up * CampaignFraming.BossHeight) + Vector3.up * .33f;
            var projected = Camera.main.WorldToScreenPoint(crown);
            float gap = (corners[0].y - projected.y) / Screen.height;
            Record("padded_boss_hud_gap=" + gap.ToString("F4",CultureInfo.InvariantCulture) +
                   " reduced_motion=" + Preferences.ReducedMotion);
            Check(projected.z > 0 && Screen.safeArea.Contains(projected) && gap > .01f, "boss clears live HUD");
        }

        static void Record(string text)
        {
            transcript += text + "\n";
            Debug.Log("DAWN_TEST " + text);
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("DAWN_TEST FAILED " + label);
            Record("OK " + label);
        }

        void Finish()
        {
            finished = true;
            if (frames.Count != 0)
            {
                frames.Sort();
                Record("frame_ms_including_captures count=" + frames.Count + " median=" +
                    frames[frames.Count/2].ToString("F2",CultureInfo.InvariantCulture) + " p95=" +
                    frames[(frames.Count-1)*95/100].ToString("F2",CultureInfo.InvariantCulture));
            }
            if (File.Exists(Path.Combine(output, "failed.txt"))) return;
            Record("COMPLETE " + route);
            File.WriteAllText(Path.Combine(output, "proof.txt"), transcript);
            Application.logMessageReceived -= CaptureError;
        }

        static PointerEventData Pointer<T>(GameObject expected, Vector2 at) where T : IEventSystemHandler
        {
            Canvas.ForceUpdateCanvases();
            var data = new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left };
            EventSystem.current.RaycastAll(data, Hits);
            if (Hits.Count == 0 || ExecuteEvents.GetEventHandler<T>(Hits[0].gameObject) != expected)
                throw new InvalidOperationException("DAWN_TEST occluded: " + expected.name);
            return data;
        }

        static void Drag(bool left)
        {
            var area = FindFirstObjectByType<SteerArea>().gameObject;
            var data = Pointer<IDragHandler>(area,Screen.safeArea.center);
            data.delta = new Vector2((left ? -.4f : .4f) * Screen.safeArea.width,0);
            ExecuteEvents.Execute(area,data,ExecuteEvents.dragHandler);
        }

        static void Click(string name)
        {
            var go = GameObject.Find(name);
            if (go == null || !go.TryGetComponent<Button>(out var button) || !button.IsInteractable())
                throw new InvalidOperationException("DAWN_TEST unavailable control: " + name);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)go.transform;
            Vector2 at = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            if (!Screen.safeArea.Contains(at)) throw new InvalidOperationException("Control outside safe area: " + name);
            var data = Pointer<IPointerClickHandler>(go,at);
            ExecuteEvents.Execute(go,data,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go,data,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go,data,ExecuteEvents.pointerClickHandler);
        }
    }
}
#endif
