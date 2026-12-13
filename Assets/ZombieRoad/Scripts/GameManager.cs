using System.Collections.Generic;
using UnityEngine;

namespace ZombieRoad
{
    public enum GameState { Ready, Playing, Paused, Won, Lost }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        public GameState State = GameState.Ready;
        public LevelData Data;
        public PlayerSquad Squad;
        public SkillManager Skills;

        int level;
        public int CurrentLevel => level;
        public FieldCamp Camp { get; private set; }
        static string ProgressKey {
            get {
#if DAWN_DEVICE_VERIFICATION
                if (DevicePlaythrough.Enabled) return "Dawn.Verify.Level";
#endif
                return "ZR_Level";
            }
        }
        int nextGate, nextCache;
        public int GatesPassed => nextGate;
        public CrateInfo NextCache => nextCache < Data.crates.Count ? Data.crates[nextCache] : null;
        public RunKit Kit { get; private set; }
        public Loadout Selected => (Loadout)Mathf.Clamp(PlayerPrefs.GetInt(Preferences.Key("Kit"), 0), 0, 2);
        public float Elapsed { get; private set; }
        public int Stars => Kit.Stars(Data, State == GameState.Won);
        public int BestStars => StarsFor(level);
        public int Furthest => Mathf.Clamp(PlayerPrefs.GetInt(Preferences.Key("Front"), level), level, 100);
        public int StarsFor(int stage) => Mathf.Clamp(PlayerPrefs.GetInt(Preferences.Key("Best." + stage), 0), 0, 3);
        public int LostPeople { get; private set; }
        readonly List<Crate> caches = new List<Crate>();

