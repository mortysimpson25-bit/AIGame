using UnityEngine;

namespace ZombieRoad
{
    // Fixed presentation budget. Never create a new material or coroutine for each particle.
    public sealed class FX : MonoBehaviour
    {
        const int Capacity = 56;
        struct Spark
        {
            public Transform node;
            public MeshRenderer renderer;
            public Vector3 start, velocity;
            public float age, duration, size;
        }
        readonly Spark[] sparks = new Spark[Capacity];
        static FX instance;
        int next;
        TextMesh delta;
        Vector3 origin;
        float elapsed = 1;

        static FX Active
        {
            get
            {
                if (instance == null) instance = new GameObject("Dawn FX").AddComponent<FX>();
                return instance;
            }
        }

        public static void ResetAll()
        {
            if (instance == null) return;
            for (int i = 0; i < Capacity; i++)
                if (instance.sparks[i].node != null) instance.sparks[i].node.gameObject.SetActive(false);
            if (instance.delta != null) instance.delta.gameObject.SetActive(false);
            instance.elapsed = 1;
        }

        public static void Puff(Vector3 pos, Color color, float size)
        {
            if (!Preferences.ReducedMotion)
                Active.Add(pos, color, new Vector3(.31f,.9f,.04f), size * .26f, .34f);
        }

        public static void Burst(Vector3 pos, Color color, float radius)
        {
            if (Preferences.ReducedMotion) return;
            for (int i = 0; i < 16; i++)
            {
                float angle = i * (Mathf.PI / 8);
                var velocity = new Vector3(Mathf.Cos(angle), .75f + .28f * (i % 3), Mathf.Sin(angle));
                Active.Add(pos, i % 4 == 0 ? (Color)DawnUI.Paper : color,
                    velocity * radius * 2.18f, .125f + (i % 3) * .058f, .51f + (i % 4) * .062f);
            }
        }

        void Add(Vector3 pos, Color color, Vector3 velocity, float size, float duration)
        {
            ref var spark = ref sparks[next];
            next = (next + 1) % Capacity;
            var mat = GameAssets.Ink(color);
            if (spark.node == null)
            {
                var box = GameAssets.Prim(PrimitiveType.Cube, "Glint", transform, pos, Vector3.one * size, mat);
                spark.node = box.transform;
                spark.renderer = box.GetComponent<MeshRenderer>();
            }
            spark.renderer.sharedMaterial = mat;
            spark.node.position = spark.start = pos;
            spark.velocity = velocity;
            spark.age = 0;
            spark.size = size;
            spark.duration = duration;
            spark.node.localScale = Vector3.one * size;
            spark.node.gameObject.SetActive(true);
        }

        public static void FloatText(Vector3 pos, string text, Color color)
        {
            var fx = Active;
            if (fx.delta == null) fx.delta = GameAssets.WorldText(text, fx.transform, pos, 1.45f, color);
            fx.origin = pos + Vector3.up * 2.3f;
            fx.elapsed = 0;
            fx.delta.gameObject.SetActive(true);
            fx.delta.transform.position = fx.origin;
            fx.delta.text = text;
            fx.delta.color = color;
        }

        void LateUpdate()
        {
            for (int i = 0; i < Capacity; i++)
            {
                ref var s = ref sparks[i];
                if (s.node == null || !s.node.gameObject.activeSelf) continue;
                s.age += Time.deltaTime;
                float k = s.age / s.duration;
                if (k >= 1) { s.node.gameObject.SetActive(false); continue; }
                s.node.position = s.start + s.velocity * s.age + Vector3.down * (5.6f * s.age * s.age);
                s.node.localRotation = Quaternion.Euler(k * 245, i * 13, k * 304);
                s.node.localScale = new Vector3(1,1.7f,1) * ((1 - k*k) * s.size);
            }
            if (elapsed >= 1 || delta == null) return;
            elapsed += Time.deltaTime * 1.32f;
            delta.transform.position = origin + Vector3.up * (Preferences.ReducedMotion ? 0 : elapsed * 1.35f);
            var cam = Camera.main;
            if (cam != null) delta.transform.rotation = cam.transform.rotation;
            if (elapsed >= 1) delta.gameObject.SetActive(false);
        }
    }
}
