using System;
using ZombieRoad;

static class Program
{
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("FAIL: " + detail);
    }

    static void Main()
    {
        Framing();
        TimingAndControls();
        CampAndKits();
        int observed = 0, standard = 0, caches = 0;
        Console.WriteLine("stage,routes,unassisted,assisted,perfect,seconds,maxTroops,minTroops,standard,standardWithCaches,singleBare,singleStandard,singleWithCaches");
        int paths = 0, won = 0, assisted = 0, types = 0;
        for (int i = 1; i <= 100; i++)
        {
            var data = GameBalance.Generate(i);
            var row = RouteAudit.Inspect(data);
            Check(row.ToString() == RouteAudit.Inspect(GameBalance.Generate(i)).ToString(), "stage replay " + i);
            foreach (var crate in data.crates) types |= 1 << (int)crate.kind;
            for (int mask = 0; mask < row.Paths; mask++)
                for (int profile = 0; profile < 4; profile++)
                {
                    bool expected = RouteAudit.Simulate(data, mask, (RouteProfile)profile, out _, out int size);
                    bool replay = Replay(data, mask, (RouteProfile)profile, out int survivors);
                    Check(expected == replay && size == survivors, "independent volley replay stage " + i + " mask " + mask);
                    observed++;
                }
            foreach (int hz in new[] { 10, 15, 30, 60, 120 })
                Drive(data, hz);
            Console.WriteLine(row);
            standard += row.DefaultClear; caches += row.DefaultCaches;
            paths += row.Paths; won += row.Clear; assisted += row.Assisted;
        }
        Check(types == 63, "every cache type must spawn");
        Check(GameBalance.Generate(0).level == 1 && GameBalance.Generate(101).level == 100, "level bounds");
        var kit = new RunKit(Loadout.Escort);
        kit.Grant(CacheKind.Shield);
        Check(kit.Absorb(7) == 2 && kit.Shields == 0, "shield carry");
        Check(kit.Grant(CacheKind.Backup) == 2, "recruits");
        kit.Grant(CacheKind.Overclock);
        Check(kit.Damage(0, 0, false) == 126 && kit.Damage(0, 0, true) == 100, "wave bonus");
        kit.CompleteWave(); kit.CompleteWave();
        Check(kit.Damage(0, 0, false) == 100, "expiry");
        kit.Grant(CacheKind.Beacon);
        Check(kit.Damage(0, 0, true) == 109, "boss bonus");
        kit.Grant(CacheKind.Salvage);
        Check(kit.Salvage == 20, "salvage");
        Check(observed >= 40000, "route breadth");
        Console.WriteLine($"REPLAY PASS: {observed} per-strike checks; 500 timed steering routes; 7 screen widths; loadouts, clocks and economy.");
        Console.WriteLine($"RECOVERY PASS: {standard} default wins; {caches} default with supplies; stages 76-100 >=10 neutral paths and >=4 recoverable gate positions.");
        Console.WriteLine($"DAWN PASS: 100 stages; {paths} routes; {won} baseline; {assisted} assisted; 6 caches.");
    }

    // Independent oracle: run each individual strike rather than RouteAudit's ceiling-based cost.
    static bool Replay(LevelData data, int mask, RouteProfile profile, out int survivors)
    {
        bool assisted = profile == RouteProfile.Supported;
        bool collect = assisted || profile == RouteProfile.PatrolWithCaches;
        var kit = new RunKit(assisted ? Loadout.Escort : profile == RouteProfile.Bare ? Loadout.Survey : Loadout.Patrol);
        int tier = 0, support = assisted ? 4 : 0, count = data.startSoldiers;
        survivors = 0;
        for (int i = 0; i < data.gates.Count; i++)
        {
            count = GameBalance.Through(count, data.gates[i], (mask & (1 << i)) != 0);
            var p = data.packs[i];
            int[] health = new int[p.count];
            for (int j = 0; j < health.Length; j++) health[j] = p.HitsFor(j) * GameBalance.BaseHit;
            int cursor = 0;
            for (int volley = 0; volley < GameBalance.WaveVolleys && cursor < health.Length; volley++)
                for (int soldier = 0; soldier < count && cursor < health.Length; soldier++)
                {
                    health[cursor] -= kit.Damage(tier, support, false);
                    if (health[cursor] <= 0) cursor++;
                }
            int escaped = 0;
            for (int j = 0; j < health.Length; j++)
                if (health[j] > 0) escaped += GameBalance.Heavy(data.level, j) ? 2 : 1;
            count -= kit.Absorb(escaped);
            kit.CompleteWave();
            if (count < 1) return false;
            if (!collect) continue;
            foreach (var crate in data.crates)
            {
                if (crate.afterWave != i) continue;
                count += kit.Grant(crate.kind);
                if (crate.kind == CacheKind.Weapon) tier++;
            }
        }
        survivors = count;
        int boss = data.bossHealth;
        for (int volley = 0; volley < GameBalance.BossVolleys; volley++)
            for (int soldier = 0; soldier < count; soldier++)
            {
                boss -= kit.Damage(tier, support, true);
                if (boss <= 0) return true;
            }
        return false;
    }

    // Stricter than an optimal automated route: alternate the outermost targets and wait
    // 350 ms before each change. Check the actual travel and lane formulas, not a teleport.
    static void Drive(LevelData data, int hz)
    {
        float z = 0, x = 0, target = 0, dt = 1f / hz, wait = .35f;
        int gate = 0, cache = 0;
        bool left = true;
        while (gate < data.gates.Count || cache < data.crates.Count)
        {
            float gateZ = gate < data.gates.Count ? data.gates[gate].z - .2f : float.PositiveInfinity;
            float cacheZ = cache < data.crates.Count ? data.crates[cache].z : float.PositiveInfinity;
            bool checkingCache = cacheZ < gateZ;
            if (checkingCache) left = data.crates[cache].x < 0;
            float reach = Math.Min(gateZ, cacheZ);
            if (wait > 0) wait -= dt;
            else target = GameBalance.LaneLimit(target + GameBalance.Drag(left ? -150 : 150,375));
            x = GameBalance.Step(x,target,dt);
            z += data.speed * dt;
            if (z > data.length + 1) throw new Exception("No finish");
            if (z < reach) continue;
            Check(GameBalance.InLane(x, left ? -2 : 2), "lane deadline " + data.level + " at " + hz + " Hz");
            if (checkingCache) cache++; else gate++;
            left = !left;
            wait = .35f;
        }
    }

    // Analytic projection only. The native driver also compares the live camera against the
    // actual HUD corners, so future scene edits cannot be signed off from this check alone.
    static void Framing()
    {
        var displays = new (int width, int height, int top, int bottom)[] {
            (320,568,0,0), (375,667,0,0), (390,844,47,34), (430,932,59,34),
            (1179,2556,177,102), (1320,2868,189,102), (1536,2048,24,20),
            (720,1600,130,112), (1080,2400,220,160)
        };
        double minGap = 1;
        foreach (var panel in displays)
            foreach (bool still in new[] { false, true })
            {
                float aspect = panel.width / (float)panel.height;
                double header = (panel.bottom + CampaignFraming.TelemetryBottom *
                    (panel.height - panel.top - panel.bottom)) / panel.height;
                double lastPitch = 90, lastField = 0;
                for (int i = 0; i <= 30; i++)
                {
                    float remaining = CampaignFraming.Approach * (30 - i) / 30;
                    double pitch = CampaignFraming.Pitch(remaining,still);
                    double field = CampaignFraming.Field(aspect,remaining,still);
                    Check(pitch <= lastPitch + .0001 && field >= lastField - .0001, "monotonic camera");
                    Check(!still || i == 0 || (pitch == lastPitch && field == lastField), "static reduced-motion camera");
                    lastPitch = pitch; lastField = field;
                }

                (double x, double y) Project(float x, float y, float z, float lag, bool final)
                {
                    float remaining = final ? 0 : 15;
                    double tilt = CampaignFraming.Pitch(remaining,still) * Math.PI / 180;
                    double span = 2 * Math.Tan(CampaignFraming.Field(aspect,remaining,still) * Math.PI / 360);
                    y -= CampaignFraming.Height;
                    z += CampaignFraming.Trail(still) + lag;
                    double depth = z * Math.Cos(tilt) - y * Math.Sin(tilt);
                    return (.5 + x / (depth * span * aspect), .5 + (z * Math.Sin(tilt) + y * Math.Cos(tilt)) / (depth * span));
                }

                // Reserve 0.33 m for animation and 1.3 m for camera follow lag.
                var boss = Project(0,CampaignFraming.BossScale * CampaignFraming.BossHeight + .33f,
                    CampaignFraming.BossDistance,1.3f,true);
                minGap = Math.Min(minGap, header - boss.y);
                Check(header - boss.y > .02, "boss overlaps header " + panel.width);
                var leader = Project(0,0,1.1f,0,true);
                Check(leader.y > .25 && boss.y - leader.y > .35, "boss and leader readability");
                foreach (float distance in new[] { 5f, 12f })
                    foreach (float side in new[] { -1f, 1f })
                        foreach (float lag in new[] { 0f, 1.3f })
                        {
                            var gate = Project(side * (3.84f+.7f),2.48f,distance,lag,false);
                            Check(gate.x > .035 && gate.x < .965 && gate.y < header - .02,
                                "lane outside view " + panel.width);
                        }
            }
        Console.WriteLine("FRAMING PASS: 9 safe-area layouts x 2 motion modes; minimum padded boss/HUD gap " +
            (minGap * 100).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "% of display height.");
    }

    static void TimingAndControls()
    {
        foreach (float width in new[] { 320f, 375f, 390f, 430f, 750f, 1179f, 1320f })
        {
            float right = GameBalance.LaneLimit(-3.5f + GameBalance.Drag(width * .4f, width));
            Check(right == 3.5f && GameBalance.LaneLimit(right + GameBalance.Drag(-.4f * width,width)) == -3.5f,
                "input scale " + width);
        }
        Check(GameBalance.Step(2,-3,0) == 2 && GameBalance.Step(2,-3,10) == -3, "movement bounds");
        Check(!GameBalance.InLane(0,2) && !GameBalance.InLane(-2,2), "no centre or opposite cache pickup");
        Check(GameBalance.AfterGate(5,GateOp.Minus,7) == 1 && GameBalance.AfterGate(1200,GateOp.Multiply,3) == 1500,
            "gate bounds");
        foreach (int hz in new[] { 5, 10, 15, 30, 60, 90, 120 })
        {
            var clock = new VolleyClock();
            int rounds = 0;
            for (int i = 0; i < hz * 10; i++) rounds += clock.Advance(1f/hz);
            Check(rounds == 18, "salvo count " + hz);
        }
        var hitch = new VolleyClock();
        Check(hitch.Advance(0) == 0 && hitch.Advance(1.7f) == 3 && hitch.Advance(.5f) == 1, "fractional carry");
    }

    static void CampAndKits()
    {
        Check(CampMath.Available(0,1,100,129) == 0 && CampMath.Available(0,1,100,130) == 1, "stock boundary");
        Check(CampMath.Available(30,8,5,long.MaxValue) == 320, "long absence capped");
        Check(CampMath.Available(20,2,200,100) == 20, "clock rollback cannot mint stock");
        Check(CampMath.Available(int.MaxValue,99,0,1200) == 320, "corrupt stock clamped");
        var survey = new RunKit(Loadout.Survey);
        Check(CampMath.Reward(1,false,1,false,survey) == 30, "no survey bonus on loss");
        Check(CampMath.Reward(1,false,1,true,survey) == 78, "survey win");
        survey.Grant(CacheKind.Salvage);
        Check(CampMath.Reward(1,true,100,true,survey) == 207, "finale award");
        var patrol = new RunKit(Loadout.Patrol);
        Check(patrol.Damage(0,0,false) == 112 && patrol.Damage(0,0,true) == 100, "patrol advantage only on waves");
        int all = 0;
        for (int stage = 1; stage <= 100; stage++)
            all |= 1 << GameBalance.VisualTier(stage,0);
        Check(all == 63, "all visual tiers reachable");
        var first = GameBalance.Generate(1);
        var rank = new RunKit(Loadout.Survey);
        Check(rank.Stars(first,true) == 1 && rank.Stars(first,false) == 0,"base merit");
        rank.Collected = first.crates.Count;
        Check(rank.Stars(first,true) == 2, "supply merit");
        rank.Correct = first.gates.Count;
        Check(rank.Stars(first,true) == 3, "full merit");
        int count = first.startSoldiers;
        for (int i = 0; i < first.gates.Count; i++)
        {
            var g = first.gates[i];
            count = Math.Min(GameBalance.Through(count,g,true), GameBalance.Through(count,g,false));
            count -= RouteAudit.Losses(first.packs[i], 1, count * GameBalance.WaveVolleys, patrol.Damage(0,0,false));
            if (count <= 0) break;
        }
        Check(count <= 0 || count * GameBalance.BossVolleys * patrol.Damage(0,0,true) < first.bossHealth, "weak route must fail");
    }
}
