using UnityEngine;

namespace ZombieRoad
{
    public class SkillManager : MonoBehaviour
    {
        public float rocketCd = 12f;
        public float freezeCd = 18f;
        float rocketReadyAt;
        float freezeReadyAt;

        public float RocketFrac { get { return Mathf.Clamp01((rocketReadyAt - Time.time) / rocketCd); } }
        public float FreezeFrac { get { return Mathf.Clamp01((freezeReadyAt - Time.time) / freezeCd); } }

        // Vào màn mới / chơi lại: skill sẵn sàng ngay, không kéo hồi chiêu từ màn trước
        public void ResetCooldowns()
        {
            rocketReadyAt = 0f;
            freezeReadyAt = 0f;
        }

        public bool CanAssist
        {
            get
            {
                var game = GameManager.I;
                return game != null && game.State == GameState.Playing && game.Combat != null
                    && game.Combat.Active && !game.Combat.IsBoss;
            }
        }

        public void FireRocket()
        {
            if (!CanAssist || Time.time < rocketReadyAt) return;
            rocketReadyAt = Time.time + rocketCd;
            var gm = GameManager.I;
            var centre = gm.Squad.transform.position + Vector3.forward * 11;
            // A single support pulse is resolved on this wave only. No orphaned
            // coroutine may damage a later wave or an already-reset run.
            foreach (var enemy in Zombie.All)
                if (enemy != null && enemy.Alive && enemy.type != ZombieType.Boss)
                    enemy.Damage(GameBalance.BaseHit * 3);
            FX.Burst(centre + Vector3.up, DawnUI.Gold, 4);
            DawnAudio.Play(Cue.Pulse);
            CameraRig.Shake(.2f, .26f);
            UIManager.I.Flash(new Color(1f, .5f, .1f, .16f));
            UIManager.I.Toast("脉冲支援   /   全体削弱");
        }

        public void Freeze()
        {
            if (!CanAssist || Time.time < freezeReadyAt) return;
            var gm = GameManager.I;
            freezeReadyAt = Time.time + freezeCd;
            gm.Combat.ExtendFrozenWave();

            var all = Zombie.All;
            for (int i = 0; i < all.Count; i++)
            {
                var z = all[i];
                if (z == null || !z.Alive) continue;
                z.frozenUntil = Time.time + 4f;
            }
            FX.Burst(gm.Squad.transform.position + Vector3.forward * 8f, DawnUI.Ice, 3);
            DawnAudio.Play(Cue.Frost);
            UIManager.I.Toast("寒潮支援   /   追加 2 轮");
            CameraRig.Shake(0.25f, 0.25f);
            if (UIManager.I != null) UIManager.I.Flash(new Color(0.4f, 0.85f, 1f, .17f));
        }
    }
}
