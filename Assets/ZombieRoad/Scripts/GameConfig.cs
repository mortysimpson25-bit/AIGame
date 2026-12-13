using System;
using System.Collections.Generic;

namespace ZombieRoad
{
    public enum GateOp { Add, Multiply, Subtract, Minus, Divide }
    public enum CacheKind { Weapon, Shield, Backup, Overclock, Beacon, Salvage }
    public enum Loadout { Patrol, Escort, Survey }

    public sealed class GateInfo
    {
        public float z;
        public GateOp leftOp, rightOp;
        public float leftVal, rightVal;
    }

    public sealed class PackInfo
    {
        public float z;
        public int count;
        public int totalHits;
        public int HitsFor(int index) => totalHits / count + (index < totalHits % count ? 1 : 0);
    }

    public sealed class CrateInfo
    {
        public float z, x;
        public CacheKind kind;
        public int afterWave;
    }

    public sealed class LevelData
    {
        public int level;
        public float length, speed;
        public int startSoldiers = 1;
        public int bossHealth;
        public readonly List<GateInfo> gates = new List<GateInfo>();
        public readonly List<PackInfo> packs = new List<PackInfo>();
        public readonly List<CrateInfo> crates = new List<CrateInfo>();
        public int Chapter => (level - 1) / 10;
        public int TargetSeconds => (int)Math.Round(length / speed + GameBalance.BossVolleys * GameBalance.VolleyInterval);
        public bool IsFinale => level % 10 == 0;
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

    // The same rules drive live play, the editor release gate and the headless route tests.
    // Leave UnityEngine out of this file so all three targets run the *same* implementation.
    public sealed class RunKit
    {
        public int Shields, BoostWaves, BeaconPower, Salvage, Collected, Correct;
        public int Blocked { get; private set; }
        public readonly Loadout Mode;
        public RunKit(Loadout mode)
        {
            Mode = mode;
            if (mode == Loadout.Escort) Shields = 2;
        }

        public int Damage(int tier, int support, bool boss)
        {
            return GameBalance.HitDamage(tier, support, boss)
                + (boss ? BeaconPower : (BoostWaves > 0 ? 26 : 0))
                + (Mode == Loadout.Patrol && !boss ? 12 : 0);
        }

        public int Absorb(int losses)
        {
            int saved = Math.Min(Shields, Math.Max(0, losses));
            Shields -= saved;
            Blocked += saved;
            return Math.Max(0, losses - saved);
        }

        public void CompleteWave() { if (BoostWaves > 0) BoostWaves--; }

        // Returns bonus recruits. Visual equipment is upgraded by PlayerSquad.
        public int Grant(CacheKind kind)
        {
            Collected++;
            switch (kind)
            {
                case CacheKind.Shield: Shields += 3; break;
                case CacheKind.Backup: return 2;
                case CacheKind.Overclock: BoostWaves = Math.Max(BoostWaves, 2); break;
                case CacheKind.Beacon: BeaconPower += 9; break;
                case CacheKind.Salvage: Salvage += 20; break;
            }
            return 0;
        }

        public int Reward(bool won) => Salvage + (Mode == Loadout.Survey && won ? 12 : 0);

        public int Stars(LevelData stage, bool won) => !won ? 0 :
            1 + (Collected == stage.crates.Count ? 1 : 0) + (Correct == stage.gates.Count ? 1 : 0);
    }

    // Keep fractional time. A single slow frame can legitimately resolve several volleys.
    public struct VolleyClock
    {
        double carried;
        public int Advance(float elapsed)
        {
            carried += Math.Max(0, elapsed);
            int count = (int)Math.Floor((carried + .000001) / GameBalance.VolleyInterval);
            carried -= count * (double)GameBalance.VolleyInterval;
            return count;
        }
    }

    public static class CampMath
    {
        public const int Limit = 9999999;
        public static int Available(int stock, int depot, long collected, long now)
        {
            int tier = Math.Max(1, Math.Min(8, depot));
            int capacity = 40 * tier;
            long interval = collected <= 0 || now <= collected ? 0 : Math.Min(1200L, now - collected);
            return Math.Min(capacity, Math.Max(0, Math.Min(capacity, stock)) + (int)(interval * tier / 30));
        }

        public static int Reward(float fraction, bool workshop, int level, bool won, RunKit kit)
        {
            int transport = (int)Math.Floor((workshop ? 40 : 30) * Math.Max(0, Math.Min(1f, fraction)));
            return transport + (won ? 35 + Math.Max(1, Math.Min(level, 100)) : 0) + kit.Reward(won);
        }
    }

