// 模型导入：Blender 导出的材质名（M_xxx）自动映射到工程里的毛毡材质（Resources/Felt/xxx）。
//   菜单 四季/重新映射模型材质 —— 对 Assets/_Siji/Art/Models 下所有 FBX 生效。
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Siji.EditorTools
{
    public class SijiModelImport : AssetPostprocessor
    {
        const string ModelDir = "Assets/_Siji/Art/Models";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelDir)) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false; mi.importLights = false;
            mi.isReadable = true;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Calculate;   // 按平滑角重算：圆的东西圆润，木板、折纸保持硬边
            mi.normalSmoothingAngle = 70;
            mi.normalCalculationMode = ModelImporterNormalCalculationMode.AreaAndAngleWeighted;
            mi.importBlendShapes = true;
            if (assetPath.Contains("/Characters/"))
            {
                // 角色：直接用 Blender 的光滑法线（重算会把顶点拆成 4 倍），blend shape 的法线也导入
                mi.importNormals = ModelImporterNormals.Import;
                mi.importBlendShapeNormals = ModelImporterNormals.Import;
            }
            else mi.importBlendShapeNormals = ModelImporterNormals.Calculate;
        }

        // 名字含 "_Leaves" 的网格：每片叶子（一个连通块）的中心写进 UV2，毛毡着色器据此让叶子随季节一片片长出 / 缩回
        void OnPostprocessModel(GameObject g)
        {
            if (!assetPath.StartsWith(ModelDir)) return;
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh;
                if (!m || !m.name.Contains("_Leaves")) continue;
                var v = m.vertices; var t = m.triangles;
                var parent = new int[v.Length];
                for (int i = 0; i < parent.Length; i++) parent[i] = i;
                int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
                // 同一位置的顶点也算连在一起（导入时法线拆开的点）
                var at = new System.Collections.Generic.Dictionary<Vector3Int, int>();
                for (int i = 0; i < v.Length; i++)
                {
                    var k = Vector3Int.RoundToInt(v[i] * 100000);
                    if (at.TryGetValue(k, out var j)) parent[Find(i)] = Find(j); else at[k] = i;
                }
                for (int i = 0; i < t.Length; i += 3) { int a = Find(t[i]); parent[Find(t[i + 1])] = a; parent[Find(t[i + 2])] = a; }
                var sum = new System.Collections.Generic.Dictionary<int, Vector4>();
                for (int i = 0; i < v.Length; i++) { int r = Find(i); sum.TryGetValue(r, out var s4); sum[r] = s4 + new Vector4(v[i].x, v[i].y, v[i].z, 1); }
                var piv = new System.Collections.Generic.List<Vector3>(v.Length);
                for (int i = 0; i < v.Length; i++) { var s4 = sum[Find(i)]; piv.Add(new Vector3(s4.x, s4.y, s4.z) / s4.w); }
                m.SetUVs(1, piv);
            }
        }

        [MenuItem("四季/重新映射模型材质")]
        public static void RemapAll()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir })) Remap(AssetDatabase.GUIDToAssetPath(guid));
        }

        public static void Remap(string path)
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!mi) return;
            bool changed = false;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(o is Material m) || !m.name.StartsWith("M_")) continue;
                var target = Resources.Load<Material>("Felt/" + m.name.Substring(2));
                if (!target) { Debug.LogWarning($"[四季] {Path.GetFileName(path)} 的材质 {m.name} 没有对应的 Felt/{m.name.Substring(2)}"); continue; }
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), target);
                changed = true;
            }
            if (changed) mi.SaveAndReimport();
        }
    }
}
