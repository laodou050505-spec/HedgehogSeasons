// P2 管线模型接入：ArtSource/ModelsP2/<名>/final（lod0..3.fbx + albedo.png，且 report.json 全部合格）→ 带 LODGroup 的预制体。
//   材质用 Siji/Felt + 烘焙贴图：一样有毛毡纤维、冬天积雪、换季波纹前沿光。
//   菜单 四季/角色/接入 P2 模型
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Siji.EditorTools
{
    public static class SijiP2Import
    {
        const string Src = "ArtSource/ModelsP2";
        const string Dst = "Assets/_Siji/Art/Models/P2";
        const string MatDir = "Assets/_Siji/Art/Materials/P2";
        public const string PrefabDir = "Assets/_Siji/Resources/Props";   // 运行时由 VK.Prop 从 Resources/Props 加载

        // 目标高度（米）：刺猬高约 0.058，按它来定比例
        public static readonly Dictionary<string, float> Heights = new Dictionary<string, float>
        {
            { "Home_Burrow", 0.16f }, { "Tree_Dead", 0.26f }, { "Beehive", 0.075f }, { "Beaver", 0.075f },
            { "Beaver_Lodge", 0.11f }, { "Mushroom_Big", 0.13f }, { "Windmill_Body", 0.22f },
            { "Perch", 0.05f }, { "Log", 0.026f }, { "StepStone", 0.014f }, { "IceSteps", 0.11f }, { "Bridge", 0.03f }, { "WindmillSails", 0.11f },
            { "Sapling", 0.05f }, { "FlowerBud", 0.034f }, { "FlowerPlatform", 0.02f }, { "DandelionPuff", 0.028f }, { "Bee", 0.009f },
            { "BerryCluster", 0.02f }, { "RedFruitPile", 0.03f }, { "Snowball", 0.06f }, { "BeaverDam", 0.03f }, { "Goose", 0.03f },
        };

        static readonly HashSet<string> NoSnow = new HashSet<string> { "Beaver" };

        [MenuItem("四季/角色/接入 P2 模型")]
        public static void ImportAll()
        {
            foreach (var kv in Heights)
            {
                var pf = Import(kv.Key, kv.Value);
                Debug.Log(pf ? $"[四季] P2 {kv.Key} 已接入" : $"[四季] P2 {kv.Key} 还没有合格的 final，跳过");
            }
        }

        public static GameObject Import(string name, float height)
        {
            var src = Path.Combine(Src, name, "final");
            var rep = Path.Combine(src, "report.json");
            if (!File.Exists(Path.Combine(src, "lod0.fbx")) || !File.Exists(rep) || !File.ReadAllText(rep).Contains("\"pass\": true")) return null;
            var dst = $"{Dst}/{name}";
            Directory.CreateDirectory(dst);
            bool changed = false;
            foreach (var f in new[] { "lod0.fbx", "lod1.fbx", "lod2.fbx", "lod3.fbx", "albedo.png" })
            {
                var s = Path.Combine(src, f); var d = Path.Combine(dst, f);
                if (File.Exists(s) && (!File.Exists(d) || File.GetLastWriteTimeUtc(s) > File.GetLastWriteTimeUtc(d))) { File.Copy(s, d, true); changed = true; }
            }
            if (changed) AssetDatabase.Refresh();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dst}/albedo.png");

            Directory.CreateDirectory(MatDir);
            var mp = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(Resources.Load<Material>("Felt/Stone")); AssetDatabase.CreateAsset(mat, mp); }
            mat.shader = Shader.Find("Siji/Felt");
            mat.SetColor("_Color", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_FiberScale", 70);       // 小道具：纤维密一些
            mat.SetFloat("_FiberStrength", 0.6f);
            mat.SetFloat("_Sheen", 0.45f);
            mat.SetFloat("_SeasonSlot", 0);
            mat.SetFloat("_SnowAmount", NoSnow.Contains(name) ? 0 : 0.9f);   // 动物身上不积雪
            mat.SetFloat("_SnowThreshold", 0.45f);
            mat.SetFloat("_SeasonScale", 0);
            mat.SetFloat("_Grain", 0);
            mat.SetFloat("_FiberObj", 0);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            var root = new GameObject(name);
            var lods = new List<LOD>();
            float[] h = { 0.30f, 0.12f, 0.04f, 0.01f };
            Bounds b = default; bool hasB = false;
            for (int i = 0; i < 4; i++)
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>($"{dst}/lod{i}.fbx");
                if (!m) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(m);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = "LOD" + i;
                inst.transform.SetParent(root.transform, false);
                var rs = inst.GetComponentsInChildren<Renderer>();
                foreach (var r in rs)
                {
                    r.sharedMaterial = mat;
                    if (i == 0) { if (!hasB) { b = r.bounds; hasB = true; } else b.Encapsulate(r.bounds); }
                }
                lods.Add(new LOD(h[i], rs));
            }
            if (!hasB) { Object.DestroyImmediate(root); return null; }
            // 缩放到目标高度，底部落在 y=0、水平居中
            float s0 = height / Mathf.Max(b.size.y, 1e-4f);
            foreach (Transform c in root.transform)
            {
                c.localScale *= s0;
                c.localPosition = (c.localPosition - new Vector3(b.center.x, b.min.y, b.center.z)) * s0;
            }
            var lg = root.AddComponent<LODGroup>();
            lg.SetLODs(lods.ToArray());
            lg.RecalculateBounds();
            Directory.CreateDirectory(PrefabDir);
            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            return pf;
        }
    }
}
