using System.Collections.Generic;
using UnityEngine;

namespace ZombieRoad
{
    public sealed class Crate : MonoBehaviour
    {
        public static readonly List<Crate> All = new List<Crate>();
        Transform body, sign;
        Color32 tint;

        public static Crate Create(CrateInfo info, Transform parent)
        {
            var go = new GameObject("Supply_" + info.kind);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(info.x, 0, info.z);
            var box = go.AddComponent<Crate>();
            box.Build(info.kind);
            return box;
        }

        void Build(CacheKind kind)
        {
            tint = kind == CacheKind.Shield || kind == CacheKind.Beacon ? DawnUI.Ice :
                kind == CacheKind.Backup || kind == CacheKind.Salvage ? DawnUI.Mint : DawnUI.Gold;
            body = new GameObject("Case").transform;
            body.SetParent(transform, false);
            var dark = GameAssets.Ink(DawnUI.Navy);
            var mark = GameAssets.Ink(tint);
            GameAssets.Prim(PrimitiveType.Cube, "Case", body, Vector3.zero, new Vector3(1.53f, 1.12f, 1.17f), dark);
            for (int i = -1; i <= 1; i += 2)
                GameAssets.Prim(PrimitiveType.Cube, "Strap", body, Vector3.right * (i * .51f), new Vector3(.15f,1.18f,1.23f),mark);
            GameAssets.Prim(PrimitiveType.Cube, "Seal", body, new Vector3(0,.06f,-.62f), new Vector3(.51f,.2f,.09f),mark);
            GameAssets.Prim(PrimitiveType.Cube, "Seal", body, new Vector3(0,.06f,-.63f), new Vector3(.2f,.51f,.09f),mark);
            sign = new GameObject("Label").transform;
            sign.SetParent(transform, false);
            sign.localPosition = new Vector3(0, 2.64f, 0);
            GameAssets.Prim(PrimitiveType.Cube, "Back", sign, Vector3.zero, new Vector3(3.8f,1.03f,.08f),dark);
            GameAssets.WorldText(GameBalance.BonusNames[(int)kind], sign, new Vector3(0,0,-.1f), .72f, tint);
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void LateUpdate()
        {
            float phase = Preferences.ReducedMotion ? 0 : Mathf.Sin(Time.time * 3.35f);
            body.localPosition = Vector3.up * (1.04f + phase * .13f);
            body.localRotation = Quaternion.Euler(0,phase * 11,0);
            var cam = Camera.main;
            if (cam != null) sign.rotation = cam.transform.rotation;
        }

        public void Resolve(bool taken)
        {
            if (taken) FX.Burst(transform.position + Vector3.up, tint, 1.9f);
            gameObject.SetActive(false);
        }
    }
}
