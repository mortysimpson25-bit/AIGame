using System.Collections.Generic;
using UnityEngine;

namespace ZombieRoad
{
    // Paint over the scene's road, not its source materials. Each colour is a single batched mesh.
    public sealed class Shoreline : MonoBehaviour
    {
        readonly Dictionary<Color32, List<CombineInstance>> batches = new Dictionary<Color32, List<CombineInstance>>();
        readonly List<Mesh> built = new List<Mesh>();
        Mesh unit;
        Transform lightSweep;
        static readonly Color32[] Water = {
            new Color32(27,93,110,255), new Color32(55,103,119,255), new Color32(61,86,109,255),
            new Color32(65,115,120,255), new Color32(67,96,115,255), new Color32(43,68,94,255),
            new Color32(17,74,88,255), new Color32(36,92,104,255), new Color32(46,95,124,255),
            new Color32(60,75,102,255)
        };

        public static void Dress(Transform parent, LevelData data)
        {
            var scene = new GameObject("Tide line");
            scene.transform.SetParent(parent, false);
            scene.AddComponent<Shoreline>().Create(data);
        }

        void Box(Color32 ink, float x, float y, float z, float w, float h, float d, float yaw = 0)
        {
            if (!batches.TryGetValue(ink, out var list))
                batches[ink] = list = new List<CombineInstance>();
            list.Add(new CombineInstance {
                mesh = unit, transform = Matrix4x4.TRS(new Vector3(x,y,z), Quaternion.Euler(0,yaw,0), new Vector3(w,h,d))
            });
        }

        void Create(LevelData data)
        {
            // Built-in meshes can be non-readable in a stripped player; use our own unit box.
            unit = new Mesh { name = "Pier unit" };
            unit.vertices = new[] {
                new Vector3(-.5f,-.5f,-.5f), new Vector3(.5f,-.5f,-.5f), new Vector3(.5f,.5f,-.5f), new Vector3(-.5f,.5f,-.5f),
                new Vector3(-.5f,-.5f,.5f), new Vector3(.5f,-.5f,.5f), new Vector3(.5f,.5f,.5f), new Vector3(-.5f,.5f,.5f)
            };
            unit.triangles = new[] {
                0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,4,7, 0,7,3,
                1,2,6, 1,6,5, 0,1,5, 0,5,4, 3,7,6, 3,6,2
            };
            unit.RecalculateNormals();
            float extent = data.length + 84;
            Color32 sea = Water[data.Chapter];
            Color32 road = new Color32(60,76,86,255), trim = new Color32(109,139,145,255);
            Color32 foam = Color32.Lerp(sea, DawnUI.Mint, .38f);
            Color32 steel = DawnUI.Navy, paint = data.IsFinale ? DawnUI.Coral : DawnUI.Gold;
            var rng = new GameBalance.Dice(8977 * data.level);
            float mid = extent * .5f - 24;
            Box(sea, 0, -.07f, mid, 140, .04f, extent);
            Box(road, 0, .004f, mid, 8.96f, .008f, extent);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(trim, 3.98f * side, .016f, mid, .06f, .014f, extent);
                Box(steel, 4.22f * side, .016f, mid, .38f, .015f, extent);
                for (float z = -16; z < data.length + 42; z += 4)
                {
                    Box(paint, 4.22f * side, .034f, z, .26f, .012f, 1.15f);
                    Box(foam, (7 + rng.Unit() * 9) * side, -.038f, z + rng.Unit(), 1 + rng.Unit() * 4, .014f, .08f, side * 7);
                    if (z % 16 != 0) continue;
                    Box(steel, side * 5.2f, 1.45f, z, .25f, 2.9f, .30f);
                    Box(paint, side * 5.2f, 2.9f, z, .27f, .34f, .32f);
                }
            }
            for (float z = -12; z < data.length; z += 3.6f)
                Box(trim, 0, .019f, z, .08f, .02f, 1.4f);
            foreach (var gate in data.gates)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(trim, side * 2, .018f, gate.z - 2, 3.42f, .014f, .10f);
                    for (int n = -1; n <= 1; n += 2)
                        Box(trim, side * 2 + .32f * n, .02f, gate.z - 3.4f, .15f, .02f, .92f, -n * 49);
                }
            }
            foreach (var drop in data.crates)
                for (int k = 0; k < 3; k++)
                    Box(DawnUI.Gold, drop.x, .021f, drop.z - 1.2f - k * .53f, 1.18f - .24f * k, .02f, .18f);

            // A different cadence of moorings, signal boxes and cargo along each district.
            for (float z = 10; z < data.length + 45; z += rng.Next(18, 27))
            {
                int side = rng.Next(0,2) == 1 ? 1 : -1;
                Box(steel, side * 9, .07f, z, 6.3f, .32f, 8.4f);
                float h = 1.7f + rng.Next(0,3) * 1.12f;
                Box(trim, side * 8.7f, h * .5f, z, 3.6f, h, 6.6f);
                Box(steel, side * 8.7f, h + .06f, z, 3.74f,.14f,6.92f);
                Box(paint, side * 6.85f, h - .43f, z, .12f,.19f,5.7f);
                Box(steel, side * 8.7f, h * .63f, z - 3.32f, 2.9f, .32f, .12f);
                for (int i = 0; i < 3; i++)
                    Box(paint, side * 8.7f + i - 1, h * .63f, z - 3.4f, .7f, .18f, .04f);
            }
            float end = data.length + 14;
            for (int i = 0; i < 7; i++)
                Box(i % 2 == 0 ? DawnUI.Paper : DawnUI.Coral, -8.2f, .68f + i * 1.36f, end, 3.4f - .22f*i, 1.36f, 3.4f - .22f*i);
            Box(steel, -8.2f, 9.6f, end, 3.2f, .4f, 3.2f);
            Box(DawnUI.Gold, -8.2f, 10.5f, end, 1.7f, 1.5f, 1.7f);
            Box(steel, -8.2f, 11.4f, end, 2.4f, .33f, 2.4f);
            lightSweep = new GameObject("Beacon sweep").transform;
            lightSweep.SetParent(transform, false);
            lightSweep.localPosition = new Vector3(-8.2f,10.5f,end);
            GameAssets.Prim(PrimitiveType.Cube, "Mirror", lightSweep, new Vector3(0,0,-1.14f),
                new Vector3(1.1f,1.1f,.2f), GameAssets.Ink(DawnUI.Paper));
            foreach (var batch in batches)
            {
                var chunk = new GameObject("Paint", typeof(MeshRenderer), typeof(MeshFilter));
                chunk.transform.SetParent(transform,false);
                var mesh = new Mesh { name = "Pier" };
                mesh.CombineMeshes(batch.Value.ToArray(), true, true);
                mesh.UploadMeshData(true);
                built.Add(mesh);
                chunk.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = chunk.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = GameAssets.Ink(batch.Key);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            batches.Clear();
            Destroy(unit);
        }

        void LateUpdate()
        {
            if (!Preferences.ReducedMotion)
                lightSweep.localRotation = Quaternion.Euler(0, Time.time * 81, 0);
        }

        void OnDestroy() { foreach (var mesh in built) Destroy(mesh); }
    }
}