    // The view and offline projection tests share this prescription. It never changes movement,
    // damage, timers or spawn positions. Reduced motion uses one fixed wide framing for the run.
    public static class CampaignFraming
    {
        public const float Height = 14f, BossDistance = 12f, BossScale = 2.2f, BossHeight = 2.6f;
        public const float TelemetryBottom = .872f, Approach = 6.5f;
        public static float Trail(bool reduced) => reduced ? 11.25f : 10f;

        static float Ease(float remaining)
        {
            float t = Math.Max(0, Math.Min(1, 1 - remaining / Approach));
            return t * t * (3 - 2 * t);
        }

        public static float Pitch(float remaining, bool reduced) => reduced ? 38f : 44f - 6.5f * Ease(remaining);
        public static float Field(float aspect, float remaining, bool reduced)
        {
            if (reduced) return 70f;
            float road = Math.Max(60f, Math.Min(69f, 62f + (.5f - aspect) * 40f));
            return road + Math.Max(0, 64f - road) * Ease(remaining);
        }
    }

    public static class GameBalance
    {
        public static readonly WeaponTier[] Tiers = {
            new WeaponTier("Pistol", 12f, 2.2f, 1, false),
            new WeaponTier("SMG", 12f, 4.5f, 1, false),
            new WeaponTier("Rifle", 22f, 4.5f, 1, false),
            new WeaponTier("Dual SMG", 22f, 4.5f, 2, false),
            new WeaponTier("Minigun", 26f, 8f, 1, false),
            new WeaponTier("ROBOT", 48f, 8f, 2, true)
        };
        public static readonly string[] Districts = {
            "潮汐码头", "应急高架", "旧城环线", "盐雾车站", "曙色防线",
            "风暴闸口", "沉船公路", "荒原灯塔", "空港栈桥", "最后黎明"
        };
        public static readonly string[] BonusNames = { "火力升级", "护盾 +3", "援军 +2", "两波增幅", "首领增幅", "补给 +20" };
        public static readonly string[] KitNames = { "强攻", "护送", "勘探" };
        public static readonly string[] KitTips = { "对尸群伤害 +12%", "抵消前 2 名减员", "成功撤离额外获得 12 补给" };
        public const int MaxSoldiers = 1500;
        // Damage always uses the logical squad size; only presentation has a budget.
        public const int MaxVisualSoldiers = 24;
        public const int ShooterCap = 12;
        public const float RoadHalfWidth = 4f;
        public const int BaseHit = 100;
        public const int WaveVolleys = 6;
        public const int BossVolleys = 12;
        public const float VolleyInterval = .55f;
        public static int HitDamage(int weapon, int support, bool boss) => BaseHit + (boss ? 2 : 12) * weapon + support;
        public static bool Heavy(int level, int enemy) => level >= 12 && enemy % 7 == 0;

        public static int AfterGate(int count, GateOp op, float value)
        {
            int change = (int)Math.Round(value);
            switch (op)
            {
                case GateOp.Add: count += change; break;
                case GateOp.Multiply: count *= change; break;
                case GateOp.Minus: count -= change; break;
                case GateOp.Divide: count = (int)Math.Round(count / Math.Max(2f, value)); break;
                case GateOp.Subtract: count -= (int)Math.Round(count * value / 100f); break;
            }
            return Math.Max(1, Math.Min(count, MaxSoldiers));
        }

        // District skins are cosmetic. Only an in-run cache changes the damage calculation.
        public static int VisualTier(int level, int upgrades) => Math.Min(Tiers.Length - 1,
            (level < 11 ? 0 : level < 26 ? 1 : level < 46 ? 2 : level < 66 ? 3 : level < 86 ? 4 : 5) + upgrades);

        public static float Drag(float delta, float width) => delta / Math.Max(1f,width) * 21f;
        public static float LaneLimit(float x) => Math.Max(-RoadHalfWidth + .5f, Math.Min(RoadHalfWidth - .5f,x));
        public static float Step(float x, float target, float dt)
        {
            float d = Math.Max(0,dt) * 9;
            return LaneLimit(x + Math.Max(-d,Math.Min(d,target - x)));
        }

        public static bool InLane(float leaderX, float targetX) => leaderX * Math.Sign(targetX) >= .55f;

        public static int Through(int count, GateInfo gate, bool left) =>
            left ? AfterGate(count, gate.leftOp, gate.leftVal) : AfterGate(count, gate.rightOp, gate.rightVal);

