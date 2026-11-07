// 角色预制体：把 Blender 导出的 Hedgehog.fbx 整理成可用的预制体。
//   · 带 blend shape 的部件换成 SkinnedMeshRenderer（没有骨骼，只用来驱动 Curl / Blink）
//   · 所有部件挂到 Body 下面，HedgehogView 负责程序化动作
//   菜单 四季/角色/生成刺猬预制体
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Siji.EditorTools
{
    public static class SijiCharacters
    {
        public const string HedgehogFbx = "Assets/_Siji/Art/Models/Characters/Hedgehog.fbx";
        public const string HedgehogPrefab = "Assets/_Siji/Resources/Props/Hedgehog.prefab";

        [MenuItem("四季/角色/生成刺猬预制体")]
        public static GameObject BuildHedgehog()
        {
            SijiModelImport.Remap(HedgehogFbx);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(HedgehogFbx);
            var root = new GameObject("Hedgehog");
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var view = root.AddComponent<HedgehogView>();
            view.body = body;
            var spinesFuzzMesh = src.transform.Find("Hog_SpinesFuzz")?.GetComponent<MeshFilter>()?.sharedMesh;
            foreach (Transform part in src.transform)
            {
                if (part.name == "Hog_SpinesFuzz") continue;   // 只借网格给刺的绒毛壳用
                var mf = part.GetComponent<MeshFilter>();
                var mr = part.GetComponent<MeshRenderer>();
                var go = new GameObject(part.name);
                go.transform.SetParent(body, false);
                go.transform.localPosition = part.localPosition;
                go.transform.localRotation = part.localRotation;
                Renderer r;
                if (mf.sharedMesh.blendShapeCount > 0)
                {
                    var smr = go.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = mf.sharedMesh;
                    smr.updateWhenOffscreen = false;
                    var b = mf.sharedMesh.bounds; b.Expand(0.02f);   // 缩成球时形状会变，包围盒留余量
                    smr.localBounds = b;
                    r = smr;
                    if (part.name == "Hog_Main") view.main = smr;
                    if (part.name == "Hog_Spines") view.spines = smr;
                }
                else
                {
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    r = go.AddComponent<MeshRenderer>();
                }
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                // 羊毛毡绒毛壳：同一网格再画一遍（Siji/FeltFuzz，两层壳 + 纤维丝镂空）
                var fuzz = Resources.Load<Material>("Felt/HogFuzz");
                if (r is SkinnedMeshRenderer sk)
                {
                    r.sharedMaterials = mr.sharedMaterials;
                    var fgo = new GameObject(part.name + "_Fuzz");
                    fgo.transform.SetParent(go.transform, false);
                    var fs = fgo.AddComponent<SkinnedMeshRenderer>();
                    fs.sharedMesh = part.name == "Hog_Spines" && spinesFuzzMesh ? spinesFuzzMesh : sk.sharedMesh;   // 刺的壳用低精度版
                    fs.localBounds = sk.localBounds;
                    fs.sharedMaterials = Enumerable.Repeat(fuzz, fs.sharedMesh.subMeshCount).ToArray();
                    fs.shadowCastingMode = ShadowCastingMode.Off;
                }
                else
                {
                    // 单子网格：多出来的材质槽会把最后一个子网格再画一遍
                    r.sharedMaterials = mr.sharedMaterials.Concat(new[] { fuzz }).ToArray();
                }
                int li = System.Array.IndexOf(new[] { "Hog_Leg_FL", "Hog_Leg_FR", "Hog_Leg_BL", "Hog_Leg_BR" }, part.name);
                if (li >= 0) view.legs[li] = go.transform;
            }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(HedgehogPrefab));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, HedgehogPrefab);
            Object.DestroyImmediate(root);
            Debug.Log($"[四季] 刺猬预制体已生成：{HedgehogPrefab}");
            return prefab;
        }
    }
}
