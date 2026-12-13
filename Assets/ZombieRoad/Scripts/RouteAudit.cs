using System;

namespace ZombieRoad
{
    public enum RouteProfile { Bare, Supported, Patrol, PatrolWithCaches }

    public struct CourseReport
    {
        public int Level, Paths, Clear, Assisted, Flawless, Duration, BestSize, WorstSize;
        public int DefaultClear, DefaultCaches, BareRecovery, DefaultRecovery, CacheRecovery;
        public override string ToString() => Level + "," + Paths + "," + Clear + "," + Assisted + "," +
            Flawless + "," + Duration + "," + BestSize + "," + WorstSize + "," + DefaultClear + "," +
            DefaultCaches + "," + BareRecovery + "," + DefaultRecovery + "," + CacheRecovery;
    }

    // Count every actual strike, including overkill and heavy losses. No imaginary fractional hits.
    public static class RouteAudit
    {
        public static int Losses(PackInfo pack, int level, int shots, int damage)
        {
            int losses = 0;
            for (int i = 0; i < pack.count; i++)
            {
                int needed = (pack.HitsFor(i) * GameBalance.BaseHit + damage - 1) / damage;
                shots -= needed;
                if (shots < 0) losses += GameBalance.Heavy(level, i) ? 2 : 1;
            }
            return losses;
        }

        // A neutral survey kit has no combat advantage. Optional active powers are never required.
        public static bool Simulate(LevelData data, int mask, RouteProfile profile, out bool perfect,
                                    out int size, int mistake = -1)
        {
            int soldiers = data.startSoldiers, tier = 0, cache = 0;
            var kit = new RunKit(profile == RouteProfile.Bare ? Loadout.Survey :
                profile == RouteProfile.Supported ? Loadout.Escort : Loadout.Patrol);
            int support = profile == RouteProfile.Supported ? 4 : 0;
            bool collect = profile == RouteProfile.Supported || profile == RouteProfile.PatrolWithCaches;
            perfect = true;
            for (int i = 0; i < data.gates.Count; i++)
            {
                GateInfo gate = data.gates[i];
                int left = GameBalance.Through(soldiers, gate, true);
                int right = GameBalance.Through(soldiers, gate, false);
                soldiers = mistake < 0 ? ((mask & (1 << i)) != 0 ? left : right) :
                    (i == mistake ? Math.Min(left,right) : Math.Max(left,right));
                perfect &= soldiers == Math.Max(left, right);
                int losses = Losses(data.packs[i], data.level, soldiers * GameBalance.WaveVolleys,
                                    kit.Damage(tier, support, false));
                if (profile == RouteProfile.Bare && perfect && losses > 0) Fail(data, "unavoidable wave loss");
                soldiers = Math.Max(0, soldiers - kit.Absorb(losses));
                kit.CompleteWave();
                if (soldiers == 0) { size = 0; return false; }
                if (collect && cache < data.crates.Count && data.crates[cache].afterWave == i)
                {
                    var k = data.crates[cache++].kind;
                    soldiers += kit.Grant(k);
                    if (k == CacheKind.Weapon) tier = Math.Min(tier + 1, GameBalance.Tiers.Length - 1);
                }
            }
            size = soldiers;
            return soldiers * GameBalance.BossVolleys * kit.Damage(tier, support, true) >= data.bossHealth;
        }

        // Force precisely one strictly inferior choice and then play optimally. Ties cannot
        // count as forgiven mistakes. The result counts distinct gate positions, not masks.
        static int Recoveries(LevelData data, RouteProfile profile)
        {
            int rescued = 0;
            for (int row = 0; row < data.gates.Count; row++)
                if (Simulate(data, 0, profile, out bool perfect, out _, row) && !perfect) rescued++;
            return rescued;
        }

        static void Fail(LevelData data, string message) =>
            throw new InvalidOperationException("Campaign stage " + data.level + ": " + message);

        public static CourseReport Inspect(LevelData data)
        {
            int rows = data.gates.Count;
            if (rows < 3 || rows > 8 || data.packs.Count != rows) Fail(data, "unmatched gates");
            for (int i = 0; i < rows; i++)
            {
                var pack = data.packs[i];
                int sum = 0;
                for (int j = 0; j < pack.count; j++) sum += pack.HitsFor(j);
                if (pack.count <= 0 || sum != pack.totalHits || pack.totalHits < pack.count)
                    Fail(data, "invalid wave budget");
                float next = (i + 1 == rows ? data.length : data.gates[i + 1].z);
                float free = (next - pack.z) / data.speed - (GameBalance.WaveVolleys + 2) * GameBalance.VolleyInterval;
                if (free < 1.25f) Fail(data, "insufficient room after an extended wave");
            }
            foreach (var crate in data.crates)
            {
                float next = crate.afterWave + 1 == rows ? data.length : data.gates[crate.afterWave + 1].z;
                if (Math.Abs(crate.x) > GameBalance.RoadHalfWidth - .5f ||
                    (next - crate.z) / data.speed < 1.1f || crate.z <= data.packs[crate.afterWave].z)
                    Fail(data, "invalid cache path");
            }
            var r = new CourseReport { Level = data.level, Paths = 1 << rows, Duration = data.TargetSeconds, WorstSize = int.MaxValue };
            for (int mask = 0; mask < r.Paths; mask++)
            {
                bool won = Simulate(data, mask, RouteProfile.Bare, out bool perfect, out int survivors);
                if (perfect && !won) Fail(data, "unassisted perfect play lost");
                if (perfect) r.Flawless++;
                if (won) r.Clear++;
                if (Simulate(data, mask, RouteProfile.Supported, out _, out _)) r.Assisted++;
                if (Simulate(data, mask, RouteProfile.Patrol, out _, out _)) r.DefaultClear++;
                if (Simulate(data, mask, RouteProfile.PatrolWithCaches, out _, out _)) r.DefaultCaches++;
                r.BestSize = Math.Max(r.BestSize, survivors);
                r.WorstSize = Math.Min(r.WorstSize, survivors);
            }
            if (r.Flawless < 1 || r.Clear < 1 || r.Clear == r.Paths || r.Assisted < r.Clear)
                Fail(data, "degenerate route distribution " + r);
            r.BareRecovery = Recoveries(data, RouteProfile.Bare);
            r.DefaultRecovery = Recoveries(data, RouteProfile.Patrol);
            r.CacheRecovery = Recoveries(data, RouteProfile.PatrolWithCaches);
            int minPaths = data.level >= 76 ? 10 : data.level >= 51 ? 5 : 4;
            int minMistakes = data.level >= 76 ? 4 : data.level >= 26 ? 3 : 2;
            int minWithCaches = data.level >= 51 ? 5 : data.level >= 26 ? 4 : 2;
            if (r.Clear < minPaths || r.DefaultClear < minPaths || r.DefaultCaches < r.DefaultClear ||
                r.BareRecovery < minMistakes || r.DefaultRecovery < minMistakes || r.CacheRecovery < minWithCaches)
                Fail(data, "too few distinct ways to recover " + r);
            if (data.level >= 76 && data.level % 10 != 5 && 4 * r.DefaultClear > r.Paths)
                Fail(data, "endgame too forgiving without supplies " + r);
            if (r.Duration < 26 || r.Duration > 70) Fail(data, "duration out of bounds");
            return r;
        }
    }
}
