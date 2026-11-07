// 道具陈列：把 Art/Models/Props 下的模型排成两排放在相机前，用于审查截图。
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Siji.EditorTools
{
    public static class SijiGallery
    {
        public static void Build(string[] names, float spacing = 0.13f, float y = 1.05f, float z = 0.55f, float scale = 1)
        {
            var old = GameObject.Find("__Gallery"); if (old) Object.DestroyImmediate(old);
            var root = new GameObject("__Gallery");
            int perRow = Mathf.CeilToInt(names.Length / 2f);
            for (int i = 0; i < names.Length; i++)
            {
                var a = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Siji/Art/Models/Props/{names[i]}.fbx")
                        ?? AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Siji/Art/Models/{names[i]}.fbx");
                if (!a) { Debug.LogWarning("缺少 " + names[i]); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(a, root.transform);
                int row = i / perRow, col = i % perRow;
                go.transform.position = new Vector3((col - (perRow - 1) / 2f) * spacing, y + (1 - row) * 0.13f, z + row * 0.08f);
                go.transform.localScale = Vector3.one * scale;
                go.transform.rotation = Quaternion.Euler(0, 200, 0);
            }
        }
    }
}
