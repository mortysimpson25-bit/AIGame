using System;
using UnityEngine;
using UnityEngine.UI;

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
        int Available => (int)Math.Min(40L * data.depot, data.stock + Math.Max(0L, Now - data.collected) * data.depot / 30);
        GameObject district, overlay, homePage, managementPage;
        RectTransform safe;
        Camera cam;
        Text balance, detail, mission, stock, depotLabel, stockLabel, workshopLabel, workshopDetail;
        Button expand, collect, workshop;
        int lastStock = -1;

        void Awake()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(json)) { try { data = JsonUtility.FromJson<Save>(json); } catch (ArgumentException) {} }
            if (data == null) data = new Save { level = Mathf.Clamp(PlayerPrefs.GetInt("ZR_Level", 1), 1, 100), collected = Now };
            data.depot = Mathf.Clamp(data.depot, 1, 8);
            data.level = Mathf.Clamp(data.level, 1, 100);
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
            LastReward = Mathf.FloorToInt((data.armory ? 40 : 30) * fraction) + (won ? 35 + gm.CurrentLevel : 0);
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
            cam.orthographicSize = 13;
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
            homePage.SetActive(true);
            managementPage.SetActive(false);
            Refresh();
        }

        void Manage()
        {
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
            cam.transform.rotation = Quaternion.Euler(50,0,0);
            rig.enabled = true;
            rig.Snap();
            UIManager.I.gameObject.SetActive(true);
        }

        void BuildDistrict()
        {
            district = new GameObject("Field camp");
            district.transform.position = new Vector3(220,0,0);
            Block("Ground", Vector3.down * .45f, new Vector3(110,.8f,110), "#778774");
            Block("Foundation", Vector3.down * .13f, new Vector3(18,.24f,13), "#AAAE98");
            for(int i=-5;i<6;i+=2) Block("Road stripe",new Vector3(0,.02f,i),new Vector3(.14f,.035f,.8f),"#F2D394");
            Hut(-3,1.6f,3.7f,2.1f,2.6f); Hut(3.4f,1.8f,3.3f,1.65f,2.8f); Hut(-3.8f,-2.6f,2.6f,1.4f,2);
            for(int i=0;i<8;i++) {
                var pos=new Vector3(2.5f+(i%3)*.9f,.4f,-1.8f-(i/3)*.92f);
                Block("Supply case",pos,Vector3.one*.82f,"#B69863");
                Block("Case strap",pos,new Vector3(.12f,.83f,.84f),"#576257");
            }
            for(int i=0;i<4;i++)
                Block("Watchtower support",new Vector3(-6.1f+(i%2)*1.35f,1.8f,3.7f+(i/2)*1.35f),new Vector3(.16f,3.6f,.16f),"#47524B");
            Block("Lookout",new Vector3(-5.43f,3.25f,4.37f),new Vector3(1.9f,.8f,1.9f),"#ABB5A0");
            Block("Lookout roof",new Vector3(-5.43f,3.85f,4.37f),new Vector3(2.3f,.24f,2.3f),"#475D53");
            for(int i=0;i<12;i++) foreach(int side in new[]{-1,1})
                Block("Barrier",new Vector3(-7+i*1.3f,.4f,side*6.1f),new Vector3(1.26f,.8f,.43f),"#919482");
        }

        void Hut(float x,float z,float w,float h,float d)
        {
            Block("Barracks",new Vector3(x,h/2,z),new Vector3(w,h,d),"#869486");
            Block("Roof",new Vector3(x,h+.12f,z),new Vector3(w+.24f,.24f,d+.24f),"#52635A");
            for(int i=0;i<3;i++)
                Block("Window",new Vector3(x+(i-1)*w*.28f,h*.56f,z-d/2-.02f),new Vector3(.42f,.46f,.06f),"#E5BF7D");
        }

        void Block(string title,Vector3 position,Vector3 size,string hex)
        {
            ColorUtility.TryParseHtmlString(hex,out var color);
            GameAssets.Prim(PrimitiveType.Cube,title,district.transform,position,size,GameAssets.Mat(color));
        }

        RectTransform Panel(Transform parent, string title, float x,float y,float w,float h, Color color)
        {
            var go = new GameObject(title, typeof(RectTransform),typeof(Image));
            var rt=(RectTransform)go.transform; rt.SetParent(parent,false);
            rt.anchorMin=new Vector2(x,y);rt.anchorMax=new Vector2(x+w,y+h);rt.offsetMin=rt.offsetMax=Vector2.zero;
            go.GetComponent<Image>().color=color;return rt;
        }

        Text Words(RectTransform rt,string value,int size,TextAnchor alignment, Color color)
        {
            var child=new GameObject("Text",typeof(RectTransform),typeof(Text));
            var r=(RectTransform)child.transform;r.SetParent(rt,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=new Vector2(10,0);r.offsetMax=new Vector2(-10,0);
            var text=child.GetComponent<Text>();text.font=InterfaceFont;text.fontSize=size;text.fontStyle=FontStyle.Bold;
            text.resizeTextForBestFit=true;text.resizeTextMinSize=Mathf.Min(size,21);text.resizeTextMaxSize=size;
            text.alignment=alignment;text.color=color;text.text=value;text.raycastTarget=false;return text;
        }

        Text Line(RectTransform parent, string title,float x,float y,float w,float h,int size)
        {
            var rt=Panel(parent,title,x,y,w,h,Color.clear);return Words(rt,title,size,TextAnchor.MiddleLeft,Color.white);
        }
        Button Action(RectTransform parent, string title,float x,float y,float w,float h,UnityEngine.Events.UnityAction action,out Text label,bool primary=false)
        {
            var rt=Panel(parent,title,x,y,w,h,primary?new Color(.92f,.80f,.54f):new Color(.23f,.32f,.28f));
            var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=rt.GetComponent<Image>();b.onClick.AddListener(action);
            label=Words(rt,title,32,TextAnchor.MiddleCenter,primary?new Color(.12f,.18f,.14f):Color.white);return b;
        }

        void BuildInterface()
        {
            overlay=new GameObject("Camp interface",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30;
            var scaler=overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(750,1400);scaler.matchWidthOrHeight=.5f;
            safe=Panel(overlay.transform,"Safe area",0,0,1,1,Color.clear);
            var area=Screen.safeArea;safe.anchorMin=new Vector2(area.xMin/Screen.width,area.yMin/Screen.height);
            safe.anchorMax=new Vector2(area.xMax/Screen.width,area.yMax/Screen.height);
            var home = Panel(safe,"营地首页",0,0,1,1,Color.clear);
            homePage=home.gameObject;
            Panel(home,"Header",0,.88f,1,.12f,new Color(.075f,.13f,.12f,.92f));
            Line(home,"前线营地",.05f,.951f,.5f,.035f,24);
            Line(home,"曙光撤离",.05f,.886f,.6f,.066f,54);
            Panel(home,"Operations",0,0,1,.26f,new Color(.07f,.13f,.12f,.96f));
            mission=Line(home,"",.05f,.175f,.90f,.065f,40);
            Line(home,"左右滑动选门，集结小队击败终点首领",.05f,.12f,.90f,.05f,26);
            Action(home,"基地经营",.05f,.025f,.43f,.08f,Manage,out _);
            Action(home,"前往战场",.51f,.025f,.44f,.08f,ReturnToBattle,out _,true);

            var page=Panel(safe,"管理中心",0,0,1,1,Color.clear);
            managementPage=page.gameObject;
            Panel(page,"Management header",0,.86f,1,.14f,new Color(.075f,.13f,.12f,.96f));
            Line(page,"前线营地",.05f,.951f,.5f,.034f,24);
            Line(page,"基地经营",.05f,.865f,.57f,.086f,52);
            balance=Line(page,"",.64f,.875f,.34f,.065f,32);
            Panel(page,"Facilities",0,0,1,.53f,new Color(.07f,.13f,.12f,.97f));
            detail=Line(page,"",.05f,.448f,.90f,.065f,36);
            stock=Line(page,"",.05f,.39f,.90f,.055f,25);
            Line(page,"补给站升至二、三、四级，各增加 1% 齐射火力",.05f,.102f,.90f,.042f,23);
            collect=Action(page,"领取库存",.05f,.314f,.42f,.064f,Collect,out stockLabel);
            expand=Action(page,"扩建补给站",.51f,.314f,.44f,.064f,Expand,out depotLabel);
            Line(page,"回收工坊",.05f,.222f,.50f,.065f,36);
            workshopDetail=Line(page,"",.05f,.157f,.90f,.056f,25);
            workshop=Action(page,"建造工坊",.61f,.226f,.34f,.055f,BuildWorkshop,out workshopLabel);
            Action(page,"返回营地",.05f,.015f,.90f,.076f,Home,out _,true);
        }

        void Collect()
        {
            int n=Available;if(n==0)return;data.supplies+=n;data.stock=0;data.collected=Now;Store();Refresh();
        }
        void Expand()
        {
            int cost=data.depot*40;if(data.depot>=8||data.supplies<cost)return;
            data.stock=Available;data.collected=Now;data.supplies-=cost;data.depot++;Store();Refresh();
        }
        void BuildWorkshop()
        {
            if(data.armory || data.supplies<80) return;
            data.supplies-=80;
            data.armory=true;
            Store();
            Refresh();
        }

        void Refresh()
        {
            lastStock=Available;
            balance.text="补给  "+data.supplies;
            mission.text="撤离行动   /   第 "+GameManager.I.CurrentLevel+" 关";
            detail.text="补给站   ·   "+data.depot+" 级   ·   齐射支援 +"+FireSupport+"%";
            stock.text="库存 "+lastStock+" / "+(40*data.depot)+"     每分钟产出 "+(2*data.depot)+" 份";
            stockLabel.text="领取库存  "+lastStock;
            depotLabel.text=data.depot==8?"已满级":"扩建  ·  "+(40*data.depot)+" 补给";
            workshopLabel.text=data.armory?"已建成":"建造  ·  80 补给";
            workshopDetail.text=data.armory?"行动回收最多增加 10 份，齐射火力增加 1%。":"建成后回收最多增加 10 份，齐射火力增加 1%。";
            collect.interactable=lastStock>0;
            expand.interactable=data.depot<8 && data.supplies>=40*data.depot;
            workshop.interactable=!data.armory && data.supplies>=80;
        }
        void Update(){if(overlay!=null&&overlay.activeSelf&&Available!=lastStock) Refresh();}
    }
}
