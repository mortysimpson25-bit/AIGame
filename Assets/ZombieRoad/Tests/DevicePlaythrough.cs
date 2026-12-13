#if DAWN_DEVICE_VERIFICATION
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieRoad
{
    // Only the verification build can drive the UI and use isolated progress keys.
    public class DevicePlaythrough : MonoBehaviour
    {
        public static bool Enabled => Environment.GetEnvironmentVariable("DAWN_PLAYTHROUGH") == "1";
        static bool TakeBest => Environment.GetEnvironmentVariable("DAWN_TEST_ROUTE") != "weak";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetVerificationData()
        {
            if (!Enabled) return;
            PlayerPrefs.DeleteKey("Dawn.Verify.Camp");
            PlayerPrefs.SetInt("Dawn.Verify.Level", 1);
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if (Enabled) new GameObject("Device verification").AddComponent<DevicePlaythrough>();
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(2);
            var gm = GameManager.I;
            Check(gm.CurrentLevel==1 && gm.Squad.Count==1 && gm.Squad.tierIndex==0, "opening: level=1 soldiers=1 pistol");
            ScreenCapture.CaptureScreenshot("home.png");
            yield return new WaitForSeconds(.4f);
            Click("基地经营");
            Check(GameObject.Find("管理中心")!=null && GameObject.Find("领取库存")!=null,"management page");
            ScreenCapture.CaptureScreenshot("management.png");
            yield return new WaitForSeconds(.4f);
            Click("返回营地");
            Click("前往战场");
            Check(gm.State==GameState.Ready && gm.Squad.Count==1 && gm.Squad.tierIndex==0,"ready after base visit");
            var data=gm.Data;
            Check(data.gates.Count==3 && data.gates[0].z==12,"first mission layout");
            Click("StartPanel");
            foreach (var gate in data.gates)
            {
                if (gm.State != GameState.Playing) break;
                int before = gm.Squad.Count;
                int left = GameBalance.Through(before, gate, true);
                int right = GameBalance.Through(before, gate, false);
                bool goLeft = TakeBest ? left > right : left < right;
                Drag((goLeft ? -1f : 1f) * Screen.safeArea.width * .4f);
                while (gm.Squad.LeaderZ < gate.z + .4f && gm.State == GameState.Playing) yield return null;
                if (gm.State == GameState.Playing)
                    Check(gm.Squad.Count == (goLeft ? left : right), "gate at " + gate.z);
                while (gm.Squad.LeaderZ < gate.z + 30 && gm.State == GameState.Playing) yield return null;
            }
            float deadline=Time.realtimeSinceStartup+100;
            while(gm.State==GameState.Playing && Time.realtimeSinceStartup<deadline) yield return null;
            bool won=gm.State==GameState.Won;
            Check(gm.State == (TakeBest ? GameState.Won : GameState.Lost),"settled="+gm.State);
            Check(PlayerPrefs.GetInt("Dawn.Verify.Level")==1,"progress not advanced before result confirmed");
            ScreenCapture.CaptureScreenshot("settlement.png");
            yield return new WaitForSeconds(.4f);
            Click("基地经营");
            Check(GameObject.Find("管理中心")!=null, "management accessible from result");
            if(won && GameObject.Find("扩建补给站").GetComponent<Button>().interactable) {
                Click("扩建补给站");
                Check(PlayerPrefs.GetString("Dawn.Verify.Camp").Contains("\"depot\":2"),"upgraded depot saved");
            }
            Click("返回营地");
            Click("前往战场");
            Click(won?"WinPanel":"LosePanel");
            Check(gm.State==GameState.Ready && gm.CurrentLevel==(won?2:1) && gm.Squad.Count==1 && gm.Squad.tierIndex==0,"next ready level="+gm.CurrentLevel+" count="+gm.Squad.Count+" tier="+gm.Squad.tierIndex);
            Check(PlayerPrefs.GetInt("Dawn.Verify.Level")==gm.CurrentLevel,"saved campaign matches current level");
            Debug.Log("DAWN_TEST COMPLETE best route="+TakeBest);
        }
        static void Check(bool ok,string label)
        {
            if(!ok) throw new InvalidOperationException("DAWN_TEST FAILED "+label);
            Debug.Log("DAWN_TEST OK "+label);
        }
        static void Drag(float dx)
        {
            var area=FindFirstObjectByType<SteerArea>();
            ExecuteEvents.Execute(area.gameObject,new PointerEventData(EventSystem.current){delta=new Vector2(dx,0)},ExecuteEvents.dragHandler);
        }
        static void Click(string name)
        {
            var go=GameObject.Find(name);
            if(go==null || !go.TryGetComponent<Button>(out var button) || !button.IsInteractable()) throw new InvalidOperationException("DAWN_TEST button unavailable "+name);
            ExecuteEvents.Execute(go,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);
        }
    }
}
#endif
