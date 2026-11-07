// 道具预制体统一放在 Resources/Props（运行时 VK.Prop 按名字加载）：
//   · P2 模型由 SijiP2Import 直接生成到这里（同名时 P2 版覆盖 Blender 版）
//   · Blender 道具（Art/Models/Props/*.fbx）在这里没有同名预制体时，包一层预制体放进来
//   菜单 四季/同步道具到 Resources；关卡预览 四季/预览/关卡（第 1 关）
using System.IO;
using Siji.Logic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Siji.EditorTools
{
    public static class SijiProps
    {
        const string Dir = "Assets/_Siji/Resources/Props";

        [MenuItem("四季/同步道具到 Resources")]
        public static void Sync()
        {
            Directory.CreateDirectory(Dir);
            // 旧位置的预制体搬过来（保留 GUID）
            foreach (var old in new[] { "Assets/_Siji/Prefabs/P2", "Assets/_Siji/Prefabs" })
            {
                if (!AssetDatabase.IsValidFolder(old)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { old }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    if (!p.StartsWith(old + "/") || p.Substring(old.Length + 1).Contains("/")) continue;
                    var to = $"{Dir}/{Path.GetFileName(p)}";
                    if (File.Exists(to)) AssetDatabase.DeleteAsset(to);
                    var err = AssetDatabase.MoveAsset(p, to);
                    if (!string.IsNullOrEmpty(err)) Debug.LogWarning(err);
                }
            }
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Siji/Art/Models/Props" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(p);
                var to = $"{Dir}/{name}.prefab";
                if (File.Exists(to)) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p));
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                // 名字以 _Wool 结尾的部件（蒲公英绒球等）：多挂一层长绒毛壳
                var fluff = Resources.Load<Material>("Felt/FluffFuzz");
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    if ((r.name.EndsWith("_Wool") || (r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "").EndsWith("_Wool")) && fluff) r.sharedMaterials = new[] { r.sharedMaterial, fluff };
                PrefabUtility.SaveAsPrefabAsset(go, to);
                Object.DestroyImmediate(go);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[四季] 道具同步完成，新包装 {n} 个 Blender 道具");
        }

        [MenuItem("四季/预览/关卡（第 1 关）")]
        static void PreviewMenu() => BuildLevel(0, Season.Summer);

        /// <summary>预览场景里搭一关完整的表现（浮岛 + 谜题点 + 家 + 浆果 + 刺猬）并切到某个季节。</summary>
        public static LevelView BuildLevel(int index, Season season, bool room = true)
        {
            SijiPreview.Build(index, season, room);
            // SijiPreview 只搭了浮岛；换成 LevelView 统一管理
            foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name.StartsWith("Level ")) Object.DestroyImmediate(go);
            var root = new GameObject($"LevelView {Levels.All[index].Id}");
            var lv = root.AddComponent<LevelView>();
            lv.Build(index);
            lv.Preview(season);
            EditorSceneManager.MarkSceneDirty(root.scene);
            return lv;
        }
    }
}
