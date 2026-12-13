using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ZombieRoad
{
    // Coordinates are normalised to the safe portrait column. Only real controls participate in
    // raycasts, so decorative HUD layers never swallow a swipe.
    public sealed class DawnUI : MonoBehaviour
    {
        public static readonly Color32 Navy  = new Color32(  9, 28, 39,255);
        public static readonly Color32 Steel = new Color32( 29, 63, 76,255);
        public static readonly Color32 Gold  = new Color32(255,186, 67,255);
        public static readonly Color32 Mint  = new Color32(109,240,204,255);
        public static readonly Color32 Ice   = new Color32(138,215,249,255);
        public static readonly Color32 Coral = new Color32(255,120, 86,255);
        public static readonly Color32 Paper = new Color32(255,249,229,255);
        public static readonly Color32 Muted = new Color32(175,202,210,255);
        public static readonly Color32 Glass = new Color32(  9, 28, 39,235);
        public static readonly Color32 Shade = new Color32(  2, 10, 19,151);

        RectTransform safe;
        Rect last;
        int width, height;

        public static RectTransform Surface(Transform owner, int sorting, string title)
        {
            var go = new GameObject(title, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (owner != null) go.transform.SetParent(owner, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sorting;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(780, 1500);
            scaler.matchWidthOrHeight = .52f;
            var layout = go.AddComponent<DawnUI>();
            layout.safe = Rect(go.transform, "Safe Area", 0, 0, 1, 1);
            layout.Refresh();
            return layout.safe;
        }

        void LateUpdate()
        {
            if (last != Screen.safeArea || width != Screen.width || height != Screen.height) Refresh();
        }

        void Refresh()
        {
            width = Mathf.Max(Screen.width, 1);
            height = Mathf.Max(Screen.height, 1);
            last = Screen.safeArea;
            var a = last.width > 0 && last.height > 0 ? last : new UnityEngine.Rect(0,0,width,height);
            float inset = Mathf.Max(0, a.width - a.height * .79f) * .5f;
            safe.anchorMin = new Vector2((a.xMin + inset) / width, a.yMin / height);
            safe.anchorMax = new Vector2((a.xMax - inset) / width, a.yMax / height);
        }

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = new Vector2(x, y);
            r.anchorMax = new Vector2(x + w, y + h);
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        public static Image Fill(Transform parent, string name, float x,float y,float w,float h, Color tint, bool blocks = false)
        {
            var image = Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
            image.color = tint;
            image.raycastTarget = blocks;
            return image;
        }

        public static Text Label(Transform parent, string value, float x,float y,float w,float h, int size, Color tint,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var text = Rect(parent,"Label",x,y,w,h).gameObject.AddComponent<Text>();
            text.font = FieldCamp.InterfaceFont;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(18, size);
            text.resizeTextMaxSize = size;
            text.alignment = align;
            text.color = tint;
            text.text = value;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        public static Button Action(Transform parent, string name, string caption, float x,float y,float w,float h,
            UnityAction run, out Text label, bool primary = false, int size = 31)
        {
            var image = Fill(parent,name,x,y,w,h,primary ? Gold : Steel,true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(.97f, .99f, 1);
            colors.pressedColor = new Color(.68f,.80f,.85f);
            colors.disabledColor = new Color(.68f,.74f,.77f, .68f);
            colors.fadeDuration = .075f;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { DawnAudio.Play(Cue.Tap, .45f); run(); });
            label = Label(image.transform, caption, .036f, .04f, .928f, .92f, size,
                primary ? Navy : Paper, TextAnchor.MiddleCenter, true);
            image.gameObject.AddComponent<PressMotion>();
            return button;
        }

        public static void Meter(Image image, float fraction)
        {
            var end = image.rectTransform.anchorMax;
            end.x = Mathf.Clamp01(fraction);
            image.rectTransform.anchorMax = end;
        }

        public static void DrawSettings(RectTransform parent, float top, float height)
        {
            string[] names = { "音乐", "音效", "减弱动效" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var button = Action(parent, names[i], "", .055f + i * .301f, top, .287f, height,
                    () => Preferences.Switch(index), out var text, false, 25);
                var reader = button.gameObject.AddComponent<SettingLabel>();
                reader.Bind(text, index, names[i]);
            }
        }

        public static void Mark(Transform parent, float x, float y, Color color)
        {
            for (int i = 0; i < 3; i++)
            {
                var stripe = Fill(parent,"Signal",x + i * .016f,y,.009f,.021f,color);
                stripe.transform.localRotation = Quaternion.Euler(0,0,-17);
            }
        }
    }

    sealed class SettingLabel : MonoBehaviour
    {
        int index;
        string title;
        Text label;
        bool known, previous;
        public void Bind(Text target, int i, string name) { label = target; index = i; title = name; Refresh(); }
        void OnEnable() { known = false; if (label != null) Refresh(); }
        void Update() { Refresh(); }
        void Refresh()
        {
            bool active = index == 0 ? Preferences.Music : index == 1 ? Preferences.Effects : Preferences.ReducedMotion;
            if (known && previous == active) return;
            known = true; previous = active;
            label.text = title + (active ? "  开" : "  关");
            label.color = active ? DawnUI.Mint : DawnUI.Paper;
        }
    }

    sealed class PressMotion : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler,
        UnityEngine.EventSystems.IPointerUpHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData data)
        {
            if (!Preferences.ReducedMotion && GetComponent<Button>().interactable)
                transform.localScale = Vector3.one * .963f;
        }

        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData data) { transform.localScale = Vector3.one; }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData data) { transform.localScale = Vector3.one; }
        void OnDisable() { transform.localScale = Vector3.one; }
    }

    // A vertical, one-quad gradient keeps titles over the portrait legible without a second texture.
    sealed class Horizon : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            var r = rectTransform.rect;
            vh.Clear();
            var ink = DawnUI.Navy;
            vh.AddVert(new Vector3(r.xMin, r.yMin), ink, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMin), ink, Vector2.right);
            ink.a = 0;
            vh.AddVert(new Vector3(r.xMax, r.yMax), ink, Vector2.one);
            vh.AddVert(new Vector3(r.xMin, r.yMax), ink, Vector2.up);
            vh.AddTriangle(0,1,2);
            vh.AddTriangle(2,3,0);
        }
    }

    sealed class CoverArt : MonoBehaviour
    {
        RawImage portrait;
        float ratio = -1;
        public void Apply(Texture2D texture)
        {
            portrait = gameObject.AddComponent<RawImage>();
            portrait.raycastTarget = false;
            portrait.texture = texture;
        }

        void LateUpdate()
        {
            if (portrait == null) return;
            var r = portrait.rectTransform.rect;
            float aspect = r.width / Mathf.Max(1,r.height);
            if (Mathf.Abs(aspect - ratio) < .001f) return;
            ratio = aspect;
            float u = Mathf.Clamp01(aspect), v = Mathf.Clamp01(1 / Mathf.Max(.001f, aspect));
            portrait.uvRect = new Rect((1-u)*.6f, (1-v)*.72f, u, v);
        }
    }
}
