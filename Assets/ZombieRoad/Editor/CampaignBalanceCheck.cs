using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ZombieRoad
{
    public static class CampaignBalanceCheck
    {
        [MenuItem("ZombieRoad/QA/Validate every campaign route")]
        public static void Validate()
        {
            int paths = 0, wins = 0, supported = 0, standard = 0, cached = 0, seen = 0;
            try
            {
                for (int level = 1; level <= 100; level++)
                {
                    var course = GameBalance.Generate(level);
                    var report = RouteAudit.Inspect(course);
                    foreach (var cache in course.crates) seen |= 1 << (int)cache.kind;
                    paths += report.Paths;
                    wins += report.Clear;
                    supported += report.Assisted;
                    standard += report.DefaultClear;
                    cached += report.DefaultCaches;
                    if (level <= 3 || level % 10 == 0)
                        Debug.Log("DAWN course: " + report);
                }
                if (seen != 63) throw new System.InvalidOperationException("Not all six cache types occur.");
                Debug.Log("DAWN BALANCE PASS: 100 stages, " + paths + " routes, " +
                          wins + " base wins, " + supported + " supported wins, " + standard +
                          " standard wins, " + cached + " standard with caches; 6 cache types.");
            }
            catch (System.Exception ex)
            {
                throw new BuildFailedException(ex.Message);
            }
        }
    }
}
