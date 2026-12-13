using System.Collections.Generic;
using UnityEngine;

namespace ZombieRoad
{
    // Encounters resolve on salvo boundaries so a dropped frame cannot cost a shot.
    public class WaveCombat
    {
        readonly List<Zombie> enemies = new List<Zombie>();
        readonly GameManager game;
        float clock;
        int targetIndex;
        public int RoundsLeft { get; private set; }
        public bool Active => RoundsLeft > 0;
        public bool IsBoss { get; private set; }

        public WaveCombat(GameManager game) { this.game = game; }

        public void Start(PackInfo pack, Transform parent)
        {
            enemies.Clear();
            clock = 0f;
            targetIndex = 0;
            IsBoss = pack == null;
            RoundsLeft = IsBoss ? GameBalance.BossVolleys : GameBalance.WaveVolleys;
            float z = game.Squad.LeaderZ;
            if (IsBoss)
            {
                enemies.Add(Zombie.Spawn(new Vector3(0, 0, z + 12), game.Data.bossHealth,
                    1.1f, 2.2f, parent, ZombieType.Boss));
                return;
            }
            for (int i = 0; i < pack.count; i++)
            {
                int col = i % 6;
                float x = (col - (Mathf.Min(6, pack.count - i + col) - 1) * .5f) * 1.12f;
                ZombieType type = ZombieType.Normal;
                if (game.CurrentLevel >= 12 && i % 7 == 0) type = ZombieType.Tank;
                else if (game.CurrentLevel >= 4 && i % 3 == 0) type = ZombieType.Runner;
                float scale = type == ZombieType.Tank ? 1.4f : type == ZombieType.Runner ? .82f : 1f;
                enemies.Add(Zombie.Spawn(new Vector3(x, 0, z + 19 + i / 6 * 1.4f),
                    pack.HitsFor(i) * GameBalance.BaseHit, type == ZombieType.Runner ? 2.6f : 1.6f,
                    scale, parent, type));
            }
        }

        public void ExtendFrozenWave()
        {
            if (Active && !IsBoss) RoundsLeft += 2;
        }

        public void Tick(float dt)
        {
            clock += dt;
            while (Active && clock >= GameBalance.VolleyInterval)
            {
                clock -= GameBalance.VolleyInterval;
                var squad = game.Squad;
                int damage = GameBalance.HitDamage(squad.tierIndex, game.Camp.FireSupport, IsBoss);
                for (int i = 0; i < squad.Count; i++)
                {
                    SkipDefeated();
                    if (targetIndex == enemies.Count) break;
                    var enemy = enemies[targetIndex];
                    squad.soldiers[i % squad.soldiers.Count].FireAt(enemy, damage);
                }
                SkipDefeated();
                RoundsLeft--;
                if (targetIndex == enemies.Count)
                {
                    RoundsLeft = 0;
                    if (IsBoss) game.WinLevel();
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
                        squad.RemoveSoldiers(losses);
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
