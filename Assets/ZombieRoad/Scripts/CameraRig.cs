using UnityEngine;

namespace ZombieRoad
{
    public class CameraRig : MonoBehaviour
    {
        public Transform target;
        Camera view;
        static CameraRig instance;
        float shakeLeft;
        float shakeAmp;

        public static void Shake(float amplitude, float duration)
        {
            if (instance == null || Preferences.ReducedMotion) return;
            instance.shakeAmp = amplitude;
            instance.shakeLeft = duration;
        }

        public static CameraRig Setup(Transform target)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            var rig = cam.GetComponent<CameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<CameraRig>();
            instance = rig;
            rig.target = target;
            rig.view = cam;
            rig.Frame();
            cam.backgroundColor = new Color(0.65f, 0.75f, 0.85f);
            SetupSky(cam);
            rig.Snap();
            return rig;
        }

        // Đội càng dài camera càng lùi và nâng cao để thấy hết đoàn quân
        Vector3 DynamicOffset()
        {
            float extra = 0f;
            var gm = GameManager.I;
            if (gm != null && gm.Squad != null)
                extra = gm.Squad.ZoomExtra;
            return new Vector3(0, CampaignFraming.Height + extra * .9f,
                -CampaignFraming.Trail(Preferences.ReducedMotion) - extra * .7f);
        }

        void Frame()
        {
            var game = GameManager.I;
            if (view == null || game == null || game.Data == null) return;
            float remaining = game.Data.length - target.position.z;
            bool reduced = Preferences.ReducedMotion;
            float field = CampaignFraming.Field(view.aspect, remaining, reduced);
            if (!Mathf.Approximately(field, view.fieldOfView)) view.fieldOfView = field;
            transform.rotation = Quaternion.Euler(CampaignFraming.Pitch(remaining, reduced), 0, 0);
        }

        // Nền trời: quad lớn gắn vào camera ở khoảng cách xa
        static void SetupSky(Camera cam)
        {
            if (cam.transform.Find("SkyQuad") != null) return;
            var skyTex = Resources.Load<Texture2D>("UI/sky_gradient");
            if (skyTex == null) return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "SkyQuad";
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(cam.transform, false);
            const float dist = 380f;
            quad.transform.localPosition = new Vector3(0f, 0f, dist);
            quad.transform.localRotation = Quaternion.identity;
            float h = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.3f;
            quad.transform.localScale = new Vector3(h * Mathf.Max(cam.aspect, 0.6f), h, 1f);
            var mat = GameAssets.Mat(Color.white, true);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", skyTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", skyTex);
            quad.GetComponent<Renderer>().sharedMaterial = mat;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, dist + 60f);
        }

        public void Snap()
        {
            if (target == null) return;
            Vector3 t = target.position;
            t.x *= .2f;
            Frame();
            shakeLeft = 0;
            transform.position = t + DynamicOffset();
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 t = target.position;
            t.x *= .2f;
            Vector3 want = t + DynamicOffset();
            if (Time.timeScale == 0) return;
            Frame();
            Vector3 pos = Vector3.Lerp(transform.position, want, 1 - Mathf.Exp(-6f * Time.deltaTime));
            if (shakeLeft > 0f && !Preferences.ReducedMotion)
            {
                shakeLeft -= Time.deltaTime;
                pos += Random.insideUnitSphere * shakeAmp * Mathf.Clamp01(shakeLeft * 3f);
            }
            transform.position = pos;
        }
    }
}
