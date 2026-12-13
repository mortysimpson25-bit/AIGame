using UnityEngine;

namespace ZombieRoad
{
    public sealed class Gate : MonoBehaviour
    {
        public GateInfo info;
        public bool applied;
        readonly Transform[] leaves = new Transform[2];
        float age;
        int selected;

        public static Gate Create(GateInfo info, Transform parent)
        {
            var go = new GameObject("Gate_" + info.z.ToString("F0"));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 0, info.z);
            var gate = go.AddComponent<Gate>();
            gate.info = info;
            gate.BuildPanel(0, info.leftOp, info.leftVal);
            gate.BuildPanel(1, info.rightOp, info.rightVal);
            for (int i = -1; i <= 1; i++)
                GameAssets.Prim(PrimitiveType.Cube, "Post", go.transform, new Vector3(i * 4, 1.25f, .11f),
                    new Vector3(.15f, 2.5f, .18f), GameAssets.Ink(DawnUI.Navy));
            return gate;
        }

        void BuildPanel(int index, GateOp op, float value)
        {
            var leaf = leaves[index] = new GameObject("Lane").transform;
            leaf.SetParent(transform, false);
            leaf.localPosition = new Vector3(index == 0 ? -2 : 2, 1.63f, 0);
            leaf.localRotation = Quaternion.Euler(31, 0, 0);
            var accent = op == GateOp.Multiply ? DawnUI.Gold : op == GateOp.Add ? DawnUI.Mint : DawnUI.Coral;
            GameAssets.Prim(PrimitiveType.Cube, "Plate", leaf, Vector3.zero,
                new Vector3(3.67f, 1.83f, .11f), GameAssets.Ink(DawnUI.Navy));
            GameAssets.Prim(PrimitiveType.Cube, "Stripe", leaf, new Vector3(0,.85f,-.07f),
                new Vector3(3.67f, .12f, .08f), GameAssets.Ink(accent));
            GameAssets.WorldText(Label(op, value), leaf, new Vector3(0,0,-.12f),
                op == GateOp.Subtract ? .99f : 1.28f, accent);
        }

        public void Pass(bool left)
        {
            applied = true;
            selected = left ? 0 : 1;
            age = 0;
            if (Preferences.ReducedMotion) gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!applied) return;
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / .26f);
            for (int i = 0; i < 2; i++)
            {
                float sign = i == 0 ? -1 : 1;
                leaves[i].localPosition = new Vector3(sign * (2 + t * 1.1f), 1.63f + (selected == i ? t : -t), 0);
                leaves[i].localScale = Vector3.one * (1 - t * t);
            }
            if (t >= 1) gameObject.SetActive(false);
        }

        public static string Label(GateOp op, float val)
        {
            if (op == GateOp.Multiply) return "×" + Mathf.RoundToInt(val);
            if (op == GateOp.Add) return "+" + Mathf.RoundToInt(val);
            if (op == GateOp.Minus) return "−" + Mathf.RoundToInt(val);
            if (op == GateOp.Divide) return "÷" + Mathf.RoundToInt(val);
            return "−" + Mathf.RoundToInt(val) + "%";
        }
    }
}
