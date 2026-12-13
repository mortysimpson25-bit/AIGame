using System;
using UnityEngine;
using UnityEngine.UI;
using static ZombieRoad.DawnUI;

namespace ZombieRoad
{
    // Combat support is derived from saved buildings on each volley.
    public class FieldCamp : MonoBehaviour
    {
        [Serializable]
        class Save
        {
            public int level = 1, supplies, depot = 1, stock;
            public long collected;
            public bool armory; // Existing workshops keep their purchase across the update.
        }

        #if DAWN_DEVICE_VERIFICATION
        static string Key => DevicePlaythrough.Enabled ? "Dawn.Verify.Camp" : "Dawn.FieldCamp.v1";
#else
        const string Key = "Dawn.FieldCamp.v1";
#endif
        Save data;
        public int FireSupport => Mathf.Min(3, data.depot - 1) + (data.armory ? 1 : 0);
        public int ImportedLevel => data.level;
        public int LastReward { get; private set; }
        static Font font;
        public static Font InterfaceFont => font != null ? font : (font =
            Resources.Load<Font>("DawnInterface") ?? GameAssets.UIFont());
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int Available => CampMath.Available(data.stock, data.depot, data.collected, Now);
        GameObject district, overlay, homePage, managementPage;
        RectTransform safe, chapters;
        Text actionTitle, nextStage, chapterName, subtotal;
        Button map, prev, following;
        readonly Button[] missions = new Button[10];
        readonly Text[] missionLabels = new Text[10];
        int chapter;
        Transform beacon;
        static GameManager Game => GameManager.I;
        Camera cam;
        Text balance, detail, mission, stock, depotLabel, stockLabel, workshopLabel, workshopDetail;
        Button expand, collect, workshop;
        int lastStock = -1;

