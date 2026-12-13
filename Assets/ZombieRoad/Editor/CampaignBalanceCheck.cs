using UnityEditor.Build;
using UnityEngine;

namespace ZombieRoad
{
    internal static class CampaignBalanceCheck
    {
        public static void Validate()
        {
            int routes = 0;
            for (int level = 1; level <= 100; level++)
            {
                var data = GameBalance.Generate(level);
                int rows = data.gates.Count;
                int wins = 0, supportedWins = 0, perfectRoutes = 0;
                for (int mask = 0; mask < 1 << rows; mask++)
                {
                    bool perfect = true;
                    int troops = data.startSoldiers;
                    for (int i = 0; i < rows; i++)
                    {
                        var gate = data.gates[i];
                        int left = GameBalance.Through(troops, gate, true);
                        int right = GameBalance.Through(troops, gate, false);
                        troops = (mask & (1 << i)) != 0 ? left : right;
                        perfect &= troops == Mathf.Max(left, right);
                        var pack = data.packs[i];
                        int hits = 0;
                        for (int j = 0; j < pack.count; j++) hits += pack.HitsFor(j);
                        if (perfect && hits > troops * GameBalance.WaveVolleys)
                            throw new BuildFailedException("Unavoidable wave losses in level " + level);
                        if (i + 1 < rows && data.gates[i + 1].z - pack.z <
                            (GameBalance.WaveVolleys + 2) * GameBalance.VolleyInterval * 5 + 4)
                            throw new BuildFailedException("Insufficient steering time in level " + level);
                    }
                    // Ignore attrition here so imperfect routes have the most optimistic possible outcome.
                    int shots = troops * GameBalance.BossVolleys;
                    bool winsUnassisted = shots * GameBalance.HitDamage(0, 0, true) >= data.bossHealth;
                    bool winsSupported = shots * GameBalance.HitDamage(data.crates.Count, 4, true) >= data.bossHealth;
                    if (winsUnassisted) wins++;
                    if (winsSupported) supportedWins++;
                    if (perfect)
                    {
                        perfectRoutes++;
                        if (!winsUnassisted) throw new BuildFailedException("Boss exceeds perfect route in level " + level);
                    }
                    routes++;
                }
                if (perfectRoutes != 1 || level <= 2 && wins < 2 ||
                    level >= 3 && (wins != 1 || supportedWins > rows))
                    throw new BuildFailedException("Difficulty curve failed in level " + level +
                        " (perfect/base/full support: " + perfectRoutes + "/" + wins + "/" + supportedWins + ")");
                if (level <= 3)
                    Debug.Log("Campaign level " + level + " boss HP=" + data.bossHealth +
                        " baseline routes=" + wins + "/" + (1 << rows) + " fully supported=" + supportedWins);
            }
            Debug.Log("Campaign balance passed: 100 levels, " + routes + " gate routes.");
        }
    }
}