        GameObject levelRoot;
        int nextPack;
        public WaveCombat Combat { get; private set; }
        readonly List<Gate> gates = new List<Gate>();

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Time.timeScale = 1;
            gameObject.AddComponent<DawnAudio>();
            Skills = gameObject.GetComponent<SkillManager>();
            if (Skills == null) Skills = gameObject.AddComponent<SkillManager>();
        }

        void Start()
        {
#if !DAWN_DEVICE_VERIFICATION
            Ads.Init();
#endif
            Camp = gameObject.AddComponent<FieldCamp>();
            // Adopt progress from the first iPhone build only when the upstream key is absent.
            if (!PlayerPrefs.HasKey(ProgressKey)) {
                PlayerPrefs.SetInt(ProgressKey, Camp.ImportedLevel);
                PlayerPrefs.Save();
            }
            level = Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey, 1), 1, 100);
            RememberFrontier(level);
            if (UIManager.I == null) UIManager.Create();

            var squadGo = new GameObject("PlayerSquad");
            Squad = squadGo.AddComponent<PlayerSquad>();

            EnsureLight();
            BuildLevel();
            Camp.Open();
        }

        void EnsureLight()
        {
            var l = Object.FindFirstObjectByType<Light>();
            if (l == null)
            {
                var go = new GameObject("Sun");
                l = go.AddComponent<Light>();
                l.type = LightType.Directional;
            }
            l.intensity = 1.12f;
            l.color = new Color(1f, .88f, .72f);
            l.transform.rotation = Quaternion.Euler(55f, -26f, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.69f, .79f, .89f);
            RenderSettings.ambientEquatorColor = new Color(.59f, .67f, .76f);
            RenderSettings.ambientGroundColor = new Color(.46f, .48f, .54f);
        }

        public void BuildLevel()
        {
            Time.timeScale = 1;
            State = GameState.Ready;
            ClearLevel();
            Data = GameBalance.Generate(level);
            Combat = new WaveCombat(this);
            nextPack = nextCache = LostPeople = 0;
            Elapsed = 0;
            Kit = new RunKit(Selected);
            caches.Clear();
            DawnAudio.Theme(Score.HarbourLight);
            levelRoot = new GameObject("LevelRoot");

            BuildTrack();
            Shoreline.Dress(levelRoot.transform, Data);

            gates.Clear();
            nextGate = 0;
            for (int i = 0; i < Data.gates.Count; i++)
                gates.Add(Gate.Create(Data.gates[i], levelRoot.transform));

            for (int i = 0; i < Data.crates.Count; i++)
                caches.Add(Crate.Create(Data.crates[i], levelRoot.transform));

            Squad.speed = Data.speed;
            Squad.Init(Data.startSoldiers);
            Skills.ResetCooldowns();
            CameraRig.Setup(Squad.transform);

            State = GameState.Ready;
            if (UIManager.I != null)
            {
                UIManager.I.ShowStart(level);
                UIManager.I.SetHUD(level, Squad.Count, 0f);
            }
        }

        void BuildTrack()
        {
            float len = Data.length + 60f;
            float hw = GameBalance.RoadHalfWidth;

            // Scene có "Environment" (user tự dựng/chỉnh bằng menu ZombieRoad trong editor)
            // -> không tự sinh đường/cỏ/tường nữa, chỉ dựng vạch đích
            if (GameObject.Find("Environment") != null)
            {
                BuildFinish(hw);
                return;
            }

            var roadMat = GameAssets.Ink(DawnUI.Steel);
            var grassMat = GameAssets.Ink(DawnUI.Navy);

            GameAssets.Prim(PrimitiveType.Cube, "Road", levelRoot.transform,
                new Vector3(0f, -0.25f, len * 0.5f - 20f), new Vector3(hw * 2f + 1f, 0.5f, len), roadMat);

            // Tường bật lại: các đoạn nối tiếp nhau, 2 bên lật gương để cùng úp MỘT MẶT vào lòng đường
            const bool WallsEnabled = true;
            if (WallsEnabled && ModelLib.LoadProp("side_wall") != null)
            {
                const float seg = 8f;
                for (float wz = -20f; wz < len - 20f; wz += seg)
                {
                    ModelLib.SpawnWallSegment("side_wall", levelRoot.transform, seg, new Vector3(-hw - 1.1f, 0f, wz + seg * 0.5f), false);
                    ModelLib.SpawnWallSegment("side_wall", levelRoot.transform, seg, new Vector3(hw + 1.1f, 0f, wz + seg * 0.5f), true);
                }
            }

            // Thảm cỏ ốp SÁT mép đường (trước đây hở 1.5m -> lộ nền trời xanh thành dải xanh dọc đường)
            float roadHalf = hw + 0.5f;
            GameAssets.Prim(PrimitiveType.Cube, "GroundL", levelRoot.transform,
                new Vector3(-roadHalf - 10f, -0.3f, len * 0.5f - 20f), new Vector3(20f, 0.4f, len), grassMat);
            GameAssets.Prim(PrimitiveType.Cube, "GroundR", levelRoot.transform,
                new Vector3(roadHalf + 10f, -0.3f, len * 0.5f - 20f), new Vector3(20f, 0.4f, len), grassMat);

            BuildFinish(hw);
        }

        // Vạch đích + chữ ĐÍCH — luôn sinh runtime vì vị trí phụ thuộc độ dài từng màn
        void BuildFinish(float hw)
        {
            var mark = GameAssets.Ink(DawnUI.Gold);
            for (int i = 0; i < 12; i++)
                GameAssets.Prim(PrimitiveType.Cube, "Evac mark", levelRoot.transform,
                    new Vector3(-hw + (i + .5f) * hw / 6f, .04f, Data.length), new Vector3(.4f,.06f,1.6f),mark);
        }

        void ClearLevel()
        {
            BulletPool.RecycleAll();
            FX.ResetAll();
            for (int i = Zombie.All.Count - 1; i >= 0; i--)
                if (Zombie.All[i] != null) Destroy(Zombie.All[i].gameObject);
            Zombie.All.Clear();
            for (int i = Crate.All.Count - 1; i >= 0; i--)
                if (Crate.All[i] != null) Destroy(Crate.All[i].gameObject);
            Crate.All.Clear();
            if (levelRoot != null) Destroy(levelRoot);
        }

        public void StartRun()
        {
            if (State != GameState.Ready) return;
            Kit = new RunKit(Selected);
            State = GameState.Playing;
            DawnAudio.Theme(Score.Breakwater);
            DawnAudio.Play(Cue.Advance);
            if (UIManager.I != null) UIManager.I.HidePanels();
        }

        public void Pause(bool pause)
        {
            if (State != (pause ? GameState.Playing : GameState.Paused)) return;
            State = pause ? GameState.Paused : GameState.Playing;
            Time.timeScale = pause ? 0 : 1;
            UIManager.I.ShowPause(pause);
        }

        void OnApplicationPause(bool paused) { if (paused) Pause(true); }
        void OnApplicationFocus(bool focus) { if (!focus) Pause(true); }
        void OnDestroy()
        {
            if (I == this) { I = null; Time.timeScale = 1; }
        }

        public void LosePeople(int raw)
        {
            int losses = Kit.Absorb(raw);
            LostPeople += Mathf.Min(losses, Squad.Count);
            if (losses > 0)
            {
                DawnAudio.Play(Cue.Warn);
                CameraRig.Shake(.14f, .22f);
                UIManager.I.Flash(new Color(1, .24f, .1f, .16f));
                UIManager.I.Toast("防线失守   −" + Mathf.Min(losses, Squad.Count) + " 人");
                Squad.RemoveSoldiers(losses);
            }
            else if (raw > 0)
            {
                DawnAudio.Play(Cue.Repair);
                UIManager.I.Toast("护盾抵消   " + raw + " 人");
            }
        }

        void CheckSupply(float z)
        {
            // Check exactly once when the leader passes the marked lane. A wide formation
            // must not pick up both lanes automatically. Wait for any extended wave to finish.
            var info = NextCache;
            if (info == null || z < info.z || Combat.Active) return;
            bool taken = GameBalance.InLane(Squad.transform.position.x, info.x);
            caches[nextCache++].Resolve(taken);
            if (!taken) return;
            int additions = Kit.Grant(info.kind);
            if (additions > 0) Squad.AddSoldiers(additions);
            if (info.kind == CacheKind.Weapon) Squad.UpgradeWeapon();
            DawnAudio.Play(Cue.Discover);
            UIManager.I.Toast("补给   /   " + GameBalance.BonusNames[(int)info.kind]);
        }

        void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
                Pause(State == GameState.Playing);