        void Awake()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(json)) { try { data = JsonUtility.FromJson<Save>(json); } catch (ArgumentException) {} }
            if (data == null)
            {
                int initial = PlayerPrefs.GetInt("ZR_Level", 1);
#if DAWN_DEVICE_VERIFICATION
                if (DevicePlaythrough.Enabled) initial = 1;
#endif
                data = new Save { level = Mathf.Clamp(initial, 1, 100), collected = Now };
            }
            data.supplies = Mathf.Clamp(data.supplies, 0, CampMath.Limit);
            if (data.collected <= 0 || data.collected > Now) data.collected = Now;
            data.depot = Mathf.Clamp(data.depot, 1, 8);
            data.level = Mathf.Clamp(data.level, 1, 100);
            data.stock = Mathf.Clamp(data.stock,0,40 * data.depot);
            Store();
        }

        void Store()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public void Settle(bool won)
        {
            var gm = GameManager.I;
            float fraction = Mathf.Clamp01(gm.Squad.LeaderZ / gm.Data.length);
            int reward = CampMath.Reward(fraction, data.armory, gm.CurrentLevel, won, gm.Kit);
            LastReward = Mathf.Min(reward, CampMath.Limit - data.supplies);
            data.supplies += LastReward;
            Store();
        }

        public void Open()
        {
            if (district == null) BuildDistrict();
            if (overlay == null) BuildInterface();
            cam = Camera.main;
            cam.GetComponent<CameraRig>().enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = 14;
            DawnAudio.Theme(Score.HarbourLight);
            cam.transform.position = district.transform.position + new Vector3(14,19,-20);
            cam.transform.LookAt(district.transform.position + new Vector3(0,-.7f,0));
            district.SetActive(true);
            UIManager.I.gameObject.SetActive(false);
            overlay.SetActive(true);
            Home();
        }

        public void OpenManagement()
        {
            Open();
            Manage();
        }

        void Home()
        {
            chapters.gameObject.SetActive(false);
            homePage.SetActive(true);
            managementPage.SetActive(false);
            Refresh();
        }

        void Manage()
        {
            chapters.gameObject.SetActive(false);
            homePage.SetActive(false);
            managementPage.SetActive(true);
            Refresh();
        }

        void ReturnToBattle()
        {
            overlay.SetActive(false);
            district.SetActive(false);
            cam.orthographic = false;
            var rig = cam.GetComponent<CameraRig>();
            cam.transform.rotation = Quaternion.Euler(44,0,0);
            rig.enabled = true;
            rig.Snap();
            UIManager.I.gameObject.SetActive(true);
        }

        void BuildDistrict()
        {
            district = new GameObject("Field camp");
            district.transform.position = new Vector3(220,0,0);
            Block("Harbour", Vector3.down * .45f, new Vector3(110,.8f,110), "#185566");
            for (int i = 0; i < 40; i++)
                Block("Wake",new Vector3((i%2==0 ? 1 : -1)*(10 + i%6),0,-21+i*1.16f),
                    new Vector3(1.1f+i%3,.032f,.09f),"#4C99A3");
            Block("Foundation", Vector3.down * .13f, new Vector3(18,.24f,13), "#566D77");
            for(int i=-5;i<6;i+=2) Block("Road stripe",new Vector3(0,.02f,i),new Vector3(.14f,.035f,.8f),"#F2D394");
            Hut(-3,1.6f,3.7f,2.1f,2.6f); Hut(3.4f,1.8f,3.3f,1.65f,2.8f); Hut(-3.8f,-2.6f,2.6f,1.4f,2);
            for(int i=0;i<8;i++) {
                var pos=new Vector3(2.5f+(i%3)*.9f,.4f,-1.8f-(i/3)*.92f);
                Block("Supply case",pos,Vector3.one*.82f,"#B69863");
                Block("Case strap",pos,new Vector3(.12f,.83f,.84f),"#576257");
            }
            for(int i=0;i<4;i++)
                Block("Watchtower support",new Vector3(-6.1f+(i%2)*1.35f,1.8f,3.7f+(i/2)*1.35f),new Vector3(.16f,3.6f,.16f),"#243F4F");
            Block("Lookout",new Vector3(-5.43f,3.25f,4.37f),new Vector3(1.9f,.8f,1.9f),"#D7E3DA");
            Block("Lookout roof",new Vector3(-5.43f,3.85f,4.37f),new Vector3(2.3f,.24f,2.3f),"#9C4D27");
            beacon = GameAssets.Prim(PrimitiveType.Cube, "Signal", district.transform,
                new Vector3(-5.43f,4.24f,4.37f),new Vector3(.4f,.63f,.4f),GameAssets.Ink(Gold)).transform;
            for(int i=0;i<12;i++) foreach(int side in new[]{-1,1})
                Block("Barrier",new Vector3(-7+i*1.3f,.4f,side*6.1f),new Vector3(1.26f,.8f,.43f),"#829AA5");
        }

        void Hut(float x,float z,float w,float h,float d)
        {
            Block("Barracks",new Vector3(x,h/2,z),new Vector3(w,h,d),"#C4D6CF");
            Block("Roof",new Vector3(x,h+.12f,z),new Vector3(w+.24f,.24f,d+.24f),"#285469");
            for(int i=0;i<3;i++)
                Block("Window",new Vector3(x+(i-1)*w*.28f,h*.56f,z-d/2-.02f),new Vector3(.42f,.46f,.06f),"#E5BF7D");
        }

        void Block(string title,Vector3 position,Vector3 size,string hex)
        {
            ColorUtility.TryParseHtmlString(hex,out var color);
            GameAssets.Prim(PrimitiveType.Cube,title,district.transform,position,size,GameAssets.Ink(color));
        }

        void BuildInterface()
        {
            safe = Surface(null, 30, "Camp interface");
            overlay = safe.parent.gameObject;
            var home = Rect(safe,"营地首页",0,0,1,1);
            homePage = home.gameObject;
            Fill(home,"Background",-2,-1,5,3,Navy,true);
            var identity = Resources.Load<DawnIdentity>("DawnIdentity");
            if (identity != null && identity.portrait != null)
                Rect(home,"Lookout",0,.375f,1,.625f).gameObject.AddComponent<CoverArt>().Apply(identity.portrait);
            Rect(home,"Twilight",0,.374f,1,.31f).gameObject.AddComponent<Horizon>().raycastTarget = false;
            var pennant = Fill(home,"Pennant",.051f,.916f,.33f,.056f,Navy);
            Mark(pennant.transform,.07f,.33f,Gold);
            Label(pennant.transform,"潮 汐 线",.15f,.02f,.80f,.96f,26,Gold,TextAnchor.MiddleCenter,true);
            Label(home,"曙光撤离",.047f,.388f,.9f,.112f,84,Paper,TextAnchor.MiddleLeft,true);
            Fill(home,"Rule",.055f,.371f,.89f,.004f,Gold);
            mission = Label(home,"",.055f,.297f,.89f,.069f,39,Paper,TextAnchor.MiddleLeft,true);
            nextStage = Label(home,"",.055f,.246f,.89f,.048f,25,Muted);
            Action(home,"基地经营","基地经营",.055f,.132f,.278f,.092f,Manage,out _,false,27);
            map = Action(home,"任务地图","地图",.346f,.132f,.172f,.092f,ShowMap,out _,false,27);
            Action(home,"前往战场","前往战场",.531f,.132f,.414f,.092f,ReturnToBattle,out actionTitle,true,34);
            DrawSettings(home,.028f,.074f);

            var page = Rect(safe,"管理中心",0,0,1,1);
            managementPage = page.gameObject;
            Fill(page,"Header",0,.863f,1,.137f,Glass);
            Mark(page,.056f,.949f,Gold);
            Label(page,"前 线 营 地",.120f,.94f,.64f,.043f,23,Gold);
            Label(page,"基地经营",.05f,.87f,.53f,.072f,46,Paper,TextAnchor.MiddleLeft,true);
            balance = Label(page,"",.56f,.87f,.385f,.072f,30,Mint,TextAnchor.MiddleRight);
            Fill(page,"Facilities",0,0,1,.549f,Glass);
            detail = Label(page,"",.055f,.47f,.89f,.065f,34,Paper,TextAnchor.MiddleLeft,true);
            stock = Label(page,"",.055f,.412f,.89f,.052f,24,Muted);
            collect = Action(page,"领取库存","领取库存",.055f,.326f,.425f,.072f,Collect,out stockLabel,false,26);
            expand = Action(page,"扩建补给站","扩建补给站",.493f,.326f,.452f,.072f,Expand,out depotLabel,true,26);
            Label(page,"回收工坊",.055f,.231f,.44f,.071f,34,Paper,TextAnchor.MiddleLeft,true);
            workshop = Action(page,"建造工坊","建造工坊",.493f,.231f,.452f,.072f,BuildWorkshop,out workshopLabel,false,26);
            workshopDetail = Label(page,"",.055f,.173f,.89f,.049f,24,Muted);
            Label(page,"补给站升至二、三、四级，各增加 1% 齐射火力。",.055f,.115f,.89f,.05f,23,Muted);
            Action(page,"返回营地","返回营地",.055f,.019f,.89f,.081f,Home,out _,true);

            chapters = Rect(safe,"路线图",0,0,1,1);
            Fill(chapters,"Background",-2,-1,5,3,Navy,true);
            Mark(chapters,.056f,.941f,Gold);
            Label(chapters,"潮 汐 线   /   任 务 地 图",.125f,.925f,.82f,.056f,25,Gold);
            chapterName = Label(chapters,"",.055f,.827f,.89f,.093f,46,Paper,TextAnchor.MiddleLeft,true);
            subtotal = Label(chapters,"",.055f,.754f,.89f,.066f,25,Muted);
            for (int i = 0; i < missions.Length; i++)
            {
                int index = i;
                missions[i] = Action(chapters,"任务 " + i,"",.055f + .455f * (i % 2),.646f - .099f * (i / 2),
                    .436f,.084f,() => Choose(index),out missionLabels[i],false,28);
            }
            prev = Action(chapters,"上一章","上一章",.055f,.128f,.434f,.084f,() => ChangePage(-1),out _,false,27);
            following = Action(chapters,"下一章","下一章",.51f,.128f,.435f,.084f,() => ChangePage(1),out _,false,27);
            Action(chapters,"回到首页","返回营地",.055f,.022f,.89f,.081f,Home,out _,true);
        }

        void ShowMap()
        {
            if (Game.State != GameState.Ready) return;
            homePage.SetActive(false);
            chapters.gameObject.SetActive(true);
            chapter = Game.Data.Chapter;
            ChangePage(0);
        }

        void ChangePage(int delta)
        {
            chapter = Mathf.Clamp(chapter + delta, 0, GameBalance.Districts.Length - 1);
            chapterName.text = "第 " + (chapter + 1) + " 章   /   " + GameBalance.Districts[chapter];
            int stars = 0;
            for (int i = 0; i < missions.Length; i++)
            {
                int level = chapter * 10 + i + 1;
                int best = Game.StarsFor(level);
                stars += best;
                bool unlocked = level <= Game.Furthest;
                bool current = level == Game.CurrentLevel;
                missions[i].interactable = unlocked;
                missions[i].image.color = current ? Gold : Steel;
                missionLabels[i].text = level.ToString("00") + "    /    " + (unlocked ? best + " 星" : "未解锁");
                missionLabels[i].color = current ? Navy : unlocked ? Paper : Muted;
            }
            prev.interactable = chapter > 0;
            following.interactable = chapter < GameBalance.Districts.Length - 1;
            subtotal.text = "本章  " + stars + " / 30 星      可重玩已解锁的关卡";
        }

        void Choose(int index)
        {
            Game.SelectStage(chapter * 10 + index + 1);
            ReturnToBattle();
        }

        void Collect()
        {
            int n=Mathf.Min(Available,CampMath.Limit-data.supplies);
            if(n<=0) return;
            data.stock=Available-n;
            data.supplies+=n;
            data.collected=Now;
            DawnAudio.Play(Cue.Discover);
            Store();Refresh();
        }
        void Expand()
        {
            int cost=data.depot*40;if(data.depot>=8||data.supplies<cost)return;
            data.stock=Available;data.collected=Now;data.supplies-=cost;data.depot++;
            DawnAudio.Play(Cue.Repair);Store();Refresh();
        }
        void BuildWorkshop()
        {
            if(data.armory || data.supplies<80) return;
            data.supplies-=80;
            data.armory=true;
            DawnAudio.Play(Cue.Repair);
            Store();
            Refresh();
        }

        void Refresh()
        {
            lastStock=Available;
            balance.text="补给  "+data.supplies;
            mission.text = Game.CurrentLevel.ToString("00") + "   /   " + GameBalance.Districts[Game.Data.Chapter];
            nextStage.text = Game.State == GameState.Ready
                ? "第 " + (Game.Data.Chapter + 1) + " 章    ·    已抵达第 " + Game.Furthest + " 关    ·    补给 " + data.supplies
                : "本次行动已结束    ·    补给 " + data.supplies;
            actionTitle.text = Game.State == GameState.Ready ? "前往战场" : "查看战报";
            map.interactable = Game.State == GameState.Ready;
            detail.text="补给站   ·   "+data.depot+" 级   ·   齐射支援 +"+FireSupport+"%";
            stock.text="库存 "+lastStock+" / "+(40*data.depot)+"     每分钟产出 "+(2*data.depot)+" 份";
            stockLabel.text="领取库存  "+lastStock;
            depotLabel.text=data.depot==8?"已满级":"扩建  ·  "+(40*data.depot)+" 补给";
            workshopLabel.text=data.armory?"已建成":"建造  ·  80 补给";
            workshopDetail.text=data.armory?"行动回收最多增加 10 份，齐射火力增加 1%。":"建成后回收最多增加 10 份，齐射火力增加 1%。";
            collect.interactable=lastStock>0 && data.supplies<CampMath.Limit;
            expand.interactable=data.depot<8 && data.supplies>=40*data.depot;
            workshop.interactable=!data.armory && data.supplies>=80;
        }
        void Update()
        {
            if (overlay == null || !overlay.activeSelf) return;
            if (Available != lastStock) Refresh();
            if (managementPage.activeSelf && !Preferences.ReducedMotion)
            {
                float phase = Time.unscaledTime * .46f;
                beacon.localScale = new Vector3(.4f,.63f + Mathf.Sin(phase * 5) * .14f,.4f);
                cam.transform.position = district.transform.position + new Vector3(14 + Mathf.Sin(phase) * 1.3f, 19, -20);
                cam.transform.LookAt(district.transform.position + new Vector3(0,-5.8f,0));
            }
            else if (managementPage.activeSelf)
                cam.transform.LookAt(district.transform.position + new Vector3(0,-5.8f,0));
        }
    }
}
