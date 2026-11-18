// 封面：一块手剪的不规则毛毡板，所有东西都像手工布书一样缝贴在上面——
//   · 板子：深棕底层 + 奶油色面层，边缘一圈缝线
//   · 标题：每个字一片双层毛毡字牌，按四季配色、角上缝季节小饰片，沿缓弧排开；只有少数几片伸出板外
//   · 下沿：一条四季分段的毛毡贴布山丘（春粉、夏绿、秋橙、冬蓝），每季一棵贴布小树
//   · 按钮：中间一列，主按钮大、次按钮小
//   · 刺猬栗子在牌子脚下（假想的地面，不画出来）绕着牌子散步：走走停停，偶尔掉头，歇着时左右张望
// 防闪烁：每一层毛毡片的正面都在独立的深度上（同一层里互相叠着的片再各错开半毫米），不会出现共面重叠。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public static class CoverKit
    {
        public const float Thick = 0.0015f;   // 贴片厚度

        static Transform Node(string name, Transform parent, Vector3 pos, float tilt = 0)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; t.localRotation = Quaternion.Euler(0, 0, tilt); return t;
        }

        /// <summary>手剪的不规则圆角轮廓（以原点为中心，逆时针）。</summary>
        public static List<Vector2> Blob(float w, float h, int seed, float wob = 0.05f, int n = 96, float e = 3.2f, int scallops = 0, float scallopAmp = 0)
        {
            var r = new System.Random(seed); float p1 = (float)r.NextDouble() * 6, p2 = (float)r.NextDouble() * 6, p3 = (float)r.NextDouble() * 6;
            var o = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float rr = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), e) + Mathf.Pow(Mathf.Abs(s), e), -1 / e);
                float k = 1 + wob * (0.5f * Mathf.Sin(a * 2 + p1) + 0.3f * Mathf.Sin(a * 3 + p2) + 0.2f * Mathf.Sin(a * 5 + p3));
                if (scallops > 0) k *= 1 + scallopAmp * (Mathf.Abs(Mathf.Sin(a * scallops * 0.5f)) * 2 - 1);   // 花边 / 云朵边
                o.Add(new Vector2(c * rr * w * 0.5f * k, s * rr * h * 0.5f * k));
            }
            return o;
        }

        static List<Vector2> Inset(List<Vector2> o, float d)
        {
            var r = new List<Vector2>(o.Count);
            foreach (var p in o) { float l = p.magnitude; r.Add(l > d * 2 ? p * ((l - d) / l) : p * 0.5f); }
            return r;
        }

        /// <summary>一块毛毡片：正面在 front（局部 z，朝 -Z 为前），往后有 thick 的厚度；可选离边一圈缝线。</summary>
        public static Transform Patch(Transform parent, string name, List<Vector2> outline, Color color, Vector2 xy, float front, float tilt = 0, Color? stitch = null, float stitchIn = 0.006f, float thick = Thick)
        {
            var t = Node(name, parent, new Vector3(xy.x, xy.y, front), tilt);
            var mc = new MeshCombiner();
            mc.Extrude(outline, thick, new Vector3(0, 0, thick * 0.5f), Quaternion.identity, color);   // 正面在节点 z = 0，厚度往后
            var go = VK.MeshObj("Felt", t, mc, "FeltWhite", false); go.localPosition = Vector3.zero;
            if (stitch.HasValue)
            {
                float minR = float.MaxValue; foreach (var p in outline) minR = Mathf.Min(minR, p.magnitude);
                float L = Mathf.Clamp(minR * 0.09f, 0.0024f, 0.0055f);
                UIKit.Stitches(t, Inset(outline, stitchIn), _ => 0, L, L * 0.65f, L * 0.18f, stitch.Value);
            }
            return t;
        }

        static Material Cutout(Texture2D tex, float shade)
        {
            var m = FeltLibrary.FromBase("UnlitCutout", "Universal Render Pipeline/Unlit");
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(shade, shade, shade, 1));
            m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            return m;
        }

        /// <summary>一个毛毡字：同一张镂空贴图叠 3 层（往后变暗 = 侧面厚度），层间距 0.4 毫米。</summary>
        public static Transform Letter(Transform parent, Texture2D tex, Vector3 pos, float h)
        {
            var t = Node("Letter_" + tex.name, parent, pos);
            float w = h * tex.width / tex.height;
            var quad = new Mesh { name = "Q" };
            quad.SetVertices(new List<Vector3> { new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(w / 2, h / 2, 0), new Vector3(-w / 2, h / 2, 0) });
            quad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); quad.RecalculateNormals(); quad.RecalculateBounds();
            for (int i = 3; i >= 0; i--)
            {
                var l = Node("L" + i, t, new Vector3(0, -i * 0.0004f, i * 0.0004f));
                l.gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = l.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = Cutout(tex, 1f);   // 每层同样亮：从侧面看也是同一个亮色
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            return t;
        }

        /// <summary>
        /// 一片字牌：双层毛毡（下层深一号、往右下错开露边，上层压缝线），字缝在上面，
        /// 右上角缝一个季节小饰片（0 春花 1 夏叶 2 秋枫 3 冬雪花，-1 无）。round = 小圆片。
        /// </summary>
        public static Transform LetterPanel(Transform parent, Texture2D tex, Vector2 xy, float front, float h, Color panel, float tilt, int seed, int ornament = -1, bool round = false)
        {
            float w = h * tex.width / tex.height;
            float pw = w + h * 0.24f, ph = h * 1.2f;
            if (round) pw = ph = Mathf.Max(pw, ph) * 1.02f;
            float e = round ? 2f : 2.8f;
            var t = Node("Panel_" + tex.name, parent, new Vector3(xy.x, xy.y, front), tilt);
            Patch(t, "Under", Blob(pw + 0.008f, ph + 0.008f, seed + 7, 0.05f, 128, e), Color.Lerp(panel, Dark, 0.45f), new Vector2(0.003f, -0.004f), 0.0013f);
            Patch(t, "Top", Blob(pw, ph, seed, 0.05f, 128, e), panel, Vector2.zero, 0f, 0, Color.Lerp(panel, new Color(1f, 0.96f, 0.86f), 0.62f), h * 0.06f);
            // 字片的毛毡：关掉随视角变化的绒毛边缘光、包裹光拉满，从哪个方向看都是同一个亮色
            var mpb = new MaterialPropertyBlock();
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) { r.GetPropertyBlock(mpb); mpb.SetFloat("_Sheen", 0); mpb.SetFloat("_Wrap", 1); r.SetPropertyBlock(mpb); }
            Letter(t, tex, new Vector3(0, 0, -0.002f), h);
            if (ornament >= 0)
            {
                var at = new Vector2(pw * (round ? 0.34f : 0.4f), ph * (round ? 0.34f : 0.4f)); float s = h * 0.24f, z = -0.0038f;
                switch (ornament)
                {
                    case 0:
                        Patch(t, "Blossom", Blob(s, s, seed + 1, 0, 80, 2f, 5, 0.28f), Color.white, at, z, 15);
                        Patch(t, "BlossomC", Blob(s * 0.32f, s * 0.32f, seed + 2, 0, 32, 2f), SeasonDirector.Hex("#ffcf4a"), at, z - 0.0015f);
                        break;
                    case 1:
                        Patch(t, "Leaf", Blob(s * 1.1f, s * 0.5f, seed + 1, 0.04f, 64, 1.6f), SeasonDirector.Hex("#4e9a3a"), at, z, 35, SeasonDirector.Hex("#2f6a24"), s * 0.08f);
                        break;
                    case 2:
                        Patch(t, "Maple", Blob(s * 1.05f, s * 1.05f, seed + 1, 0, 80, 2f, 5, 0.36f), SeasonDirector.Hex("#d9481e"), at, z, -12);
                        break;
                    case 3:
                        Patch(t, "Snow", Blob(s, s, seed + 1, 0, 96, 2f, 6, 0.42f), Color.white, at, z, 8);
                        break;
                }
            }
            return t;
        }

        // ───────── 小毛毡件（板子上的点缀）─────────

        /// <summary>燕尾飘带：中间一条长布、两头剪成燕尾，压缝线，上面写一行小字。</summary>
        public static Transform Ribbon(Transform parent, string text, Vector2 xy, float front, float w, float h, Color col, float tilt)
        {
            var t = Node("Ribbon", parent, new Vector3(xy.x, xy.y, front), tilt);
            var o = new List<Vector2>();
            int n = 24; float sag = h * 0.25f;
            for (int i = 0; i <= n; i++) { float u = i / (float)n, x = (u - 0.5f) * w; o.Add(new Vector2(x, -h / 2 + sag * (1 - (2 * u - 1) * (2 * u - 1)) * -1)); }
            o.Add(new Vector2(w / 2 + h * 0.45f, -h * 0.55f)); o.Add(new Vector2(w / 2 + h * 0.2f, 0)); o.Add(new Vector2(w / 2 + h * 0.45f, h * 0.55f));
            for (int i = n; i >= 0; i--) { float u = i / (float)n, x = (u - 0.5f) * w; o.Add(new Vector2(x, h / 2 + sag * (1 - (2 * u - 1) * (2 * u - 1)) * -1)); }
            o.Add(new Vector2(-w / 2 - h * 0.45f, h * 0.55f)); o.Add(new Vector2(-w / 2 - h * 0.2f, 0)); o.Add(new Vector2(-w / 2 - h * 0.45f, -h * 0.55f));
            o.Reverse();   // 逆时针
            var mc = new MeshCombiner();
            mc.Extrude(o, Thick, new Vector3(0, 0, Thick * 0.5f), Quaternion.identity, col);
            VK.MeshObj("Felt", t, mc, "FeltWhite", false).localPosition = Vector3.zero;
            StitchTrail(t, new List<Vector2> { new Vector2(-w / 2, h * 0.32f - sag * 0.6f), new Vector2(0, h * 0.32f - sag), new Vector2(w / 2, h * 0.32f - sag * 0.6f) }, 0, Color.Lerp(col, Dark, 0.5f), 0.004f);
            StitchTrail(t, new List<Vector2> { new Vector2(-w / 2, -h * 0.32f - sag * 0.6f), new Vector2(0, -h * 0.32f - sag), new Vector2(w / 2, -h * 0.32f - sag * 0.6f) }, 0, Color.Lerp(col, Dark, 0.5f), 0.004f);
            var tx = UIKit.Text(t, text, new Vector3(0, -sag * 0.75f, -0.0012f), h * 0.42f, color: UIKit.Cream, fit: w * 0.9f);
            tx.characterSpacing = 8;
            return t;
        }

        /// <summary>沿一条开放的曲线（经过几个点，平滑插值）缝一串虚线针脚。</summary>
        public static void StitchTrail(Transform parent, List<Vector2> pts, float z, Color c, float dash = 0.006f)
        {
            var dense = new List<Vector2>();
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < 12; k++)
                {
                    float u = k / 12f; var p0 = pts[Mathf.Max(0, i - 1)]; var p1 = pts[i]; var p2 = pts[i + 1]; var p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
                    dense.Add(0.5f * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u * u * u));
                }
            dense.Add(pts[pts.Count - 1]);
            var mc = new MeshCombiner(); float acc = 0, step = dash * 1.7f, next = 0;
            for (int i = 1; i < dense.Count; i++)
            {
                var a = dense[i - 1]; var b = dense[i]; float l = Vector2.Distance(a, b);
                while (next <= acc + l)
                {
                    var p = Vector2.Lerp(a, b, (next - acc) / Mathf.Max(1e-6f, l)); var d = (b - a).normalized;
                    mc.Ellipsoid(new Vector3(p.x, p.y, z - dash * 0.08f), new Vector3(dash * 0.5f, dash * 0.17f, dash * 0.14f), Quaternion.FromToRotation(Vector3.right, new Vector3(d.x, d.y, 0)), c, Vector3.zero, 7, 4);
                    next += step;
                }
                acc += l;
            }
            var tr = Node("Trail", parent, Vector3.zero);
            tr.gameObject.AddComponent<MeshFilter>().sharedMesh = mc.ToMesh("Trail");
            var r = tr.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = FeltLibrary.Get("UIFelt"); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>缝纫扣子：圆片 + 四个扣眼 + 十字线。</summary>
        public static void SewButton(Transform parent, Vector2 xy, float z, float d, Color col)
        {
            Patch(parent, "Button", Blob(d, d, 3, 0, 48, 2f), col, xy, z, 0, Color.Lerp(col, Dark, 0.35f), d * 0.12f);
            foreach (var o in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
                Patch(parent, "Hole", Blob(d * 0.13f, d * 0.13f, 4, 0, 16, 2f), Color.Lerp(col, Dark, 0.6f), xy + o * d * 0.13f, z - 0.0012f, 0, null, 0, 0.0008f);
        }

        /// <summary>五角小星星。</summary>
        public static void Star(Transform parent, Vector2 xy, float z, float d, Color col, float tilt)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5; float r = (i % 2 == 0 ? 0.5f : 0.23f) * d; o.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r)); }
            Patch(parent, "Star", o, col, xy, z, tilt, Color.Lerp(col, Dark, 0.4f), d * 0.09f);
        }

        /// <summary>小叶子（椭圆尖叶 + 一道叶脉针脚）。</summary>
        public static void FeltLeaf(Transform parent, Vector2 xy, float z, float len, Color col, float tilt)
        {
            var t = Node("Leaf", parent, new Vector3(xy.x, xy.y, 0), tilt);
            Patch(t, "Leaf", Blob(len, len * 0.46f, 9, 0.03f, 64, 1.5f), col, Vector2.zero, z);
            StitchTrail(t, new List<Vector2> { new Vector2(-len * 0.4f, 0), new Vector2(len * 0.38f, 0) }, z, Color.Lerp(col, Dark, 0.45f), len * 0.12f);
        }

        /// <summary>一对蓝莓（圆片 + 顶上一颗小星形萼）。</summary>
        public static void Berries(Transform parent, Vector2 xy, float z, float d)
        {
            var blue = SeasonDirector.Hex("#4a5fbf");
            Patch(parent, "Berry", Blob(d, d, 5, 0.02f, 40, 2f), blue, xy, z, 0, SeasonDirector.Hex("#2c3a80"), d * 0.1f);
            Patch(parent, "Berry", Blob(d * 0.85f, d * 0.85f, 6, 0.02f, 40, 2f), SeasonDirector.Hex("#5b70d0"), xy + new Vector2(d * 0.7f, -d * 0.2f), z - 0.0016f, 0, SeasonDirector.Hex("#2c3a80"), d * 0.1f);
            Star(parent, xy + new Vector2(0, d * 0.18f), z - 0.0032f, d * 0.32f, SeasonDirector.Hex("#2c3a80"), 10);
            Patch(parent, "Leaf", Blob(d * 0.7f, d * 0.32f, 7, 0.03f, 32, 1.5f), SeasonDirector.Hex("#5a9a3c"), xy + new Vector2(d * 0.25f, d * 0.55f), z + 0.0012f, 30);
        }

        /// <summary>橡果：果壳帽（深棕、花边）+ 果实。</summary>
        public static void Acorn(Transform parent, Vector2 xy, float z, float d, float tilt)
        {
            var t = Node("Acorn", parent, new Vector3(xy.x, xy.y, 0), tilt);
            Patch(t, "Nut", Blob(d * 0.8f, d, 8, 0.02f, 48, 2f), SeasonDirector.Hex("#c98a4a"), new Vector2(0, -d * 0.12f), z, 0, SeasonDirector.Hex("#7a4b2c"), d * 0.1f);
            Patch(t, "Cap", Blob(d * 0.98f, d * 0.46f, 9, 0, 48, 2f, 12, 0.05f), SeasonDirector.Hex("#7a4b2c"), new Vector2(0, d * 0.32f), z - 0.0016f);
            Patch(t, "Stem", Blob(d * 0.12f, d * 0.26f, 10, 0, 16, 2f), SeasonDirector.Hex("#5a3720"), new Vector2(0, d * 0.6f), z - 0.0032f);
        }

        public static void Mushroom(Transform parent, Vector2 xy, float z, float d, float tilt)
        {
            var t = Node("Mush", parent, new Vector3(xy.x, xy.y, 0), tilt);
            Patch(t, "Stem", new List<Vector2> { new Vector2(-d * 0.16f, -d * 0.5f), new Vector2(d * 0.16f, -d * 0.5f), new Vector2(d * 0.12f, d * 0.05f), new Vector2(-d * 0.12f, d * 0.05f) }, SeasonDirector.Hex("#f4e6c8"), Vector2.zero, z);
            var cap = new List<Vector2>(); for (int i = 0; i <= 20; i++) { float a = Mathf.PI * i / 20f; cap.Add(new Vector2(Mathf.Cos(a) * d * 0.5f, Mathf.Sin(a) * d * 0.42f)); }
            cap.Reverse(); var cap2 = new List<Vector2>(cap); cap2.Reverse();
            Patch(t, "Cap", cap2, SeasonDirector.Hex("#d9452f"), new Vector2(0, 0), z - 0.0016f, 0, SeasonDirector.Hex("#ffe9d6"), d * 0.06f);
            foreach (var o in new[] { new Vector2(-0.2f, 0.18f), new Vector2(0.15f, 0.26f), new Vector2(0.28f, 0.1f) })
                Patch(t, "Dot", Blob(d * 0.1f, d * 0.1f, 2, 0, 16, 2f), Color.white, o * d, z - 0.0032f, 0, null, 0, 0.0008f);
        }

        public static void Ladybug(Transform parent, Vector2 xy, float z, float d, float tilt)
        {
            var t = Node("Ladybug", parent, new Vector3(xy.x, xy.y, 0), tilt);
            Patch(t, "Body", Blob(d, d * 0.86f, 4, 0, 32, 2f), SeasonDirector.Hex("#d9302a"), Vector2.zero, z);
            Patch(t, "Head", Blob(d * 0.4f, d * 0.3f, 5, 0, 16, 2f), SeasonDirector.Hex("#2b2420"), new Vector2(0, d * 0.42f), z + 0.0006f);
            foreach (var o in new[] { new Vector2(-0.2f, 0.05f), new Vector2(0.22f, 0.12f), new Vector2(-0.14f, -0.22f), new Vector2(0.16f, -0.2f) })
                Patch(t, "Spot", Blob(d * 0.16f, d * 0.16f, 6, 0, 12, 2f), SeasonDirector.Hex("#2b2420"), o * d, z - 0.0012f, 0, null, 0, 0.0008f);
        }

        public static void Snowflake(Transform parent, Vector2 xy, float z, float d, float tilt) =>
            Patch(parent, "Flake", Blob(d, d, 8, 0, 96, 2f, 6, 0.42f), Color.white, xy, z, tilt, SeasonDirector.Hex("#8fb3d3"), d * 0.1f);

        public static void Posy(Transform parent, Vector2 xy, float z, float d)
        {
            Color[] c = { Color.white, SeasonDirector.Hex("#f6a5c1"), SeasonDirector.Hex("#ffd45c") };
            for (int i = 0; i < 3; i++)
            {
                var p = xy + new Vector2((i - 1) * d * 0.62f, (i == 1 ? d * 0.35f : 0));
                Patch(parent, "Posy", Blob(d * 0.62f, d * 0.62f, 20 + i, 0, 64, 2f, 5, 0.26f), c[i], p, z - i * 0.0006f, i * 20);
                Patch(parent, "PosyC", Blob(d * 0.2f, d * 0.2f, 30 + i, 0, 16, 2f), SeasonDirector.Hex("#e58a2a"), p, z - 0.0022f - i * 0.0004f, 0, null, 0, 0.0008f);
            }
        }

        static Material logoMat;
        /// <summary>出品署名布标：一小块米白布标（像手作上缝的品牌标），左边官方 TRIPO 标志、右边一行署名；深棕包边和封面板子同款，两端各一道缝线。
        /// 标志用官方原图（黑字版，浅色底用）：整张等比贴上去，不改色、不裁、不拉伸，四周留白；不受场景光照影响。
        /// xy = 布标露出部分的中心；宽度按文字长度自己算（中英文不一样长），始终以 xy 居中。tuck = 下沿再往下多做的一截（掖到板子后面，看不见）。</summary>
        public static Transform MakerLabel(Transform parent, string text, Vector2 xy, float front, float tuck = 0)
        {
            const float LogoH = 0.017f;                                   // 标志本身（不算原图留白）的高度
            const float ImgH = LogoH * 200f / 134f, ImgW = ImgH * 4f;       // 原图 800×200，标志占其中 692×134（左边留白 54）
            const float VisW = ImgW * 692f / 800f;
            const float Pad = 0.017f, Gap = 0.012f, TextH = 0.012f, Rim = 0.0045f;
            var t = Node("MakerLabel", parent, new Vector3(xy.x, xy.y, front));
            var tx = UIKit.Text(t, text, Vector3.zero, TextH, color: UIKit.Hex("#5a3a26"));
            tx.ForceMeshUpdate(); float tw = tx.GetPreferredValues(text).x;
            tx.rectTransform.sizeDelta = new Vector2(tw + 0.004f, TextH * 1.4f);
            float w = Pad + VisW + Gap + tw + Pad;
            var face = new MeshCombiner();
            face.Extrude(UIShapes.RoundRect(w, LabelH + tuck, 0.007f), Thick, new Vector3(0, -tuck / 2, Thick * 0.5f), Quaternion.identity, UIKit.Hex("#fffaf0"));
            VK.MeshObj("Felt", t, face, "FeltWhite", false).localPosition = Vector3.zero;
            var back = new MeshCombiner();
            back.Extrude(UIShapes.RoundRect(w + Rim * 2, LabelH + tuck + Rim * 2, 0.007f + Rim), 0.002f, new Vector3(0, -tuck / 2, Thick + 0.0002f + 0.001f), Quaternion.identity, UIKit.Hex("#6b4129"));
            VK.MeshObj("FeltBack", t, back, "FeltWhite", false).localPosition = Vector3.zero;
            // 两端各一道竖着的缝线（布标是两头缝住的）
            var sc = UIKit.Hex("#b89468"); float sx = w / 2 - 0.0058f, sy = LabelH * 0.3f;
            StitchTrail(t, new List<Vector2> { new Vector2(-sx, -sy), new Vector2(-sx, 0), new Vector2(-sx, sy) }, 0, sc, 0.0034f);
            StitchTrail(t, new List<Vector2> { new Vector2(sx, -sy), new Vector2(sx, 0), new Vector2(sx, sy) }, 0, sc, 0.0034f);
            float visL = -w / 2 + Pad;                                      // 标志可见部分的左边
            var tex = Resources.Load<Texture2D>("UI/Brand/tripo_logo_black");
            if (tex)
            {
                if (!logoMat) { logoMat = FeltLibrary.FromBase("Sticker", "Siji/Sticker"); logoMat.name = "TripoLogo"; logoMat.SetTexture("_MainTex", tex); logoMat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual); }
                var q = Node("Logo", t, new Vector3(visL - ImgW * 54f / 800f + ImgW / 2, 0, -0.0006f));
                var mesh = new Mesh { name = "LogoQuad" };
                float hw = ImgW / 2, hh = ImgH / 2;
                mesh.vertices = new[] { new Vector3(-hw, -hh, 0), new Vector3(hw, -hh, 0), new Vector3(-hw, hh, 0), new Vector3(hw, hh, 0) };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                q.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = q.gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = logoMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
            tx.transform.localPosition = new Vector3(visL + VisW + Gap + tw / 2, 0, -0.0012f);
            return t;
        }
        /// <summary>署名布标露出部分的高度。</summary>
        public const float LabelH = 0.036f;

        /// <summary>圆鼓鼓的山丘布片（上半丘顶高、下半浅）。</summary>
        static List<Vector2> Hill(float w, float h, int seed)
        {
            var r = new System.Random(seed); float ph = (float)r.NextDouble() * 6;
            var o = new List<Vector2>(); int n = 64;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                float k = 1 + 0.04f * Mathf.Sin(a * 3 + ph);
                o.Add(new Vector2(c * w * 0.5f * k, sn * (sn > 0 ? h : h * 0.22f) * k));   // 底下只浅浅一点，不鼓出板子
            }
            return o;
        }

        static readonly Color Dark = new Color(0.25f, 0.15f, 0.08f);

        /// <summary>贴布小树：树干一层、树冠（或冬天的光枝 + 雪）在它前面一层。</summary>
        static void FeltTree(Transform parent, Vector2 xy, float h, Color? crown, int seed, float zTrunk, float zCrown)
        {
            var trunk = new List<Vector2> { new Vector2(-h * 0.055f, 0), new Vector2(h * 0.055f, 0), new Vector2(h * 0.04f, h * 0.62f), new Vector2(-h * 0.04f, h * 0.62f) };
            Patch(parent, "Trunk", trunk, SeasonDirector.Hex("#7a4b2c"), xy, zTrunk);
            if (crown.HasValue)
                Patch(parent, "Crown", Blob(h * 0.62f, h * 0.56f, seed, 0.1f, 64, 2.4f), crown.Value, xy + new Vector2(0, h * 0.74f), zCrown, 0, Color.Lerp(crown.Value, Dark, 0.45f), h * 0.05f);
            else
            {
                foreach (int s in new[] { -1, 1 })
                {
                    var br = new List<Vector2> { new Vector2(0, h * 0.4f), new Vector2(s * h * 0.03f, h * 0.36f), new Vector2(s * h * 0.25f, h * 0.7f), new Vector2(s * h * 0.21f, h * 0.73f) };
                    if (s < 0) br.Reverse();
                    Patch(parent, "Branch", br, SeasonDirector.Hex("#7a4b2c"), xy, zTrunk - 0.0005f * (s + 2));
                }
                Patch(parent, "Snow", Blob(h * 0.18f, h * 0.07f, seed, 0.1f, 32), Color.white, xy + new Vector2(0, h * 0.64f), zCrown);
            }
        }

        /// <summary>
        /// 下沿四季山丘：左到右 春 夏 秋 冬。后排丘 + 树 + 前排丘，每一片都有自己的深度。
        /// z0 = 最后面一层的正面深度（往前依次减小）。
        /// </summary>
        public static void Landscape(Transform parent, Vector2 c, float width, float z0, System.Func<float, float> bottomAt)
        {
            Color[] back = { SeasonDirector.Hex("#f2b3c9"), SeasonDirector.Hex("#74b552"), SeasonDirector.Hex("#eb9a4e"), SeasonDirector.Hex("#b9d6ee") };
            Color[] front = { SeasonDirector.Hex("#a7d16b"), SeasonDirector.Hex("#4e9639"), SeasonDirector.Hex("#d4702f"), SeasonDirector.Hex("#d3e6f5") };
            Color?[] crowns = { SeasonDirector.Hex("#ec8db2"), SeasonDirector.Hex("#3d892e"), SeasonDirector.Hex("#c8531f"), null };
            float seg = width / 4;
            float[] tilts = { -10f, -3f, 3f, 10f };                // 两侧顺着板子底边圆弧往里收
            float[] cx = { -0.43f, -0.14f, 0.13f, 0.4f };           // 左边伸出多、右边只伸出一点（不对称出血）
            float[] sw = { 1.18f, 0.8f, 0.96f, 1.02f };             // 四季大小各不相同；右边冬天小一号
            float[] sh = { 1.1f, 0.85f, 1f, 1.02f };
            // 各组前后丘、树的微调（按用户在编辑器里的摆位）
            Vector2[] ob = { new Vector2(0.029f, 0.015f), new Vector2(-0.001f, 0.006f), new Vector2(-0.01f, -0.001f), new Vector2(-0.009f, 0.003f) };
            Vector2[] of = { new Vector2(0.052f, 0.021f), new Vector2(-0.011f, 0.005f), new Vector2(-0.031f, -0.003f), new Vector2(-0.026f, 0.008f) };
            Vector2[] ot = { Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(-0.035f, -0.001f) };
            float[] treeOff = { -0.05f, -0.95f, 0.95f, 0.06f };     // 中间两棵挪到外侧，让开下排按钮（按钮加了“退出”、英文更宽，树原来压在按钮边上）
            for (int i = 0; i < 4; i++)
            {
                float x = c.x + cx[i] * width;
                float y = c.y + Mathf.Abs(x) * 0.075f;   // 两侧只微微抬起，四组连成一条起伏的坡
                var g = new GameObject("Season" + i).transform; g.SetParent(parent, false); g.localPosition = new Vector3(x, y, 0); g.localRotation = Quaternion.Euler(0, 0, tilts[i]);
                float hb = 0.062f * sh[i], hf = 0.04f * sh[i];
                Patch(g, "HillBack", Hill(seg * 1.3f * sw[i], hb, i), back[i], new Vector2(seg * 0.06f, 0) + ob[i], z0 - i * 0.0005f, 0, Color.Lerp(back[i], Dark, 0.42f), 0.006f);
                FeltTree(g, new Vector2(treeOff[i] * seg * sw[i], hb * 0.66f) + ot[i], 0.058f * Mathf.Lerp(1, sh[i], 0.5f), crowns[i], i * 3 + 1, z0 - 0.003f, z0 - 0.005f - i * 0.0004f);
                Patch(g, "HillFront", Hill(seg * 1.14f * sw[i], hf, i + 10), front[i], new Vector2(-seg * 0.04f, -0.028f) + of[i], z0 - 0.008f - i * 0.0005f, 0, Color.Lerp(front[i], Dark, 0.42f), 0.006f);
            }
        }
    }

    /// <summary>
    /// 封面动画：刺猬在牌子脚下的地面上绕着牌子散步——不规则的一圈，走走停停，偶尔原地慢慢掉头；
    /// 歇着时只左右张望。步速和腿的节奏对齐（不打滑），转身用平滑插值（不突兀）。标题小片轻轻晃。
    /// </summary>
    public class CoverAnim : MonoBehaviour
    {
        readonly List<(Transform t, Quaternion r, float ph)> panels = new List<(Transform, Quaternion, float)>();
        public void AddPanel(Transform t) => panels.Add((t, t.localRotation, panels.Count * 0.9f));

        Transform hog; HedgehogView hv; float a, b, groundY, scale;
        float th, dir = 1, speed, stateT, look, T; bool resting; Quaternion rot; bool hasRot;
        float pokeT, hopT, happyT; bool faceViewer;
        /// <summary>小彩蛋：喂它吃的（果子 / 橡果拖到它身上）——转过身来看着玩家，开心地原地蹦几下（和过关到家时一样）。</summary>
        public void Happy()
        {
            if (!hog || happyT > 0) return;
            happyT = 2.4f; pokeT = 0;
            SijiAudio.I?.Play("hint");
            SijiAudio.I?.Play("squeak_happy", hog.position);
        }
        public Vector3 HogCenter => hog ? hog.position + hog.up * 0.035f * hog.lossyScale.y : Vector3.zero;
        public float HogRadius => hog ? 0.06f * hog.lossyScale.x : 0;

        /// <summary>被玩家捏了一下：“吱”地缩成刺球、带一下小跳，顺着路线滚一小段；展开后转头看玩家一会儿再接着走。</summary>
        public void Poke()
        {
            if (!hog || pokeT > 0) return;
            pokeT = 2.6f; hopT = 0.45f;
            SijiAudio.I?.Play("squeak", hog.position, 1f, 1.15f, 0.05f);
            SijiAudio.I?.Play("boing_small", hog.position);
        }
        readonly System.Random rnd = new System.Random();
        const float Stride = 0.14f;   // 刺猬 walkSpeed = 1 时每秒走的距离（游戏里的平路速度），按缩放换算

        /// <summary>绕牌子的路线：半轴 a（左右）、b（前后）的椭圆加起伏；groundY = 草坪表面高度。</summary>
        public void SetStroll(Transform hogT, float ra, float rb, float y, float s)
        {
            hog = hogT; hv = hogT.GetComponent<HedgehogView>(); a = ra; b = rb; groundY = y; scale = s;
            hog.localScale = Vector3.one * s;
            th = -Mathf.PI * 0.5f - 0.6f;   // 从牌子前面偏左出发
            NextState(false);
            Place(0.0f, true);
        }

        Vector3 P(float t) => new Vector3(a * Mathf.Cos(t) * (1 + 0.07f * Mathf.Sin(2 * t + 0.7f)), groundY, b * Mathf.Sin(t) * (1 + 0.12f * Mathf.Sin(3 * t + 1.3f)));

        void NextState(bool rest)
        {
            resting = rest;
            stateT = rest ? 2.2f + 2.5f * (float)rnd.NextDouble() : 4f + 5f * (float)rnd.NextDouble();
            speed = 0.032f + 0.012f * (float)rnd.NextDouble();
            if (!rest && rnd.NextDouble() < 0.25) dir = -dir;   // 歇完偶尔换个方向走
        }

        void Place(float dt, bool snap)
        {
            var p = P(th);
            var tan = (P(th + 0.01f * dir) - P(th - 0.01f * dir)); tan.y = 0;
            var target = Quaternion.LookRotation(tan.normalized, Vector3.up) * Quaternion.Euler(0, look, 0);
            rot = snap || !hasRot ? target : Quaternion.Slerp(rot, target, 1 - Mathf.Exp(-dt * 3.5f)); hasRot = true;
            hog.localPosition = p; hog.localRotation = rot;
        }

        void Update()
        {
            float dt = Time.deltaTime; T += dt;
            foreach (var (t, r, ph) in panels) if (t) t.localRotation = r * Quaternion.Euler(0, 0, Mathf.Sin(T * 1.5f + ph) * 1.4f);
            if (!hog) return;
            if (happyT > 0)
            {
                happyT -= dt;
                Place(dt, false);
                var target = Quaternion.LookRotation(Vector3.back, Vector3.up);
                rot = Quaternion.Slerp(rot, target, 1 - Mathf.Exp(-dt * 6f)); hog.localRotation = rot;
                float k = 2.4f - happyT;
                hog.localPosition += Vector3.up * Mathf.Abs(Mathf.Sin(k * 7)) * 0.022f * Mathf.Clamp01(happyT / 0.6f);
                if (hv) { hv.walking = false; hv.curlTarget = 0; }
                if (happyT <= 0) { NextState(true); stateT = 1.8f; faceViewer = true; }
                return;
            }
            if (pokeT > 0)
            {
                // 缩成球：先原地一跳，然后顺着路线滚一小段、慢慢停下
                pokeT -= dt; hopT = Mathf.Max(0, hopT - dt);
                float rollK = Mathf.Clamp01((2.6f - pokeT - 0.35f) / 1.2f);
                if (rollK > 0 && rollK < 1) { float vel = (P(th + 0.005f) - P(th - 0.005f)).magnitude / 0.01f; th += dir * 0.05f * (1 - rollK) / Mathf.Max(0.01f, vel) * dt; }
                Place(dt, false);
                hog.localPosition += Vector3.up * Mathf.Sin(hopT / 0.45f * Mathf.PI) * 0.02f;
                if (hv) { hv.walking = false; hv.curlTarget = pokeT > 0.5f ? 1 : 0; }
                if (pokeT <= 0) { NextState(true); stateT = 2.4f; faceViewer = true; }   // 展开后歇一会、看着玩家
                return;
            }
            stateT -= dt; if (stateT <= 0) { faceViewer = false; NextState(!resting); }
            // 朝向还没转到位（掉头中）就先原地转，不往前走
            var tan = P(th + 0.01f * dir) - P(th - 0.01f * dir); tan.y = 0;
            float off = Quaternion.Angle(rot, Quaternion.LookRotation(tan.normalized, Vector3.up));
            bool turning = off > 30;
            if (!resting && !turning)
            {
                float vel = (P(th + 0.005f) - P(th - 0.005f)).magnitude / 0.01f;   // 弧长 / 弧度
                th += dir * speed / Mathf.Max(0.01f, vel) * dt;
            }
            look = Mathf.Lerp(look, resting ? Mathf.Sin(T * 0.6f) * 28 : 0, 1 - Mathf.Exp(-dt * 1.5f));
            Place(dt, false);
            if (faceViewer && resting)
            {
                // 回头看玩家（玩家在封面正前方 = 本地 -Z）
                var target = Quaternion.LookRotation(Vector3.back, Vector3.up);
                rot = Quaternion.Slerp(rot, target, 1 - Mathf.Exp(-dt * 3f)); hog.localRotation = rot;
            }
            if (hv)
            {
                hv.walking = !resting;                                           // 掉头时原地小碎步
                hv.walkSpeed = Mathf.Clamp((turning ? 0.02f : speed) / (Stride * scale), 0.2f, 3f);
                hv.curlTarget = 0;
            }
        }
    }
}