#endif
            if (State == GameState.Ready)
            {
                Combat.Prepare(Data.packs[0], levelRoot.transform);
                return;
            }
            if (State != GameState.Playing) return;

            Elapsed += Time.deltaTime;
#if ENABLE_LEGACY_INPUT_MANAGER
            float turn = ((Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) ? 1 : 0)
                       - ((Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) ? 1 : 0);
            if (turn != 0) Squad.Steer(turn * 12f * Time.deltaTime);
            if (Input.GetKeyDown(KeyCode.Q)) Skills.FireRocket();
            if (Input.GetKeyDown(KeyCode.E)) Skills.Freeze();
#endif
            if (Combat.Active)
            {
                Combat.Tick(Time.deltaTime);
                if (State != GameState.Playing) return;
            }

            float z = Squad.LeaderZ;
            CheckSupply(z);

            while (nextGate < gates.Count && z + 0.2f >= gates[nextGate].info.z)
            {
                var g = gates[nextGate];
                nextGate++;
                if (g == null || g.applied) continue;
                g.applied = true;
                bool left = Squad.transform.position.x < 0f;
                GateOp op = left ? g.info.leftOp : g.info.rightOp;
                float val = left ? g.info.leftVal : g.info.rightVal;
                int before = Squad.Count;
                int best = Mathf.Max(GameBalance.Through(before, g.info, true), GameBalance.Through(before, g.info, false));
                Squad.ApplyGate(op, val);
                bool optimal = Squad.Count == best;
                if (optimal) Kit.Correct++;
                int diff = Squad.Count - before;
                var color = diff < 0 ? DawnUI.Coral : DawnUI.Mint;
                g.Pass(left);
                DawnAudio.Play(diff < 0 ? Cue.Warn : Cue.Recruit);
                FX.FloatText(Squad.transform.position + Vector3.forward * 3f,
                    (diff > 0 ? "+" : "") + diff, color);
            }

            if (!Combat.Active)
            {
                if (nextPack < Data.packs.Count && z >= Data.packs[nextPack].z)
                    Combat.Start(Data.packs[nextPack++], levelRoot.transform);
                else if (z >= Data.length && nextPack == Data.packs.Count)
                {
                    Combat.Start(null, levelRoot.transform);
                    DawnAudio.Theme(Score.LastLantern);
                    DawnAudio.Play(Cue.Siren);
                    UIManager.I.ShowBoss();
                }
                else Combat.Prepare(nextPack < Data.packs.Count ? Data.packs[nextPack] : null, levelRoot.transform);
            }

            if (UIManager.I != null)
                UIManager.I.SetHUD(level, Squad.Count, Mathf.Clamp01(z / Data.length));
        }

        public void WinLevel()
        {
            if (State != GameState.Playing) return;
            State = GameState.Won;
            if (Stars > BestStars) PlayerPrefs.SetInt(Preferences.Key("Best." + level), Stars);
            DawnAudio.Play(Cue.Home);
            DawnAudio.Theme(Score.HarbourLight);
            FX.Burst(Squad.transform.position + Vector3.up * 2, DawnUI.Gold, 3.5f);
            Camp.Settle(true);
            bool isLast = level >= 100;
            if (UIManager.I != null) UIManager.I.ShowWin(level, isLast);
        }

        public void LoseLevel()
        {
            if (State != GameState.Playing) return;
            State = GameState.Lost;
            DawnAudio.Play(Cue.Retreat);
            DawnAudio.Theme(Score.HarbourLight);
            Camp.Settle(false);
            if (UIManager.I != null) UIManager.I.ShowLose(level);
        }

        void RememberFrontier(int current)
        {
            string key = Preferences.Key("Front");
            if (PlayerPrefs.GetInt(key, 0) >= current) return;
            PlayerPrefs.SetInt(key, current);
            PlayerPrefs.Save();
        }

        public void SelectStage(int chosen)
        {
            if (State != GameState.Ready || chosen < 1 || chosen > Furthest || chosen == level) return;
            level = chosen;
            PlayerPrefs.SetInt(ProgressKey, level);
            PlayerPrefs.Save();
            BuildLevel();
        }

        public void NextLevel()
        {
            if (State != GameState.Won) return;
            if (level >= 100) level = 1;
            else level++;
            RememberFrontier(level);
            PlayerPrefs.SetInt(ProgressKey, level);
            PlayerPrefs.Save();
            BuildLevel();
        }

        public void Retry()
        {
            BuildLevel();
        }
    }
}
