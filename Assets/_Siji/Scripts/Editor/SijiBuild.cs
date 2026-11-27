// 打包到 PICO：生成主场景（看场景用的美术验收版）→ 切 Android → 打 APK。
//   菜单 四季/打包 APK（PICO）。切平台后要等重新编译（PICO 的清单注入只在 UNITY_ANDROID 下编译），所以第一次只切平台，再执行一次才打包。
using System;
using System.IO;
using ByteDance.PICO.XR;
using Siji.Logic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Siji.EditorTools
{
    public static class SijiBuild
    {
        public const string MainScene = "Assets/_Siji/Scenes/Main.unity";
        const string PicoSettingPath = "Assets/Resources/PXR_ProjectSetting.asset";

        public static string EnsurePico()
        {
            var c = AssetDatabase.LoadAssetAtPath<PXR_ProjectSetting>(PicoSettingPath);
            if (!c)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                c = ScriptableObject.CreateInstance<PXR_ProjectSetting>();
                c.handTrackingSupportType = HandTrackingSupport.ControllersAndHands;
                AssetDatabase.CreateAsset(c, PicoSettingPath);
            }
            c.portalInited = true; c.handTracking = true; c.eyeTracking = true; c.eyetrackingCalibration = true; c.videoSeeThrough = true;
            EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            return $"hand={c.handTracking} eye={c.eyeTracking} vst={c.videoSeeThrough}";
        }

        const string FontSrc = "Assets/_Siji/Art/Fonts/ZCOOLKuaiLe-Regular.ttf";   // 站酷快乐体，SIL OFL 1.1
        const string FontAsset = "Assets/_Siji/Resources/UI/ZCOOLKuaiLe SDF.asset";

        /// <summary>中文字体（动态 SDF：游戏里用到的字先烘进图集，其余用到时再加）。</summary>
        public static TMPro.TMP_FontAsset EnsureFont()
        {
            var fa = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(FontAsset);
            if (!fa)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FontAsset));
                AssetDatabase.ImportAsset(FontSrc);
                var src = AssetDatabase.LoadAssetAtPath<Font>(FontSrc);
                fa = TMPro.TMP_FontAsset.CreateFontAsset(src, 72, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, TMPro.AtlasPopulationMode.Dynamic, true);
                fa.name = "ZCOOLKuaiLe SDF";
                AssetDatabase.CreateAsset(fa, FontAsset);
                fa.atlasTextures[0].name = "ZCOOLKuaiLe Atlas"; AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = "ZCOOLKuaiLe Material"; AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            var sb = new System.Text.StringBuilder(" 0123456789×/：，。！？…（）、·＋＋-+ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
            sb.Append("刺猬的四季拧季节转盘帮小栗子回家小溪边山坡与风车河谷与候鸟高山换季重来提示罩子放下选关果袋空了路上的浆果可以换拿到一颗大雁飞过去了等栗子站上栖木再换秋天到家啦三星两星次以内用没有再玩一次下一关完成春夏秋冬设置语言音乐音效关闭中文−");
            sb.Append(".,!?'’-–—():;\"&·");   // 英文版标点
            foreach (var lv in Levels.All)
            {
                sb.Append(lv.Name).Append(lv.Tip);
                foreach (var g in Levels.Layout(lv).Gates) { var h = Levels.HintFor(g); sb.Append(h.Text).Append(h.Nudge); }
            }
            fa.TryAddCharacters(sb.ToString(), out string missing);
            // 禁止打包时清空预烘焙字库，避免真机运行中主线程动态生成字形卡顿
            var fso = new SerializedObject(fa);
            var clearProp = fso.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearProp != null && clearProp.boolValue) { clearProp.boolValue = false; fso.ApplyModifiedPropertiesWithoutUndo(); }
            EditorUtility.SetDirty(fa); AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("[四季] 字体里没有这些字：" + missing);
            return fa;
        }

        [MenuItem("四季/生成主场景（头显看场景）")]
        public static string BuildMainScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 光照：和编辑器预览一致（暖色主光 + 三色环境光）
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SeasonDirector.Hex("#ffe9d0") * 0.6f;
            RenderSettings.ambientEquatorColor = SeasonDirector.Hex("#e8cdb0") * 0.48f;
            RenderSettings.ambientGroundColor = SeasonDirector.Hex("#8a6a50") * 0.34f;
            RenderSettings.skybox = null;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = SeasonDirector.Hex("#ffe4bf"); sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(50, -35, 0);
            new GameObject("SeasonDirector").AddComponent<SeasonDirector>();
            // XR：原点在地面，相机由头显驱动
            var origin = new GameObject("XR Origin").transform;
            var camGO = new GameObject("XR Camera");
            camGO.transform.SetParent(origin, false);
            camGO.transform.localPosition = new Vector3(0, 1.55f, 0);
            camGO.transform.localRotation = Quaternion.Euler(28, 0, 0);
            var cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = SeasonDirector.Hex("#e6ddd0");
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 60; cam.fieldOfView = 70;
            var data = camGO.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            camGO.tag = "MainCamera";
            camGO.AddComponent<AudioListener>();
            var tpd = camGO.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("HeadPos", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("HeadRot", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, "<XRHMD>/trackingState", expectedControlType: "Integer"));
            var pxr = origin.gameObject.AddComponent<PXR_Manager>(); pxr.foveationLevel = FoveationLevel.High; pxr.eyeTracking = true; pxr.openMRC = false;
            var lv = new GameObject("Level").AddComponent<LevelView>();
            var mr = origin.gameObject.AddComponent<SijiMR>();
            mr.cam = cam; mr.level = lv;
            // 手眼输入 + 四季转盘 + 玩法层
            var inp = origin.gameObject.AddComponent<SijiInput>();
            inp.cam = cam; inp.trackingOrigin = origin;
            var dialSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Siji/Art/Models/Dial.fbx");
            var dialGo = (GameObject)PrefabUtility.InstantiatePrefab(dialSrc);
            dialGo.name = "SeasonDial";
            foreach (var r in dialGo.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; }
            var dial = dialGo.AddComponent<SeasonDial>();
            dial.head = camGO.transform;
            var play = new GameObject("Play").AddComponent<SijiPlay>();
            play.level = lv; play.dial = dial; play.input = inp; play.head = camGO.transform;
            play.gameObject.AddComponent<SijiFeedback>().play = play;
            EnsureFont();
            var ui = new GameObject("UI").AddComponent<SijiUI>();
            ui.play = play;
            new GameObject("Audio").AddComponent<SijiAudio>().play = play;
            Directory.CreateDirectory(Path.GetDirectoryName(MainScene));
            EditorSceneManager.SaveScene(scene, MainScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
            return "主场景已生成：" + MainScene;
        }

        /// <summary>
        /// 命令行批处理打包：Unity -batchmode -quit -projectPath &lt;英文路径副本&gt; -buildTarget Android -executeMethod Siji.EditorTools.SijiBuild.BatchBuild
        /// 打包前删掉 Gradle 导出目录里的旧资源（残留的旧数据分片会进 APK，导致头显启动卡死）。失败时退出码 1。
        /// </summary>
        public static void BatchBuild()
        {
            foreach (var d in new[] { "Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/src/main/assets", "Library/Bee/Android/Prj/Mono2x/Gradle/unityLibrary/src/main/assets" })
            {
                var full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", d));
                if (Directory.Exists(full)) { Directory.Delete(full, true); Debug.Log("[四季] 清掉旧的 Gradle 资源：" + full); }
            }
            var msg = BuildApk();
            Debug.Log("[四季] 批处理打包结果：" + msg);
            EditorApplication.Exit(msg.StartsWith("Succeeded") ? 0 : 1);
        }

        /// <summary>启动画面：去掉 Made with Unity，换成排版相同的 MADE WITH + TRIPO 标志（左边两行小字 MADE / WITH，右边官方标志）。
        /// 仍用 Unity 自带的启动画面，只是关掉 Unity 标志、换成 Art/Brand/made_with_tripo.png（透明底）。
        /// 头显（XR）里 Unity 不画“标志列表”，只认 Virtual Reality Splash Image 这一张贴图，所以再把不透明深色底的
        /// made_with_tripo_vr.png 填进去——两处都要设。每次打包自动执行；图不在时保持原样。</summary>
        [MenuItem("四季/应用启动画面（Made with Tripo）")]
        public static void ApplySplash()
        {
            const string path = "Assets/_Siji/Art/Brand/made_with_tripo.png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[四季] 没找到启动画面图 " + path + "，启动画面保持原样"); return; }
            if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed)
            { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sp) { Debug.LogWarning("[四季] 启动画面图导入失败 " + path); return; }
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, sp) };
            const string vrPath = "Assets/_Siji/Art/Brand/made_with_tripo_vr.png";
            var vi = AssetImporter.GetAtPath(vrPath) as TextureImporter;
            if (vi == null) { Debug.LogWarning("[四季] 没找到头显启动图 " + vrPath); return; }
            if (vi.textureType != TextureImporterType.Default || vi.mipmapEnabled || vi.textureCompression != TextureImporterCompression.Uncompressed || vi.npotScale != TextureImporterNPOTScale.None)
            { vi.textureType = TextureImporterType.Default; vi.mipmapEnabled = false; vi.textureCompression = TextureImporterCompression.Uncompressed; vi.npotScale = TextureImporterNPOTScale.None; vi.wrapMode = TextureWrapMode.Clamp; vi.sRGBTexture = true; vi.SaveAndReimport(); }
            var vt = AssetDatabase.LoadAssetAtPath<Texture2D>(vrPath);
            var all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (!vt || all == null || all.Length == 0) { Debug.LogWarning("[四季] 头显启动图没设上"); return; }
            var so = new SerializedObject(all[0]); var prop = so.FindProperty("m_VirtualRealitySplashScreen");
            if (prop == null) { Debug.LogWarning("[四季] 这个版本的 Unity 没有 m_VirtualRealitySplashScreen"); return; }
            if (prop.objectReferenceValue != vt) { prop.objectReferenceValue = vt; so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); }
        }

        [MenuItem("四季/打包 APK（PICO）")]
        public static string BuildApk()
        {
            ApplySplash();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android)) return "切换 Android 平台失败";
                return "已切到 Android，等编译完成后再执行一次打包";
            }
            // 统一清理旧 Gradle 资源，防止无论菜单还是命令行打包残留旧分片导致启动卡死
            foreach (var d in new[] { "Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/src/main/assets", "Library/Bee/Android/Prj/Mono2x/Gradle/unityLibrary/src/main/assets" })
            {
                var full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", d));
                if (Directory.Exists(full)) { Directory.Delete(full, true); Debug.Log("[四季] 清掉旧的 Gradle 资源：" + full); }
            }
            EnsurePico();
            EnsureFont();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.hedgehog.seasons");
            int vc = Mathf.Max(2, PlayerSettings.Android.bundleVersionCode + 1);
            PlayerSettings.Android.bundleVersionCode = vc;
            PlayerSettings.bundleVersion = "0.1." + DateTime.Now.ToString("MMdd") + "." + vc;
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../Builds"));
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, $"../Builds/HedgehogSeasons.apk"));
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { MainScene }, locationPathName = path, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None });
            var s = rep.summary;
            string msg = $"{s.result} 用时 {s.totalTime.TotalMinutes:0.0} 分钟 大小 {s.totalSize / 1048576f:0.0} MB 错误 {s.totalErrors} → {path}";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../Logs"));
            File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/siji_build.txt"), msg + "\n");
            Debug.Log("[四季] 打包：" + msg);
            return msg;
        }
    }
}
