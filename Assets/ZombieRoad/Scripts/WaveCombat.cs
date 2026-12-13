using System.Collections.Generic;
using UnityEngine;

namespace ZombieRoad
{
    // Encounters resolve on salvo boundaries so a dropped frame cannot cost a shot.
    public class WaveCombat
    {
        readonly List<Zombie> enemies = new List<Zombie>();
        readonly GameManager game;
        VolleyClock clock;
        readonly List<Zombie> staged = new List<Zombie>(18);
        int targetIndex;
        int startingHealth;
        public float Remaining
        {
            get
            {
                if (!Active || startingHealth < 1) return 0;
                float total = 0;
                for (int i = targetIndex; i < enemies.Count; i++)
                    if (enemies[i] != null && enemies[i].Alive) total += enemies[i].hp;
                return Mathf.Clamp01(total / startingHealth);
            }
        }
        public int RoundsLeft { get; private set; }
        public bool Active => RoundsLeft > 0;
        public bool IsBoss { get; private set; }

        public WaveCombat(GameManager game) { this.game = game; }

        public void Start(PackInfo pack, Transform parent)
        {
            enemies.Clear();
            clock = default;
            targetIndex = 0;
            IsBoss = pack == null;
            startingHealth = IsBoss ? game.Data.bossHealth : pack.totalHits * GameBalance.BaseHit;
            RoundsLeft = IsBoss ? GameBalance.BossVolleys : GameBalance.WaveVolleys;
            float z = game.Squad.LeaderZ;
            int count = IsBoss ? 1 : pack.count;
            for (int i = 0; i < count; i++)
            {
                var enemy = i < staged.Count ? staged[i] : Make(pack, parent, i);
                var pos = enemy.transform.position;
                pos.z += z;
                enemy.transform.position = pos;
                enemy.gameObject.SetActive(true);
                enemies.Add(enemy);
            }
            staged.Clear();
        }

        // Build one inactive actor per frame while the road is clear. Only active actors
        // register with Zombie.All; support actions can never affect a future encounter.
        public void Prepare(PackInfo pack, Transform parent)
        {
            if (Active || staged.Count >= (pack == null ? 1 : pack.count)) return;
            var actor = Make(pack, parent, staged.Count);
            actor.gameObject.SetActive(false);
            staged.Add(actor);
        }

        Zombie Make(PackInfo pack, Transform parent, int i)
        {
            if (pack == null)
                return Zombie.Spawn(new Vector3(0, 0, CampaignFraming.BossDistance), game.Data.bossHealth,
                    1.1f, CampaignFraming.BossScale, parent, ZombieType.Boss);
            int col = i % 6;
            float x = (col - (Mathf.Min(6, pack.count - i + col) - 1) * .5f) * 1.12f;
            ZombieType type = ZombieType.Normal;
            if (GameBalance.Heavy(game.CurrentLevel, i)) type = ZombieType.Tank;
            else if (game.CurrentLevel >= 4 && i % 3 == 0) type = ZombieType.Runner;
            float scale = type == ZombieType.Tank ? 1.4f : type == ZombieType.Runner ? .82f : 1f;
            return Zombie.Spawn(new Vector3(x, 0, 19 + i / 6 * 1.4f), pack.HitsFor(i) * GameBalance.BaseHit,
                type == ZombieType.Runner ? 2.6f : 1.6f, scale, parent, type);
        }

        public void ExtendFrozenWave()
        {
            if (Active && !IsBoss) RoundsLeft += 2;
        }

        public void Tick(float dt)
        {
            int due = clock.Advance(dt);
            while (Active && due-- > 0)
            {
                var squad = game.Squad;
                int damage = game.Kit.Damage(squad.tierIndex, game.Camp.FireSupport, IsBoss);
                DawnAudio.Play(Cue.Volley, IsBoss ? .56f : .4f);
                for (int i = 0; i < squad.Count; i++)
                {
                    SkipDefeated();
                    if (targetIndex == enemies.Count) break;
                    var enemy = enemies[targetIndex];
                    // Logical shots are never capped; only their presentation is.
                    if (i < squad.soldiers.Count && i < GameBalance.ShooterCap)
                        squad.soldiers[i].FireAt(enemy, damage);
                    else enemy.Damage(damage);
                }
                SkipDefeated();
                RoundsLeft--;
                if (targetIndex == enemies.Count)
                {
                    RoundsLeft = 0;
                    if (IsBoss) game.WinLevel();
                    else game.Kit.CompleteWave();
                }
                else if (!Active)
                {
                    if (IsBoss) game.LoseLevel();
                    else
                    {
                        int losses = 0;
                        foreach (var enemy in enemies)
                        {
                            if (enemy == null || !enemy.Alive) continue;
                            losses += enemy.type == ZombieType.Tank ? 2 : 1;
                            enemy.Damage(enemy.hp);
                        }
                        game.Kit.CompleteWave();
                        game.LosePeople(losses);
                    }
                }
            }
        }

        void SkipDefeated()
        {
            while (targetIndex < enemies.Count &&
                   (enemies[targetIndex] == null || !enemies[targetIndex].Alive)) targetIndex++;
        }
    }
}