        // Stable even when System.Random's implementation changes between players.
        public struct Dice
        {
            uint state;
            public Dice(int seed) { state = unchecked((uint)seed) | 1u; }
            public uint Step()
            {
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                return state;
            }
            public int Next(int first, int last) => first + (int)(Step() % (uint)(last - first));
            public float Unit() => (Step() >> 8) * (1f / 16777216f);
        }

        // Alternating pressure and recovery creates shorter breather missions every fifth stage.
        public static LevelData Generate(int level)
        {
            level = Math.Max(1, Math.Min(100, level));
            var rng = new Dice(8317 * level + 127);
            var data = new LevelData { level = level };
            bool rest = level % 10 == 5 && level > 5;
            int rows = level <= 2 ? 3 : level <= 10 ? 4 : level <= 25 ? 5 :
                       level <= 50 ? 6 : level <= 75 ? 7 : 8;
            if (rest) rows--;
            data.speed = (level <= 2 ? 5f : 5.3f + .075f * data.Chapter) - (rest ? .22f : 0);
            // Longer courses with a guaranteed penalty gate need room to rebuild before it.
            bool attrition = level >= 26 && level % 2 == 0;
            int best = data.startSoldiers;
            float position = 12;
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
                    int gap = level < 3 || (attrition && row == 1) ? 1 : Math.Max(2, best / 4);
                    low = best + (level % 3 == 2 ? gap : -gap);
                }
                else if (row == 3 && level >= 12 && level % 2 == 0)
                {
                    a = GateOp.Minus;
                    b = level % 4 == 0 ? GateOp.Divide : GateOp.Subtract;
                    high = Math.Max(1, best / 5);
                    low = b == GateOp.Divide ? 2 : 35;
                    if (level % 6 == 0) high = best * 2 / 3;
                }
                else
                {
                    high = level == 1 ? 2 : level == 2 ? 3 : rng.Next(4, 8) + row / 3;
                    low = Math.Max(1, high - rng.Next(2, 6));
                }
                bool swap = rng.Next(0, 2) == 0;
                var gate = new GateInfo { z = position,
                    leftOp = swap ? b : a, rightOp = swap ? a : b,
                    leftVal = swap ? low : high, rightVal = swap ? high : low };
                data.gates.Add(gate);
                best = Math.Max(Through(best, gate, true), Through(best, gate, false));

                float pressure = Math.Min(.94f, .71f + .00145f * level + .009f * row
                                + (data.IsFinale ? .04f : 0) - (rest ? .065f : 0));
                if (level > 10)
                {
                    // Scale pressure inside the run, not only by chapter. Previously an early
                    // miss could compound into an unwinnable boss even after perfect recovery.
                    float ramp = .70f + .12f * row / (rows - 1) + level * .00016f + (data.IsFinale ? .01f : 0);
                    pressure = Math.Min(pressure, ramp) - (attrition ? .019f : 0);
                }
                int hits = (int)Math.Ceiling(best * WaveVolleys * pressure);
                int bodies = Math.Max(2, Math.Min(18, (best + row + 1) / 2));
                data.packs.Add(new PackInfo { z = gate.z + 5, count = bodies, totalHits = hits });
                int gapZ = level <= 2 ? 38 : rng.Next(40, 45) + (row % 3 == 2 ? 2 : 0);
                if (row % 2 == 0)
                {
                    CacheKind bonus = level <= 2 ? (row == 0 ? CacheKind.Weapon : CacheKind.Beacon)
                        : (CacheKind)((level + row / 2 * 5 + data.Chapter) % 6);
                    if (row == rows - 1 && (bonus == CacheKind.Overclock || bonus == CacheKind.Shield)) bonus = CacheKind.Beacon;
                    data.crates.Add(new CrateInfo { z = gate.z + gapZ - 8.5f, afterWave = row,
                        x = rng.Next(0, 2) == 0 ? -2.1f : 2.1f, kind = bonus });
                }
                position += gapZ;
            }
            data.length = position + 5;
            float threshold = level == 1 ? .69f : level == 2 ? .72f :
                Math.Min(.975f, .745f + .0019f * level + (data.IsFinale ? .038f : 0) - (rest ? .06f : 0));
            // Preserve the finale spike without requiring every soldier at the last gate.
            if (level > 10)
                threshold = Math.Min(threshold, .747f + .00102f * level + (data.IsFinale ? .022f : 0) - (rest ? .045f : 0));
            data.bossHealth = (int)Math.Ceiling(best * BaseHit * BossVolleys * threshold);
            return data;
        }
    }
}
