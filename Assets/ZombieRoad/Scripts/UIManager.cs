using System.Collections;
using static ZombieRoad.DawnUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieRoad
{
    public class SteerArea : MonoBehaviour, IDragHandler
    {
        public void OnDrag(PointerEventData eventData)
        {
            var gm = GameManager.I;
            if (gm == null || gm.Squad == null || gm.State != GameState.Playing) return;
            // A third of the usable width moves the leader across both lanes, independent of DPI.
            float width = Mathf.Max(1f, Screen.safeArea.width);
            gm.Squad.Steer(GameBalance.Drag(eventData.delta.x, width));
        }
    }

    public class UIManager : MonoBehaviour
    {
        public static UIManager I;

        RectTransform safe, hud, assistance, briefing, report, pause;
        Text title, briefingFacts, briefingHint, bonusHint, kitTip, people, runStatus, boosts, hint, toast,
            primaryResult, resultStats, details, badges, resultTip, confirmLabel, freezeLabel, pulseLabel;
        readonly Button[] kits = new Button[3];
        readonly Text[] kitLabels = new Text[3];
        Button freeze, pulse, next, retry;
        Image progress, health, flash;
        Coroutine toastRoutine, flashRoutine;
        int cachedCount = -1, priorHudKey = -1, priorBonusKey = -1, priorPulse = -1, priorFreeze = -1;
        float nextStatus;
        static GameManager Game => GameManager.I;

        public static UIManager Create()
        {
            var ui = new GameObject("Dawn interface").AddComponent<UIManager>();
            I = ui;
            ui.Build();
            return ui;
        }

        void Build()
        {
            safe = Surface(transform, 10, "Run");
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
            var steering = Fill(safe.parent,"SteerArea",0,0,1,1,Color.clear,true);
            steering.gameObject.AddComponent<SteerArea>();
            steering.transform.SetAsFirstSibling();
            hud = Rect(safe,"In mission",0,0,1,1);
            Fill(hud,"Telemetry",0,CampaignFraming.TelemetryBottom,1,1 - CampaignFraming.TelemetryBottom,Glass);
            people = Label(hud,"",.04f,.917f,.32f,.073f,42,Paper,TextAnchor.MiddleLeft,true);
            runStatus = Label(hud,"",.34f,.937f,.47f,.052f,26,Paper,TextAnchor.MiddleCenter,true);
            var track = Fill(hud,"Distance",.36f,.913f,.43f,.009f,Steel);
            progress = Fill(track.transform,"Distance fill",0,0,1,1,Mint);
            var hp = Fill(hud,"Resistance",.36f,.893f,.43f,.008f,Steel);
            health = Fill(hp.transform,"Resistance fill",0,0,1,1,Coral);
            Action(hud,"暂停","暂停",.824f,.89f,.154f,.093f,() => Game.Pause(true),out _,false,25);
            boosts = Label(hud,"",.04f,.874f,.30f,.046f,21,Mint);
            assistance = Rect(hud,"Road assistance",0,0,1,1);
            var callout = Fill(assistance,"Directions",.1f,.135f,.8f,.054f,Glass);
            hint = Label(callout.transform,"",.018f,0,.964f,1,26,Paper,TextAnchor.MiddleCenter,true);
            pulse = Action(assistance,"脉冲","脉冲",.045f,.023f,.32f,.094f,() => Game.Skills.FireRocket(),out pulseLabel);
            freeze = Action(assistance,"寒潮","寒潮",.635f,.023f,.32f,.094f,() => Game.Skills.Freeze(),out freezeLabel);
            var steeringTip = Fill(assistance,"Steer hint",.377f,.035f,.246f,.072f,Glass);
            Label(steeringTip.transform,"左右滑动",.025f,0,.95f,1,23,Paper,TextAnchor.MiddleCenter);
            var toastBase = Fill(assistance,"Notification",.085f,.203f,.83f,.055f,Navy);
            toast = Label(toastBase.transform,"",.02f,0,.96f,1,29,Gold,TextAnchor.MiddleCenter,true);
            toastBase.gameObject.SetActive(false);

            briefing = Rect(safe,"Briefing",0,0,1,1);
            Fill(briefing,"Mission header",0,.845f,1,.155f,Glass);
            Mark(briefing,.056f,.948f,Gold);
            Label(briefing,"潮 汐 线   /   任 务 简 报",.122f,.937f,.77f,.045f,24,Gold);
            title = Label(briefing,"",.052f,.851f,.89f,.087f,47,Paper,TextAnchor.MiddleLeft,true);
            Fill(briefing,"Briefing panel",0,0,1,.455f,Glass,true);
            Fill(briefing,"Signal border",0,.451f,1,.004f,Gold);
            briefingFacts = Label(briefing,"",.05f,.381f,.9f,.062f,30,Paper,TextAnchor.MiddleLeft,true);
            briefingHint = Label(briefing,"",.05f,.327f,.90f,.052f,25,Muted);
            bonusHint = Label(briefing,"",.05f,.277f,.90f,.049f,23,Mint);
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                kits[i] = Action(briefing,GameBalance.KitNames[i],GameBalance.KitNames[i],.05f + .305f * i,.191f,
                    .289f,.071f,() => SelectKit(choice),out kitLabels[i],false,29);
            }
            kitTip = Label(briefing,"",.05f,.127f,.9f,.058f,24,Paper,TextAnchor.MiddleCenter);
            Action(briefing,"基地经营","基地经营",.05f,.021f,.355f,.09f,() => Game.Camp.OpenManagement(),out _);
            Action(briefing,"StartPanel","开始撤离",.425f,.021f,.525f,.09f,() => Game.StartRun(),out _,true,36);

            report = Rect(safe,"After action",0,0,1,1);
            Fill(report,"Shade",0,0,1,1,Shade,true);
            Fill(report,"Report",.037f,.14f,.926f,.72f,Glass);
            Fill(report,"Signal",.037f,.854f,.926f,.006f,Gold);
            Mark(report,.10f,.798f,Gold);
            Label(report,"潮 汐 线   /   行 动 报 告",.162f,.783f,.75f,.056f,25,Gold);
            primaryResult = Label(report,"",.093f,.679f,.815f,.1f,61,Paper,TextAnchor.MiddleLeft,true);
            resultStats = Label(report,"",.093f,.596f,.815f,.061f,29,Paper);
            Fill(report,"Rule",.093f,.58f,.815f,.002f,Steel);
            details = Label(report,"",.093f,.491f,.815f,.068f,30,Paper,TextAnchor.MiddleLeft,true);
            badges = Label(report,"",.093f,.419f,.815f,.064f,28,Mint);
            resultTip = Label(report,"",.093f,.316f,.815f,.085f,24,Muted);
            Action(report,"基地经营","基地经营",.091f,.19f,.326f,.092f,() => Game.Camp.OpenManagement(),out _,false,29);
            next = Action(report,"WinPanel","下一关",.438f,.19f,.468f,.092f,
                () => Game.NextLevel(),out confirmLabel,true);
            retry = Action(report,"LosePanel","再次挑战",.438f,.19f,.468f,.092f,
                () => Game.Retry(),out _,true);

            pause = Rect(safe,"Paused",0,0,1,1);
            Fill(pause,"Shade",0,0,1,1,Shade,true);
            Fill(pause,"Pause panel",.025f,.123f,.95f,.755f,Glass);
            Label(pause,"行动暂停",.065f,.747f,.87f,.107f,52,Paper,TextAnchor.MiddleLeft,true);
            Label(pause,"战斗时才能使用支援，首领战不能使用。",.065f,.666f,.87f,.059f,26,Muted);
            Label(pause,"脉冲削弱整波敌人，寒潮额外增加两轮齐射。",.065f,.605f,.87f,.06f,25,Muted);
            DrawSettings(pause,.493f,.085f);
            Action(pause,"继续","继续撤离",.055f,.36f,.89f,.096f,() => Game.Pause(false),out _,true,34);
            Action(pause,"重开","重新开始",.055f,.242f,.431f,.085f,() => Game.Retry(),out _,false,28);
            Action(pause,"放弃","放弃并回营",.50f,.242f,.445f,.085f,() => { Game.Retry(); Game.Camp.Open(); },out _,false,28);
            Label(pause,"重新开始或放弃本局，不会结算补给。",.056f,.155f,.89f,.06f,23,Muted,TextAnchor.MiddleCenter);
            flash = Fill(safe.parent,"Impact",0,0,1,1,Color.clear);
        }

        void SelectKit(int index)
        {
            PlayerPrefs.SetInt(Preferences.Key("Kit"),index);
            PlayerPrefs.Save();
            ApplyKit(index);
        }

        void ApplyKit(int index)
        {
            for (int i = 0; i < 3; i++)
            {
                kits[i].image.color = i == index ? Mint : Steel;
                kitLabels[i].color = i == index ? Navy : Paper;
            }
            kitTip.text = GameBalance.KitTips[index];
        }

        void SetPanel(RectTransform panel)
        {
            hud.gameObject.SetActive(panel == hud);
            briefing.gameObject.SetActive(panel == briefing);
            pause.gameObject.SetActive(panel == pause);
            report.gameObject.SetActive(panel == report);
        }

        public void ShowStart(int level)
        {
            StopAllCoroutines();
            toastRoutine = flashRoutine = null;
            toast.transform.parent.gameObject.SetActive(false);
            flash.color = Color.clear;
            SetPanel(briefing);
            var data = Game.Data;
            title.text = level.ToString("00") + "   /   " + GameBalance.Districts[data.Chapter];
            briefingFacts.text = data.gates.Count + " 道门     " + data.crates.Count + " 份补给     约 " +
                data.TargetSeconds + " 秒" + (data.IsFinale ? "   ·   终章" : "");
            briefingHint.text = level <= 2 ? "向左右滑动选门，人数越多，齐射越强。" :
                "选出人数更多的门，沿补给箱所在一侧通过。";
            bonusHint.text = level <= 2 ? "对准补给箱所在车道即可收集，战斗自动进行。" :
                "首份补给  /  " + GameBalance.BonusNames[(int)data.crates[0].kind] + "     最佳  " + Game.BestStars + " 星";
            ApplyKit((int)Game.Selected);
            cachedCount = priorHudKey = priorBonusKey = priorPulse = priorFreeze = -1;
            nextStatus = 0;
        }

        public void HidePanels()
        {
            SetPanel(hud);
            nextStatus = 0;
            SetHUD(Game.CurrentLevel, Game.Squad.Count, 0);
        }

        public void ShowPause(bool value) { SetPanel(value ? pause : hud); }
        public void ShowWin(int level, bool isLast) { Finish(level, true, isLast); }
        public void ShowLose(int level) { Finish(level, false, false); }

        void Finish(int level, bool won, bool last)
        {
            SetPanel(report);
            var kit = Game.Kit;
            next.gameObject.SetActive(won);
            retry.gameObject.SetActive(!won);
            primaryResult.text = won ? (last ? "百关全线撤离" : "撤离成功") :
                (Game.Combat.IsBoss ? "首领突破防线" : "小队失联");
            primaryResult.color = won ? Paper : Coral;
            resultStats.text = "第 " + level + " 关   /   " + Mathf.CeilToInt(Game.Elapsed) + " 秒   /   补给  +" + Game.Camp.LastReward;
            details.text = "选门 " + kit.Correct + "/" + Game.Data.gates.Count + "    收集 " + kit.Collected +
                "/" + Game.Data.crates.Count + "    生还 " + Game.Squad.Count;
            badges.text = won ? "本关  " + Game.Stars + " 星       最佳  " + Game.BestStars + " 星" :
                "护盾抵消 " + kit.Blocked + " 人     战斗减员 " + Game.LostPeople + " 人";
            resultTip.text = won ? (last ? "潮汐线已全线贯通。重返第一关会保留营地和星级。" :
                Game.Stars == 3 ? "全程最佳选门，补给全部回收。" : "通关、全程最佳选门、收齐补给各得一星。") :
                Game.Combat.IsBoss ? "终点无法使用支援。优先扩大队伍，留意首领增幅补给。" :
                "试试护送配置，在人数较少时使用脉冲或寒潮支援。";
            confirmLabel.text = last ? "重返第一关" : "进入第 " + (level + 1) + " 关";
        }

        public void ShowBoss()
        {
            assistance.gameObject.SetActive(false);
        }
        public void SetHUD(int level, int count, float fraction)
        {
            var match = Game.Combat;
            var kit = Game.Kit;
            if (cachedCount != count)
            {
                cachedCount = count;
                people.text = count + " 人";
            }
            bool onRoad = !match.IsBoss && Game.Data.length - Game.Squad.LeaderZ > CampaignFraming.Approach;
            if (assistance.gameObject.activeSelf != onRoad) assistance.gameObject.SetActive(onRoad);
            int key = Game.GatesPassed * 100 + match.RoundsLeft + (match.IsBoss ? 10000 : 0);
            if (key != priorHudKey)
            {
                priorHudKey = key;
                runStatus.text = match.Active ? (match.IsBoss ? "首领  " : "尸群  ") + "余 " + match.RoundsLeft + " 轮" :
                    "第 " + level + " 关    " + Game.GatesPassed + "/" + Game.Data.gates.Count + " 门";
                health.transform.parent.gameObject.SetActive(match.Active);
                nextStatus = 0;
            }
            int buffKey = kit.Blocked + 32 * kit.Shields + 1024 * kit.Collected + 8192 * kit.BoostWaves;
            if (buffKey != priorBonusKey)
            {
                priorBonusKey = buffKey;
                boosts.text = "盾 " + kit.Shields + "  " + (kit.BoostWaves > 0 ? "增幅 " + kit.BoostWaves :
                    (kit.BeaconPower > 0 ? "首领 +" + kit.BeaconPower + "%" : "补给 " + kit.Collected));
                nextStatus = 0;
            }
            Meter(progress, fraction);
            if (match.Active) Meter(health, match.Remaining);
            if (!onRoad || Time.time < nextStatus) return;
            nextStatus = Time.time + .18f;
            var cache = Game.NextCache;
            var gate = Game.GatesPassed < Game.Data.gates.Count ? Game.Data.gates[Game.GatesPassed] : null;
            float z = Game.Squad.LeaderZ;
            if (cache != null && (gate == null || cache.z < gate.z) && cache.z - z < 18)
                hint.text = (cache.x < 0 ? "左侧" : "右侧") + "   /   " + GameBalance.BonusNames[(int)cache.kind] +
                    "   " + Mathf.Max(0,Mathf.CeilToInt(cache.z - z)) + " 米";
            else if (match.Active) hint.text = "脉冲削弱敌人   /   寒潮追加齐射";
            else if (gate == null) hint.text = "即将抵达撤离点";
            else if (level == 1)
            {
                int left = GameBalance.Through(count,gate,true);
                int right = GameBalance.Through(count,gate,false);
                hint.text = left == right ? "两侧人数相同，自由选择" :
                    (left > right ? "向左滑动" : "向右滑动") + "   /   最多集结 " + Mathf.Max(left,right) + " 人";
            }
            else hint.text = "左  " + Gate.Label(gate.leftOp,gate.leftVal) + "       /       右  " + Gate.Label(gate.rightOp,gate.rightVal);
        }

        void Update()
        {
            if (Game == null || Game.State != GameState.Playing) return;
            bool canUse = Game.Skills.CanAssist;
            int p = Mathf.CeilToInt(Game.Skills.RocketFrac * Game.Skills.rocketCd);
            int f = Mathf.CeilToInt(Game.Skills.FreezeFrac * Game.Skills.freezeCd);
            if (p != priorPulse || f != priorFreeze)
            {
                priorPulse = p; priorFreeze = f;
                pulseLabel.text = p == 0 ? "脉冲" : "脉冲  " + p + "秒";
                freezeLabel.text = f == 0 ? "寒潮" : "寒潮  " + f + "秒";
            }
            pulse.interactable = canUse && p == 0;
            freeze.interactable = canUse && f == 0;
            pulseLabel.color = pulse.interactable ? Gold : Muted;
            freezeLabel.color = freeze.interactable ? Ice : Muted;
        }

        public void Toast(string msg)
        {
            if (!isActiveAndEnabled) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(Notify(msg));
        }

        IEnumerator Notify(string msg)
        {
            toast.transform.parent.gameObject.SetActive(true);
            toast.text = msg;
            yield return new WaitForSeconds(1.18f);
            toast.transform.parent.gameObject.SetActive(false);
            toastRoutine = null;
        }

        public void Flash(Color color)
        {
            if (Preferences.ReducedMotion || !isActiveAndEnabled) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Pulse(color));
        }

        IEnumerator Pulse(Color color)
        {
            for (float t = 0; t < .28f; t += Time.deltaTime)
            {
                flash.color = Color.Lerp(color, Color.clear, t / .28f);
                yield return null;
            }
            flash.color = Color.clear;
            flashRoutine = null;
        }
    }
}
