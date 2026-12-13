using System.Collections.Generic;
using UnityEngine;

namespace ZombieRoad
{
    // Add = +N | Minus = -N | Multiply = ×+M (nhân) | Subtract = -X% (mất % quân) | Divide = ×−M (chia)
    public enum GateOp { Add, Multiply, Subtract, Minus, Divide }

    public class GateInfo
    {
        public float z;
        public GateOp leftOp, rightOp;
        public float leftVal, rightVal;
    }

    public class PackInfo
    {
        public float z;
        public int count;
        public int totalHits;

        // Split an integer number of pistol hits across the wave without rounding its health up.
        public int HitsFor(int index) => totalHits / count + (index < totalHits % count ? 1 : 0);
    }

    public class CrateInfo
    {
        public float z;
        public float x;
        public float hp;
    }

    public class LevelData
    {
        public int level;
        public float length;
        public int startSoldiers = 1;
        public int bossHealth;
        public List<GateInfo> gates = new List<GateInfo>();
        public List<PackInfo> packs = new List<PackInfo>();
        public List<CrateInfo> crates = new List<CrateInfo>();
    }

    public struct WeaponTier
    {
        public string name;
        public float damage;
        public float fireRate;
        public int bullets;
        public bool robot;
        public WeaponTier(string n, float d, float r, int b, bool rb)
        {
            name = n; damage = d; fireRate = r; bullets = b; robot = rb;
        }
    }

    public static class GameBalance
    {
        public static readonly WeaponTier[] Tiers = new WeaponTier[]
        {
            new WeaponTier("Pistol", 12f, 2.2f, 1, false),
            new WeaponTier("SMG", 12f, 4.5f, 1, false),
            new WeaponTier("Rifle", 22f, 4.5f, 1, false),
            new WeaponTier("Dual SMG", 22f, 4.5f, 2, false),
            new WeaponTier("Minigun", 26f, 8f, 1, false),
            new WeaponTier("ROBOT", 48f, 8f, 2, true),
        };

        // Quân số logic tối đa 1500 nhưng chỉ hiện hình tối đa 500 —
        // 1 lính hiện hình đại diện tối đa 3 người, bù bằng hỏa lực đạn (tối đa x3)
        public const int MaxSoldiers = 1500;
        public const int MaxVisualSoldiers = 500;
        public const int ShooterCap = 120;
        public const int MaxZombiesPerLevel = 400;
        public const float RoadHalfWidth = 4f;
        // Tầm bắn = khoảng nhìn thấy phía trước trên màn hình dọc
        public const float FireRange = 26f;

        public const int BaseHit = 100;
        public const int WaveVolleys = 6;
        public const int BossVolleys = 12;
        public const float VolleyInterval = .55f;

        public static int HitDamage(int weapon, int support, bool boss)
        {
            return BaseHit + (boss ? 2 : 12) * weapon + support;
        }

        public static int AfterGate(int count, GateOp op, float value)
        {
            int change = Mathf.RoundToInt(value);
            switch (op)
            {
                case GateOp.Add: count += change; break;
                case GateOp.Multiply: count *= change; break;
                case GateOp.Minus: count -= change; break;
                case GateOp.Divide: count = Mathf.RoundToInt(count / Mathf.Max(2f, value)); break;
                case GateOp.Subtract: count -= Mathf.RoundToInt(count * value / 100f); break;
            }
            return Mathf.Clamp(count, 1, MaxSoldiers);
        }

        public static int Through(int count, GateInfo gate, bool left)
        {
            return left ? AfterGate(count, gate.leftOp, gate.leftVal)
                        : AfterGate(count, gate.rightOp, gate.rightVal);
        }

        public static LevelData Generate(int level)
        {
            level = Mathf.Clamp(level, 1, 100);
            var rng = new System.Random(8317 * level + 127);
            var data = new LevelData { level = level };
            int rows = level <= 2 ? 3 : level < 12 ? 4 : level < 36 ? 5 : 6;
            int best = data.startSoldiers;
            for (int row = 0; row < rows; row++)
            {
                GateOp a = GateOp.Add, b = GateOp.Add;
                int high, low;
                if (row == 0)
                {
                    high = level == 1 ? 2 : level <= 3 ? 3 : rng.Next(3, 7);
                    low = level == 2 ? 2 : 1;
                }
                else if (row == 1 || (row == 4 && level % 3 == 0))
                {
                    a = GateOp.Multiply;
                    high = 2;
                    // Sometimes the additive offer wins, depending on the squad entering this gate.
                    int gap = level < 3 ? 1 : Mathf.Max(3, best / 3);
                    low = best + (level % 3 == 2 ? gap : -gap);
                }
                else if (row == 3 && level >= 12 && level % 2 == 0)
                {
                    a = GateOp.Minus;
                    b = level % 4 == 0 ? GateOp.Divide : GateOp.Subtract;
                    high = 1;
                    low = b == GateOp.Divide ? 2 : 35;
                }
                else
                {
                    high = level == 1 ? 2 : level == 2 ? 3 : rng.Next(4, 8) + row / 3;
                    low = 1;
                }
                bool swap = rng.Next(2) == 0;
                var gate = new GateInfo { z = 12 + row * 38,
                    leftOp = swap ? b : a, rightOp = swap ? a : b,
                    leftVal = swap ? low : high, rightVal = swap ? high : low };
                data.gates.Add(gate);
                best = Mathf.Max(Through(best, gate, true), Through(best, gate, false));

                // Health is set before play from the best reachable squad at THIS checkpoint.
                float load = level == 1 ? .76f : level == 2 ? .82f :
                    Mathf.Min(.97f, .86f + level * .0007f + row * .009f);
                int hits = Mathf.CeilToInt(best * WaveVolleys * load);
                int bodies = Mathf.Clamp((best + row + 1) / 2, 2, 28);
                data.packs.Add(new PackInfo { z = gate.z + 5, count = bodies, totalHits = hits });
                if (row % 2 == 0)
                    data.crates.Add(new CrateInfo { z = gate.z + 31,
                        x = rng.Next(2) == 0 ? -2.25f : 2.25f, hp = 24 + row * 12 });
            }
            data.length = data.gates[rows - 1].z + 44;
            // Find the strongest imperfect route. All gate functions are monotone,
            // so evaluating each single deviation covers the best possible runner-up.
            int runnerUp = 0;
            for (int mistake = 0; mistake < rows; mistake++)
            {
                int n = data.startSoldiers;
                for (int row = 0; row < rows; row++)
                {
                    int l = Through(n, data.gates[row], true);
                    int r = Through(n, data.gates[row], false);
                    n = row == mistake ? Mathf.Min(l, r) : Mathf.Max(l, r);
                }
                runnerUp = Mathf.Max(n, runnerUp);
            }
            float required = level == 1 ? best * .82f : level == 2 ? best * .87f :
                (best + runnerUp) * .5f;
            data.bossHealth = Mathf.CeilToInt(required * BaseHit * BossVolleys);
            return data;
        }
    }
}
