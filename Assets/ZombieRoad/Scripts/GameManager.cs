using System.Collections.Generic;
using UnityEngine;

namespace ZombieRoad
{
    public enum GameState { Ready, Playing, Won, Lost }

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
        int nextGate;

        GameObject levelRoot;
        int nextPack;
        public WaveCombat Combat { get; private set; }
        readonly List<Gate> gates = new List<Gate>();

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Skills = gameObject.GetComponent<SkillManager>();
            if (Skills == null) Skills = gameObject.AddComponent<SkillManager>();
        }

        void Start()
        {
            Ads.Init(); // OPEN ad + banner khi vào game
            Camp = gameObject.AddComponent<FieldCamp>();
            // Adopt progress from the first iPhone build only when the upstream key is absent.
            if (!PlayerPrefs.HasKey(ProgressKey)) {
                PlayerPrefs.SetInt(ProgressKey, Camp.ImportedLevel);
                PlayerPrefs.Save();
            }
            level = Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey, 1), 1, 100);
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
            // Sáng sủa cho màn hình điện thoại: đèn mạnh hơn + ambient cao,
            // vẫn giữ gần thẳng đứng để tường 2 bên ăn sáng đều
            l.intensity = 1.35f;
            l.transform.rotation = Quaternion.Euler(70f, 10f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.78f, 0.78f, 0.82f);
        }

        public void BuildLevel()
        {
            ClearLevel();
            Data = GameBalance.Generate(level);
            Combat = new WaveCombat(this);
            nextPack = 0;
            levelRoot = new GameObject("LevelRoot");

            BuildTrack();

            gates.Clear();
            nextGate = 0;
            for (int i = 0; i < Data.gates.Count; i++)
                gates.Add(Gate.Create(Data.gates[i], levelRoot.transform));

            for (int i = 0; i < Data.crates.Count; i++)
                Crate.Create(Data.crates[i], levelRoot.transform);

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

            var roadMat = GameAssets.Mat(new Color(0.72f, 0.72f, 0.74f));
            var sideMat = GameAssets.Mat(new Color(0.35f, 0.35f, 0.4f));
            var grassMat = GameAssets.Mat(new Color(0.45f, 0.6f, 0.4f));

            var road = GameAssets.Prim(PrimitiveType.Cube, "Road", levelRoot.transform,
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
            var finishMat = GameAssets.Mat(new Color(0.2f, 0.9f, 0.3f), true);
            GameAssets.Prim(PrimitiveType.Cube, "Finish", levelRoot.transform,
                new Vector3(0f, 0.05f, Data.length), new Vector3(hw * 2f, 0.1f, 2.5f), finishMat);
            var tm = GameAssets.WorldText("FINISH", levelRoot.transform, new Vector3(0f, 3f, Data.length + 2f), 2.5f, new Color(0.2f, 0.9f, 0.3f));
            tm.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
        }

        void ClearLevel()
        {
            BulletPool.RecycleAll();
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
            State = GameState.Playing;
            if (UIManager.I != null) UIManager.I.HidePanels();
        }

        void Update()
        {
            if (State != GameState.Playing) return;

            if (Combat.Active)
            {
                Combat.Tick(Time.deltaTime);
                if (State != GameState.Playing) return;
            }

            float z = Squad.LeaderZ;

            while (nextGate < gates.Count && z + 0.2f >= gates[nextGate].info.z)
            {
                var g = gates[nextGate];
                nextGate++;
                if (g == null || g.applied) continue;
                g.applied = true;
                bool left = Squad.transform.position.x < 0f;
                GateOp op = left ? g.info.leftOp : g.info.rightOp;
                float val = left ? g.info.leftVal : g.info.rightVal;
                Squad.ApplyGate(op, val);
                Color c = op == GateOp.Multiply ? new Color(0.4f, 0.6f, 1f)
                    : (op == GateOp.Add ? new Color(1f, 0.4f, 0.4f) : Color.gray);
                FX.FloatText(Squad.transform.position + Vector3.forward * 3f, Gate.Label(op, val), c);
            }

            if (!Combat.Active)
            {
                if (nextPack < Data.packs.Count && z >= Data.packs[nextPack].z)
                    Combat.Start(Data.packs[nextPack++], levelRoot.transform);
                else if (z >= Data.length && nextPack == Data.packs.Count)
                {
                    Combat.Start(null, levelRoot.transform);
                    UIManager.I.ShowBoss();
                }
            }

            if (UIManager.I != null)
                UIManager.I.SetHUD(level, Squad.Count, Mathf.Clamp01(z / Data.length));
        }

        public void WinLevel()
        {
            State = GameState.Won;
            Camp.Settle(true);
            bool isLast = level >= 100;
            if (UIManager.I != null) UIManager.I.ShowWin(level, isLast);
        }

        public void LoseLevel()
        {
            if (State != GameState.Playing) return;
            State = GameState.Lost;
            Camp.Settle(false);
            if (UIManager.I != null) UIManager.I.ShowLose(level);
        }

        public void NextLevel()
        {
            if (level >= 100) level = 1;
            else level++;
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
