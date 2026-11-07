// 预览场景：按关卡和季节搭出“玩家站在房间中央、浮岛环绕四周”的画面，用于美术审查截图。
//   菜单 四季/预览/构建（第 1 关）；命令行 SijiPreview.Build(levelIndex, Season.Autumn)
using Siji.Logic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Siji.EditorTools
{
    public static class SijiPreview
    {
        public const string ScenePath = "Assets/_Siji/Scenes/Preview.unity";

        [MenuItem("四季/预览/构建（第 1 关）")]
        static void BuildMenu() => Build(0, Season.Summer);

        public static GameObject Build(int levelIndex, Season season, bool room = true)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 环境光：暖色三色渐变（MR 下真实房间的光大致是这样）
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SeasonDirector.Hex("#ffe9d0") * 0.6f;
            RenderSettings.ambientEquatorColor = SeasonDirector.Hex("#e8cdb0") * 0.48f;
            RenderSettings.ambientGroundColor = SeasonDirector.Hex("#8a6a50") * 0.34f;
            RenderSettings.skybox = null;
            // 主光：从左前上方来的暖光，软阴影
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = SeasonDirector.Hex("#ffe4bf");
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(50, -35, 0);
            // 相机：玩家站在原点
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SeasonDirector.Hex("#e6ddd0");
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 60; cam.fieldOfView = 60;
            camGo.transform.SetPositionAndRotation(new Vector3(0, 1.55f, 0), Quaternion.Euler(28, 0, 0));
            // 季节导演
            var dir = new GameObject("SeasonDirector").AddComponent<SeasonDirector>();
            dir.SetInstant(season);
            // 浮岛
            var level = Levels.All[Mathf.Clamp(levelIndex, 0, Levels.All.Length - 1)];
            var lay = Levels.Layout(level);
            var path = new PathMap(lay);
            var root = new GameObject($"Level {level.Id} {level.Name}");
            IslandBuilder.Build(lay, path, root.transform);
            if (room) BuildRoom();
            EditorSceneManager.SaveScene(scene, ScenePath);
            return root;
        }

        // 预览用的房间替身（MR 真机上是真实房间，这里只为截图有个参照）
        static void BuildRoom()
        {
            var room = new GameObject("PreviewRoom (EditorOnly)") { tag = "EditorOnly" };
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(string hex, float smooth = 0.2f) { var m = new Material(lit); m.SetColor("_BaseColor", SeasonDirector.Hex(hex)); m.SetFloat("_Smoothness", smooth); return m; }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor"; floor.transform.SetParent(room.transform);
            floor.transform.localScale = new Vector3(7, 0.01f, 7);
            floor.GetComponent<Renderer>().sharedMaterial = M("#a8835f", 0.3f);
            var rug = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rug.name = "Rug"; rug.transform.SetParent(room.transform);
            rug.transform.localScale = new Vector3(2.6f, 0.006f, 2.6f); rug.transform.position = new Vector3(0, 0.012f, 0);
            rug.GetComponent<Renderer>().sharedMaterial = M("#d9cbb6", 0.05f);
            for (int i = 0; i < 4; i++)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Wall" + i; wall.transform.SetParent(room.transform);
                float a = i * 90 * Mathf.Deg2Rad;
                wall.transform.position = new Vector3(Mathf.Sin(a) * 3.2f, 1.35f, Mathf.Cos(a) * 3.2f);
                wall.transform.rotation = Quaternion.Euler(0, i * 90, 0);
                wall.transform.localScale = new Vector3(6.4f, 2.7f, 0.05f);
                wall.GetComponent<Renderer>().sharedMaterial = M(i == 0 ? "#e9e1d4" : "#e3dacb", 0.05f);
            }
            var win = GameObject.CreatePrimitive(PrimitiveType.Quad);
            win.name = "Window"; win.transform.SetParent(room.transform);
            win.transform.position = new Vector3(-1.1f, 1.5f, 3.16f); win.transform.localScale = new Vector3(1.1f, 1.3f, 1);
            var wm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); wm.SetColor("_BaseColor", SeasonDirector.Hex("#fff6e3"));
            win.GetComponent<Renderer>().sharedMaterial = wm;
            foreach (var r in room.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(r.GetComponent<Collider>()); }
        }
    }
}
