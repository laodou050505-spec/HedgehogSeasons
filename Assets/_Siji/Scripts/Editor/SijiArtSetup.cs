// 菜单“四季/生成毛毡材质”：生成羊毛纤维纹理（RG 法线、B 高度），并按用途创建毛毡材质到 Resources/Felt。
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Siji.EditorTools
{
    public static class SijiArtSetup
    {
        const string TexPath = "Assets/_Siji/Art/Textures/FeltFiber.png";
        const string MatDir = "Assets/_Siji/Resources/Felt";
        const string FuzzPath = "Assets/_Siji/Art/Textures/FeltFuzz.png";
        // 真实羊毛毡微距照片做的纤维贴图（Tools/felt_texture.py 生成）；存在时所有毛毡材质都用它
        const string PhotoPath = "Assets/_Siji/Art/Textures/FeltFiberPhoto.png";

        [MenuItem("四季/生成毛毡材质")]
        public static void Run()
        {
            MakeFiberTexture();
            MakeFuzzTexture();
            MakeMaterials();
            FeltLibrary.ClearCache();
            AssetDatabase.SaveAssets();
            Debug.Log("[四季] 毛毡纹理与材质已生成");
        }

        // ───────── 羊毛纤维纹理 ─────────
        static void MakeFiberTexture()
        {
            const int N = 512;
            var h = new float[N * N];
            var rnd = new System.Random(3);
            float R() => (float)rnd.NextDouble();
            // 短而弯的纤维：沿一条小弧线叠加高度（无缝：坐标取模）
            for (int f = 0; f < 9000; f++)
            {
                float x = R() * N, y = R() * N, a = R() * Mathf.PI * 2, len = 6 + R() * 22, curve = (R() - 0.5f) * 0.12f;
                float amp = 0.25f + R() * 0.75f, w = 0.6f + R() * 1.1f;
                for (float t = 0; t < len; t += 0.5f)
                {
                    a += curve;
                    x += Mathf.Cos(a) * 0.5f; y += Mathf.Sin(a) * 0.5f;
                    int r = Mathf.CeilToInt(w + 1);
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            if (d > w + 0.8f) continue;
                            int px = ((int)x + dx) & (N - 1), py = ((int)y + dy) & (N - 1);
                            float k = Mathf.Clamp01(1 - d / (w + 0.8f));
                            float fade = Mathf.Sin(t / len * Mathf.PI);
                            h[py * N + px] = Mathf.Max(h[py * N + px], amp * k * fade);
                        }
                }
            }
            // 底层的绒毛颗粒
            for (int i = 0; i < 4000; i++) { int px = rnd.Next(N), py = rnd.Next(N); h[py * N + px] = Mathf.Max(h[py * N + px], 0.3f + R() * 0.3f); }
            // 轻微模糊，让纤维软一点
            var b = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float s = 0, ws = 0;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { float wk = dx == 0 && dy == 0 ? 2 : 1; s += h[((y + dy) & (N - 1)) * N + ((x + dx) & (N - 1))] * wk; ws += wk; }
                    b[y * N + x] = s / ws;
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
            var px2 = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float hl = b[y * N + ((x - 1) & (N - 1))], hr = b[y * N + ((x + 1) & (N - 1))];
                    float hd = b[((y - 1) & (N - 1)) * N + x], hu = b[((y + 1) & (N - 1)) * N + x];
                    var n = new Vector3((hl - hr) * 2.2f, (hd - hu) * 2.2f, 1).normalized;
                    float hh = Mathf.Clamp01(0.25f + b[y * N + x] * 0.85f);
                    px2[y * N + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)(hh * 255), 255);
                }
            tex.SetPixels32(px2);
            Directory.CreateDirectory(Path.GetDirectoryName(TexPath));
            File.WriteAllBytes(TexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(TexPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(TexPath);
            imp.sRGBTexture = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        // ───────── 绒毛丝（给 Siji/FeltFuzz 做镂空）：细长、打卷的散纤维，无缝 ─────────
        static void MakeFuzzTexture()
        {
            const int N = 512;
            var h = new float[N * N];
            var rnd = new System.Random(17);
            float R() => (float)rnd.NextDouble();
            for (int f = 0; f < 2600; f++)
            {
                float x = R() * N, y = R() * N, a = R() * Mathf.PI * 2, len = 14 + R() * 40, curl = (R() - 0.5f) * 0.18f;
                float amp = 0.45f + R() * 0.55f, w = 0.45f + R() * 0.55f;
                for (float t = 0; t < len; t += 0.4f)
                {
                    a += curl + (R() - 0.5f) * 0.05f;
                    x += Mathf.Cos(a) * 0.4f; y += Mathf.Sin(a) * 0.4f;
                    float fade = Mathf.Sqrt(Mathf.Sin(t / len * Mathf.PI));
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            float px = Mathf.Floor(x) + dx + 0.5f - x, py = Mathf.Floor(y) + dy + 0.5f - y;
                            float d = Mathf.Sqrt(px * px + py * py);
                            float k = Mathf.Clamp01(1 - (d - w * 0.5f) / 0.9f);
                            if (k <= 0) continue;
                            int ix = ((int)Mathf.Floor(x) + dx) & (N - 1), iy = ((int)Mathf.Floor(y) + dy) & (N - 1);
                            h[iy * N + ix] = Mathf.Max(h[iy * N + ix], amp * k * fade);
                        }
                }
            }
            // G：毛发截面点（经典的“壳层毛发”：值 = 这根毛的长度，中心高、边缘低 → 越往外越细）
            var g = new float[N * N];
            for (int f = 0; f < 5200; f++)
            {
                float x = R() * N, y = R() * N, len = 0.25f + 0.75f * Mathf.Pow(R(), 0.7f), rad = 0.9f + R() * 1.1f;
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        float px = Mathf.Floor(x) + dx + 0.5f - x, py = Mathf.Floor(y) + dy + 0.5f - y;
                        float d = Mathf.Sqrt(px * px + py * py) / rad;
                        if (d >= 1) continue;
                        int ix = ((int)Mathf.Floor(x) + dx) & (N - 1), iy = ((int)Mathf.Floor(y) + dy) & (N - 1);
                        g[iy * N + ix] = Mathf.Max(g[iy * N + ix], len * (1 - d * d));
                    }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
            var px2 = new Color32[N * N];
            for (int i = 0; i < N * N; i++) { byte v = (byte)(Mathf.Clamp01(h[i]) * 255), w = (byte)(Mathf.Clamp01(g[i]) * 255); px2[i] = new Color32(v, w, 0, 255); }
            tex.SetPixels32(px2);
            File.WriteAllBytes(FuzzPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(FuzzPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(FuzzPath);
            imp.sRGBTexture = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        // ───────── 材质 ─────────
        static void MakeMaterials()
        {
            Directory.CreateDirectory(MatDir);
            var fiber = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            if (File.Exists(PhotoPath))
            {
                var pi = (TextureImporter)AssetImporter.GetAtPath(PhotoPath);
                if (pi && (pi.sRGBTexture || pi.wrapMode != TextureWrapMode.Repeat))
                {
                    pi.sRGBTexture = false; pi.wrapMode = TextureWrapMode.Repeat; pi.mipmapEnabled = true;
                    pi.filterMode = FilterMode.Trilinear; pi.anisoLevel = 8; pi.maxTextureSize = 1024;
                    pi.textureCompression = TextureImporterCompression.CompressedHQ;
                    pi.SaveAndReimport();
                }
                fiber = AssetDatabase.LoadAssetAtPath<Texture2D>(PhotoPath);
            }
            var V4 = new System.Func<float, float, float, float, Vector4>((a, b, c, d) => new Vector4(a, b, c, d));
            // 小物件的纤维密度按自身尺寸调高（岛面 11/米，几厘米的花、蜜蜂、浆果要 40~70/米 才看得出羊毛纤维）；会动的部件纤维钉在物体空间
            Mat("IslandGrass", "#ffffff", fiber, slot: 1, snow: 1, thr: 0.25f, fiberS: 1.1f, sheen: 0.35f);
            Mat("IslandSoil", "#ffffff", fiber, snow: 0.7f, thr: 0.55f, fiberS: 1.1f, sheen: 0.3f, scale: 13);
            // 岛体：小路（米色毛毡）、崖面（石质毛毡）、岛缘弯木框（水平层板纹）
            Mat("IslandPath", "#d8bd9b", fiber, snow: 1, thr: 0.25f, fiberS: 1.0f, sheen: 0.35f, scale: 14);
            Mat("IslandRock", "#cbb99b", fiber, snow: 0.8f, thr: 0.45f, fiberS: 1.2f, sheen: 0.3f, scale: 16);
            AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/IslandRock.mat").SetFloat("_Strata", 55);
            Mat("IslandRockSlab", "#cdb99a", fiber, snow: 0.9f, thr: 0.35f, fiberS: 1.1f, sheen: 0.45f, scale: 30);
            Mat("IslandRim", "#e3c49a", fiber, snow: 0.6f, thr: 0.6f, fiberS: 0.05f, sheen: 0.08f, scale: 12, grain: 1, grainMode: 3);   // 桦木胶合板
            Mat("Root", "#6b4a2f", fiber, snow: 0, fiberS: 0.6f, sheen: 0.3f, scale: 25);
            Mat("Tuft", "#ffffff", fiber, slot: 1, snow: 0, mask: V4(1, 1, 0.85f, 0), sheen: 0.7f, scale: 40);
            Mat("DecorSpring", "#ffffff", fiber, snow: 0, mask: V4(1, 0.12f, 0, 0), sheen: 0.6f, scale: 45);
            Mat("DecorSummer", "#ffffff", fiber, snow: 0, mask: V4(0.15f, 1, 0.05f, 0), sheen: 0.6f, scale: 45);
            Mat("DecorAutumn", "#ffffff", fiber, snow: 0, mask: V4(0, 0, 1, 0.1f), sheen: 0.55f, scale: 45);
            Mat("DecorWinter", "#ffffff", fiber, snow: 0, mask: V4(0, 0, 0, 1), sheen: 0.9f, scale: 45);
            Mat("DecorWarm", "#ffffff", fiber, snow: 0, mask: V4(1, 1, 1, 0), sheen: 0.6f, scale: 45);   // 春夏秋都在、冬天缩回（蘑菇丛这类）
            Mat("Pebble", "#ffffff", fiber, snow: 0.6f, thr: 0.4f, sheen: 0.4f, scale: 40);
            // 通用：树皮、木头、石头、树叶（四季色）、白毛毡
            Mat("Bark", "#7a5233", fiber, snow: 0.8f, thr: 0.45f, fiberS: 0.8f, sheen: 0.35f, scale: 30);
            Mat("Wood", "#d6a873", fiber, snow: 0.8f, thr: 0.45f, fiberS: 0.12f, sheen: 0.12f, scale: 12, grain: 1);
            Mat("Stone", "#b8b2a6", fiber, snow: 0.9f, thr: 0.3f, fiberS: 0.5f, sheen: 0.3f, scale: 35);
            // 树叶：四季色板（春粉、夏绿、秋橙），冬天一片片缩回去（枢轴在 UV2）
            Mat("TreeLeaves", "#ffffff", fiber, slot: 2, snow: 0.5f, thr: 0.3f, sheen: 0.6f, mask: V4(1, 1, 1, 0), scale: 45);
            Mat("Foliage", "#ffffff", fiber, slot: 2, snow: 0.9f, thr: 0.2f, sheen: 0.7f, scale: 30);
            Mat("FeltWhite", "#ffffff", fiber, snow: 0, sheen: 0.6f, scale: 45);
            Mat("FeltCream", "#f7efe0", fiber, snow: 0, sheen: 0.6f, scale: 45);
            Mat("FeltYellow", "#ffd04d", fiber, snow: 0, sheen: 0.6f, scale: 45);
            Mat("WoodDark", "#7a4e2c", fiber, snow: 0, fiberS: 0.12f, sheen: 0.12f, scale: 12, grain: 1, grainMode: 2);
            // 道具
            Mat("Rope", "#c9a46c", fiber, snow: 0.6f, fiberS: 0.9f, sheen: 0.5f, scale: 30);
            Mat("Iron", "#55524e", fiber, snow: 0, fiberS: 0.1f, sheen: 0.1f);
            Mat("Paper", "#f6f1e7", fiber, snow: 0.5f, thr: 0.5f, fiberS: 0.15f, sheen: 0.25f, scale: 6);
            Mat("PaperDark", "#3b3b3b", fiber, snow: 0, fiberS: 0.15f, sheen: 0.2f, scale: 6);
            Mat("Stem", "#6f9e45", fiber, snow: 0.5f, sheen: 0.6f, scale: 50);
            Mat("Petal", "#f49dbd", fiber, snow: 0.4f, sheen: 0.8f, scale: 50);
            Mat("GooseBody", "#85776a", fiber, snow: 0, sheen: 0.7f, scale: 70, fiberObj: 1);
            Mat("GooseDark", "#2e2a27", fiber, snow: 0, sheen: 0.6f, scale: 70, fiberObj: 1);
            // 界面：木牌（顺纹木头）、按钮毛毡（颜色由按钮自己给）、星星
            Mat("UIBoard", "#ecd0a6", fiber, snow: 0, fiberS: 0.1f, sheen: 0.12f, scale: 30, grain: 1, grainMode: 1);
            AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/UIBoard.mat").SetFloat("_GrainFreq", 26);
            Mat("UIFelt", "#ffffff", fiber, snow: 0, sheen: 0.7f, fiberS: 1.0f, scale: 90);
            Mat("UIPanel", "#f6ecda", fiber, snow: 0, sheen: 0.6f, fiberS: 1.5f, scale: 55);
            Mat("UIStarOn", "#ffcf3f", fiber, snow: 0, sheen: 0.8f, fiberS: 1.0f, scale: 90);
            Mat("UIStarOff", "#d9cfc2", fiber, snow: 0, sheen: 0.5f, fiberS: 1.0f, scale: 90);
            CamLight("UIBoard", "UIFelt", "UIPanel", "UIStarOn", "UIStarOff");   // 界面 / 封面：光跟着视角走，玩家转到哪个方向颜色都一样
            Mat("Fluff", "#ffffff", fiber, snow: 0, sheen: 1.2f, fiberS: 1.2f, scale: 60);
            Mat("BeeYellow", "#f2c230", fiber, snow: 0, sheen: 0.7f, scale: 70, fiberObj: 1);
            Mat("BeeBlack", "#2a1d16", fiber, snow: 0, sheen: 0.6f, scale: 70, fiberObj: 1);
            Mat("Wing", "#e8f4ff", fiber, snow: 0, sheen: 1.0f, fiberS: 0.2f, scale: 60, fiberObj: 1);
            Mat("Berry", "#6a4fd6", fiber, snow: 0, sheen: 0.8f, scale: 60);
            Mat("RedFruit", "#d8322c", fiber, snow: 0.3f, sheen: 0.7f, scale: 55);
            // 小刺猬：纤维钉在物体空间（_FiberObj），密度按 7 厘米的小身体调高
            Mat("HogFace", "#f3dcc0", fiber, snow: 0, sheen: 0.8f, fiberS: 0.9f, scale: 110, fiberObj: 1);
            Mat("HogBody", "#d8cec6", fiber, snow: 0, sheen: 0.5f, fiberS: 0.9f, scale: 110, fiberObj: 1);
            Mat("HogFelt", "#e6e0da", fiber, snow: 0, sheen: 0.3f, fiberS: 1.3f, scale: 55, fiberObj: 1);      // 刺猬身体、脸、耳、腿：颜色全在顶点色里
            {
                var fp = $"{MatDir}/HogFuzz.mat";
                var fz = AssetDatabase.LoadAssetAtPath<Material>(fp);
                if (!fz) { fz = new Material(Shader.Find("Siji/FeltFuzz")); AssetDatabase.CreateAsset(fz, fp); }
                fz.shader = Shader.Find("Siji/FeltFuzz");
                // 有照片纤维贴图时：绒毛壳直接用照片里最亮的纤维丝（比程序化毛发点真实得多）
                bool photo = File.Exists(PhotoPath);
                fz.SetTexture("_FuzzMap", AssetDatabase.LoadAssetAtPath<Texture2D>(photo ? PhotoPath : FuzzPath));
                fz.SetFloat("_Photo", photo ? 1 : 0);
                fz.SetColor("_Color", SeasonDirector.Hex("#ece4dc"));
                // 长度超过约 1.5 毫米时三层壳会断成飘浮的“灰尘点”，所以只做短绒：正面一层细密毛糙，轮廓略毛
                fz.SetFloat("_FuzzScale", photo ? 55 : 85); fz.SetFloat("_FuzzLen", photo ? 0.0012f : 0.0013f);
                fz.SetFloat("_Density", photo ? 0.55f : 0.6f); fz.SetFloat("_EdgeDensity", photo ? 0.85f : 0.8f);
                fz.SetFloat("_Lift", photo ? 0.45f : 0.25f);
                fz.enableInstancing = true;
                EditorUtility.SetDirty(fz);
            }
            {
                var sp = $"{MatDir}/ContactShadow.mat";
                var sm = AssetDatabase.LoadAssetAtPath<Material>(sp);
                if (!sm) { sm = new Material(Shader.Find("Siji/ContactShadow")); AssetDatabase.CreateAsset(sm, sp); }
                sm.shader = Shader.Find("Siji/ContactShadow");
                sm.SetColor("_Tint", new Color(0.26f, 0.21f, 0.16f)); sm.SetFloat("_Falloff", 0.85f);
                sm.enableInstancing = true;
                EditorUtility.SetDirty(sm);
            }
            {
                // 灌木 / 树冠一类的绿色羊毛团：跟四季色、冬天顶上积雪
                var fp = $"{MatDir}/FoliageFuzz.mat";
                var fz = AssetDatabase.LoadAssetAtPath<Material>(fp);
                if (!fz) { fz = new Material(Shader.Find("Siji/FeltFuzz")); AssetDatabase.CreateAsset(fz, fp); }
                fz.shader = Shader.Find("Siji/FeltFuzz");
                fz.SetTexture("_FuzzMap", AssetDatabase.LoadAssetAtPath<Texture2D>(File.Exists(PhotoPath) ? PhotoPath : FuzzPath));
                fz.SetFloat("_Photo", File.Exists(PhotoPath) ? 1 : 0);
                fz.SetColor("_Color", Color.white);
                fz.SetFloat("_FuzzScale", 40); fz.SetFloat("_FuzzLen", 0.0016f);
                fz.SetFloat("_Density", 0.6f); fz.SetFloat("_EdgeDensity", 0.9f); fz.SetFloat("_Lift", 0.35f);
                fz.SetFloat("_SeasonSlot", 2); fz.SetFloat("_SnowAmount", 0.9f);
                fz.enableInstancing = true;
                EditorUtility.SetDirty(fz);
            }
            {
                // 长绒毛壳（蒲公英绒球这类蓬松的白羊毛）
                var fp = $"{MatDir}/FluffFuzz.mat";
                var fz = AssetDatabase.LoadAssetAtPath<Material>(fp);
                if (!fz) { fz = new Material(Shader.Find("Siji/FeltFuzz")); AssetDatabase.CreateAsset(fz, fp); }
                fz.shader = Shader.Find("Siji/FeltFuzz");
                fz.SetTexture("_FuzzMap", AssetDatabase.LoadAssetAtPath<Texture2D>(File.Exists(PhotoPath) ? PhotoPath : FuzzPath));
                fz.SetFloat("_Photo", File.Exists(PhotoPath) ? 1 : 0);
                fz.SetColor("_Color", Color.white);
                fz.SetFloat("_FuzzScale", 45); fz.SetFloat("_FuzzLen", 0.003f);
                fz.SetFloat("_Density", 0.75f); fz.SetFloat("_EdgeDensity", 0.95f); fz.SetFloat("_Lift", 0.5f);
                fz.enableInstancing = true;
                EditorUtility.SetDirty(fz);
            }
            {
                // 毛毡水：蓝毛毡 + 顺水流动的白羊毛纹（各水面运行时复制一份再改颜色 / 流速 / 冰）
                var wp = $"{MatDir}/Water.mat";
                var w = AssetDatabase.LoadAssetAtPath<Material>(wp);
                if (!w) { w = new Material(Shader.Find("Siji/FeltWater")); AssetDatabase.CreateAsset(w, wp); }
                w.shader = Shader.Find("Siji/FeltWater");
                w.SetTexture("_FiberMap", fiber);
                EditorUtility.SetDirty(w);
            }
            Mat("HogSpine", "#cfc6be", fiber, snow: 0, sheen: 0.3f, fiberS: 1.4f, scale: 50, fiberObj: 1);   // 毛毡是哑光的：边缘光压低，不然像打了蜡的松果   // 顶点色：刺根栗色、刺尖蜜色
            Mat("HogBlush", "#e8a088", fiber, snow: 0, sheen: 0.6f, fiberS: 0.9f, scale: 110, fiberObj: 1);
            Gloss("HogEye", new Color(0.035f, 0.025f, 0.02f), 0.93f);
            Gloss("HogNose", new Color(0.24f, 0.10f, 0.05f), 0.86f);
            Mat("Ice", "#cfeefb", fiber, snow: 0, fiberS: 0.05f, sheen: 0.9f);
            // 玻璃罩：URP Lit 透明
            var glassPath = $"{MatDir}/Glass.mat";
            var glass = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
            if (!glass) { glass = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(glass, glassPath); }
            glass.SetFloat("_Surface", 1); glass.SetFloat("_Blend", 0); glass.SetFloat("_ZWrite", 0);
            glass.SetOverrideTag("RenderType", "Transparent"); glass.renderQueue = 3000;
            glass.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); glass.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetColor("_BaseColor", new Color(0.9f, 0.96f, 1f, 0.18f)); glass.SetFloat("_Smoothness", 0.95f); glass.SetFloat("_Cull", 0);
            EditorUtility.SetDirty(glass);
            // 转盘的四块季节软垫（不积雪：转盘是拿在手边的界面）
            Mat("PadSpring", "#f39dba", fiber, snow: 0, sheen: 0.7f, scale: 40, fiberObj: 1);
            Mat("PadSummer", "#ffcf45", fiber, snow: 0, sheen: 0.7f, scale: 40, fiberObj: 1);
            Mat("PadAutumn", "#ee8336", fiber, snow: 0, sheen: 0.7f, scale: 40, fiberObj: 1);
            Mat("PadWinter", "#86c9f2", fiber, snow: 0, sheen: 0.7f, scale: 40, fiberObj: 1);
            CamLight("PadSpring", "PadSummer", "PadAutumn", "PadWinter");
            // 黄铜：不是毛毡，用 URP Lit 金属
            var brassPath = $"{MatDir}/Brass.mat";
            var brass = AssetDatabase.LoadAssetAtPath<Material>(brassPath);
            if (!brass) { brass = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(brass, brassPath); }
            brass.SetColor("_BaseColor", new Color(0.86f, 0.66f, 0.32f)); brass.SetFloat("_Metallic", 0.85f); brass.SetFloat("_Smoothness", 0.62f);
            EditorUtility.SetDirty(brass);
        }

        // 豆豆眼、鼻头：玻璃珠一样的高光（URP Lit）
        static void Gloss(string name, Color c, float smooth)
        {
            string p = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0);
            m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        /// <summary>开 Felt 的 _CamLight：主光固定从视角左上前方打来（界面元素用，免得玩家转身后颜色变暗变灰）。</summary>
        static void CamLight(params string[] names)
        {
            foreach (var n in names)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{n}.mat");
                if (m) { m.SetFloat("_CamLight", 1); EditorUtility.SetDirty(m); }
            }
        }

        static void Mat(string name, string hex, Texture2D fiber, int slot = 0, float snow = 1, float thr = 0.35f, float fiberS = 0.55f, float sheen = 0.6f, Vector4? mask = null, float scale = 11, float grain = 0, float grainMode = 0, float fiberObj = 0)
        {
            string p = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Siji/Felt")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("Siji/Felt");
            ColorUtility.TryParseHtmlString(hex, out var c);
            m.SetColor("_Color", c);
            m.SetTexture("_FiberMap", fiber);
            m.SetFloat("_FiberScale", scale);
            m.SetFloat("_FiberStrength", fiberS);
            m.SetFloat("_Sheen", sheen);
            m.SetFloat("_SeasonSlot", slot);
            m.SetFloat("_SnowAmount", snow);
            m.SetFloat("_SnowThreshold", thr);
            m.SetVector("_SeasonMask", mask ?? Vector4.one);
            m.SetFloat("_SeasonScale", mask.HasValue ? 1 : 0);
            m.SetFloat("_Grain", grain);
            m.SetFloat("_GrainMode", grainMode);
            m.SetFloat("_GrainFreq", grainMode < 0.5f ? 160 : grainMode > 2.5f ? 300 : 90);
            m.SetFloat("_FiberObj", fiberObj);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }
    }
}
