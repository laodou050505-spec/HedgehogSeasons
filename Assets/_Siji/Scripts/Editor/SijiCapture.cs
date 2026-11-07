// 截图审查：在指定机位临时建一台相机渲染成 PNG（不开后期：真机 MR 透视下也不开）。
//   SijiCapture.Shot("/tmp/a.png", new Vector3(0,1.55,0), new Vector3(25,0,0), 60);
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Siji.EditorTools
{
    public static class SijiCapture
    {
        public static void Shot(string path, Vector3 pos, Vector3 euler, float fov = 60, int w = 1600, int h = 1000)
        {
            // 让季节导演和动画先跑一帧
            var dir = Object.FindFirstObjectByType<SeasonDirector>();
            if (dir) dir.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
            var go = new GameObject("__CaptureCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            var main = Camera.main;
            if (main) cam.CopyFrom(main);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            cam.fieldOfView = fov; cam.nearClipPlane = 0.02f; cam.farClipPlane = 60;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        }
    }
}
