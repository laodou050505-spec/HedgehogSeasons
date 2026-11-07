// 程序化毛毡道具与描边：浆果串、雪堆 / 落叶堆软垫、雪球、蒲公英绒球、常春藤叶，以及给任意物体加描边。
//   这些都是玩家要一眼认出来、凑近看也要精致的东西：形体有层次（主体 + 细节件），颜色有渐变，外面一圈描边把轮廓从背景里提出来。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public static class OutlineKit
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        public static readonly Color Cream = new Color32(255, 244, 214, 255);       // 浆果、交互点
        public static readonly Color Leafy = new Color32(38, 66, 28, 255);          // 爬藤
        public static readonly Color Icy = new Color32(120, 160, 205, 255);         // 雪堆
        public static readonly Color Earth = new Color32(122, 66, 30, 255);         // 落叶堆

        public static Material Get(Color c, float width)
        {
            string key = ColorUtility.ToHtmlStringRGB(c) + width.ToString("F5");
            if (mats.TryGetValue(key, out var m) && m) return m;
            m = FeltLibrary.FromBase("Outline", "Siji/Outline");
            if (!m) return null;
            m.name = "Outline_" + key;
            m.SetColor("_OutlineColor", c); m.SetFloat("_OutlineWidth", width);
            return mats[key] = m;
        }

        /// <summary>给 t 下所有（单子网格的）网格渲染器加一圈描边。</summary>
        public static void Add(Transform t, Color c, float width = 0.0009f)
        {
            if (!t) return;
            var m = Get(c, width); if (!m) return;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh || mf.sharedMesh.subMeshCount != 1) continue;
                var cur = r.sharedMaterials;
                bool has = false; foreach (var x in cur) if (x && x.shader == m.shader) has = true;
                if (has) continue;
                var arr = new Material[cur.Length + 1]; cur.CopyTo(arr, 0); arr[cur.Length] = m;
                r.sharedMaterials = arr;
            }
        }
    }

    public static class PropKit
    {
        static Color Hex(string h) => SeasonDirector.Hex(h);
        static Mesh berryMesh, ivyLeaf, snowballMesh;

        // ───────── 浆果串：三颗毛毡蓝莓（灰蓝果霜、顶端五角小冠）+ 小枝 + 两片嫩叶 ─────────
        /// <summary>高约 1 个单位、底部在原点的浆果串网格（用时按需要的高度缩放）。</summary>
        public static Mesh BerryMesh()
        {
            if (berryMesh) return berryMesh;
            var mc = new MeshCombiner();
            float r = 0.3f;
            var cs = new[] { new Vector3(-0.27f, 0.31f, 0.05f), new Vector3(0.27f, 0.3f, 0.02f), new Vector3(0.02f, 0.55f, -0.12f) };
            var berryC = Hex("#5873d8"); var dark = Hex("#2f3f8f"); var bloom = Hex("#b9c7f2");
            foreach (var c in cs)
            {
                int st = mc.VertexCount;
                mc.Ellipsoid(c, new Vector3(r, r * 0.9f, r), Quaternion.identity, berryC, c, 20, 14);
                // 下半深一点、上半蒙一层灰白果霜
                mc.Recolor(st, (p, n, col) => Color.Lerp(Color.Lerp(dark, berryC, Mathf.Clamp01(n.y * 0.8f + 0.7f)), bloom, Mathf.Clamp01(n.y * 0.5f + n.z * -0.3f - 0.15f) * 0.55f));
                // 五角小冠：朝外、偏上
                var outD = (new Vector3(c.x, 0, c.z).normalized * 0.65f + Vector3.up * 0.75f + Vector3.back * 0.25f).normalized;
                var top = c + Vector3.Scale(outD, new Vector3(r, r * 0.9f, r)) * 0.96f;
                mc.Ellipsoid(top, Vector3.one * r * 0.17f, Quaternion.identity, Hex("#252c5e"), top, 10, 6);
                var bx = Vector3.Cross(outD, Vector3.up).normalized; if (bx.sqrMagnitude < 1e-3f) bx = Vector3.right;
                var bz = Vector3.Cross(outD, bx).normalized;
                for (int k = 0; k < 5; k++)
                {
                    float a = k * Mathf.PI * 2 / 5;
                    var sd = (bx * Mathf.Cos(a) + bz * Mathf.Sin(a)).normalized;
                    mc.Cone(top + sd * r * 0.1f, (sd * 0.8f + outD * 0.6f).normalized, r * 0.07f, r * 0.2f, 5, top, Hex("#323a78"));
                }
            }
            // 小枝：从上方汇到三颗果
            var knot = new Vector3(0, 0.88f, 0);
            foreach (var c in cs) mc.Tube(new List<Vector3> { knot, Vector3.Lerp(knot, c, 0.5f) + Vector3.up * 0.04f, c + Vector3.up * r * 0.6f }, 0.035f, 0.025f, 6, Hex("#7a5233"), knot);
            mc.Tube(new List<Vector3> { knot, knot + new Vector3(0.03f, 0.14f, 0) }, 0.04f, 0.03f, 6, Hex("#7a5233"), knot);
            // 两片嫩叶
            mc.LeafShape(knot + new Vector3(-0.16f, 0.06f, 0), Quaternion.Euler(-25, -70, 18), 0.46f, 0.2f, 0.035f, Hex("#7cbf4a"), knot, 12, 6);
            mc.LeafShape(knot + new Vector3(0.17f, 0.08f, 0.02f), Quaternion.Euler(-35, 75, -15), 0.4f, 0.17f, 0.035f, Hex("#69ad3d"), knot, 12, 6);
            berryMesh = mc.ToMesh("BerryCluster");
            return berryMesh;
        }

        public static Transform Berry(Transform parent, float height, bool outline = true)
        {
            var t = VK.MeshWith("BerryCluster", parent, BerryMesh(), VK.Felt("FeltWhite"), true);
            t.localScale = Vector3.one * height;
            if (outline) OutlineKit.Add(t, OutlineKit.Cream, 0.0011f);
            return t;
        }

        // ───────── 雪堆软垫：几团雪堆成的蓬松雪包，带冰晶 ─────────
        public static Transform SnowPile(Transform parent, float radius, float height)
        {
            var mc = new MeshCombiner();
            var snow = Hex("#f7fbff"); var shade = Hex("#c9daf0");
            var rnd = new System.Random(7);
            float R() => (float)rnd.NextDouble();
            int st = mc.VertexCount;
            mc.Lump(Vector3.zero, new Vector3(radius * 0.72f, height * 0.62f, radius * 0.7f), 1.3f, snow, Vector3.zero, 18, 12);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2 + R() * 0.4f, d = radius * (0.5f + 0.15f * R());
                float rr = radius * (0.34f + 0.12f * R());
                var c = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                mc.Lump(c, new Vector3(rr, rr * 0.75f, rr), R() * 9, snow, c, 14, 10);
            }
            mc.Lump(new Vector3(0.004f, height * 0.38f, -0.003f), new Vector3(radius * 0.42f, height * 0.42f, radius * 0.4f), 4.1f, snow, Vector3.zero, 14, 10);
            // 背光的下半部偏冷蓝，顶上最白
            mc.Recolor(st, (p, n, col) => Color.Lerp(shade, snow, Mathf.Clamp01(p.y / height * 1.4f + n.y * 0.3f)));
            // 冰晶：雪包上零星几颗亮晶晶的小尖
            for (int i = 0; i < 9; i++)
            {
                float a = R() * Mathf.PI * 2, d = radius * 0.5f * Mathf.Sqrt(R());
                var p = new Vector3(Mathf.Cos(a) * d, height * (0.95f - 0.5f * (d / radius)), Mathf.Sin(a) * d);
                mc.Cone(p, (Vector3.up + new Vector3(R() - 0.5f, 0, R() - 0.5f)).normalized, 0.0016f, 0.005f + 0.003f * R(), 4, p, Hex("#bfe4ff"));
            }
            var t = VK.MeshWith("SnowPile", parent, mc.ToMesh("SnowPile"), VK.Felt("FeltWhite"), true);
            OutlineKit.Add(t, OutlineKit.Icy, 0.0011f);
            return t;
        }

        // ───────── 落叶堆软垫：橙褐色的蓬松叶堆，上面和周围铺满一片片落叶 ─────────
        public static Transform LeafPile(Transform parent, float radius, float height)
        {
            var root = VK.Node("LeafPile", parent);
            var mc = new MeshCombiner();
            var rnd = new System.Random(3);
            float R() => (float)rnd.NextDouble();
            int st = mc.VertexCount;
            mc.Lump(Vector3.zero, new Vector3(radius * 0.8f, height * 0.7f, radius * 0.78f), 2.2f, Hex("#9a5a2e"), Vector3.zero, 18, 12);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2 + R(), d = radius * 0.5f; float rr = radius * (0.32f + 0.1f * R());
                var c = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                mc.Lump(c, new Vector3(rr, rr * 0.6f, rr), R() * 9, Hex("#8f522a"), c, 12, 8);
            }
            mc.Recolor(st, (p, n, col) => Color.Lerp(col * 0.75f, col, Mathf.Clamp01(p.y / height + 0.3f)));
            var mound = VK.MeshWith("Mound", root, mc.ToMesh("LeafMound"), VK.Felt("FeltWhite"), true);
            OutlineKit.Add(mound, OutlineKit.Earth, 0.0009f);
            var lm = new MeshCombiner();
            var cols = new[] { Hex("#e9862f"), Hex("#c8422c"), Hex("#f0b23a"), Hex("#d96a2b"), Hex("#a8552a") };
            // 叶子一层层盖满整个堆：高度贴着土堆表面（中心椭球顶 + 周围小包），再抬一点免得陷进去
            float rm = radius * 0.8f, hm = height * 0.7f;
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < 60; i++)
                {
                    float a = i * 2.39996f + layer * 1.3f, d = radius * Mathf.Sqrt((i + 0.5f) / 60f) * 1.02f;
                    float core = d < rm ? hm * 0.7f + hm * Mathf.Sqrt(1 - (d / rm) * (d / rm)) : 0;
                    float ring = Mathf.Max(0, 1 - Mathf.Abs(d - radius * 0.5f) / (radius * 0.4f)) * radius * 0.37f * 0.6f * 1.3f;
                    float y = Mathf.Max(core, ring) * 1.08f + 0.002f + layer * 0.0015f;
                    lm.Leaf(new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d), a * Mathf.Rad2Deg + R() * 80, 0.013f + 0.005f * R(), cols[(i + layer * 2) % cols.Length], R());
                }
            for (int i = 0; i < 10; i++)
            {
                float a = R() * Mathf.PI * 2, d = radius * (1.05f + 0.35f * R());
                lm.Leaf(new Vector3(Mathf.Cos(a) * d, 0.0012f, Mathf.Sin(a) * d), R() * 360, 0.01f + 0.004f * R(), cols[i % cols.Length], R());
            }
            VK.MeshWith("Leaves", root, lm.ToMesh("PileLeaves"), VK.Felt("FeltWhite"), true);
            return root;
        }

        // ───────── 雪球：压实的毛毡雪团，嵌着两根小树枝、几片落叶，表面有凹凸 ─────────
        /// <summary>半径 r、球心在原点的雪球（旋转时绕球心转，不会晃）。</summary>
        public static Transform Snowball(Transform parent, float r)
        {
            if (!snowballMesh)
            {
                var mc = new MeshCombiner();
                int st = mc.VertexCount;
                mc.Lump(new Vector3(0, -0.7f, 0), new Vector3(1, 1, 1), 5.3f, Hex("#f8fbff"), Vector3.zero, 26, 18);
                mc.Recolor(st, (p, n, c) => Color.Lerp(Hex("#d3e0f2"), Hex("#fbfdff"), Mathf.Clamp01(n.y * 0.6f + 0.55f)));
                // 滚雪球时粘上的一小片片雪（表面再鼓几个小包）
                var rnd = new System.Random(5);
                float R() => (float)rnd.NextDouble();
                for (int i = 0; i < 9; i++)
                {
                    var d = new Vector3(R() * 2 - 1, R() * 2 - 1, R() * 2 - 1).normalized;
                    mc.Ellipsoid(d * 0.93f, new Vector3(0.28f, 0.14f, 0.24f), Quaternion.LookRotation(Vector3.Cross(d, Vector3.up).sqrMagnitude > 1e-3f ? Vector3.Cross(d, Vector3.up) : Vector3.right, d), Hex("#f2f7ff"), d, 10, 6);
                }
                // 两根小树枝
                foreach (var (d, len) in new[] { (new Vector3(0.35f, 0.85f, 0.4f).normalized, 0.6f), (new Vector3(-0.8f, 0.25f, 0.55f).normalized, 0.45f) })   // 一根从顶上斜插、一根在侧后方
                {
                    var side = Vector3.Cross(d, Vector3.up).normalized;
                    var a = d * 0.85f; var b = d * 0.95f + side * len; var c = b + (side * 0.3f + d * 0.25f) * len * 0.5f;
                    mc.Tube(new List<Vector3> { a, b, c }, 0.045f, 0.022f, 6, Hex("#6f4a2e"), a);
                    mc.Tube(new List<Vector3> { Vector3.Lerp(a, b, 0.6f), Vector3.Lerp(a, b, 0.6f) + (d * 0.4f - side * 0.2f) * len * 0.5f }, 0.03f, 0.015f, 5, Hex("#6f4a2e"), a);
                }
                // 几片落叶贴在雪上
                var lc = new[] { Hex("#d9772b"), Hex("#c4462e"), Hex("#e8a73a") };
                for (int i = 0; i < 4; i++)
                {
                    var d = new Vector3(R() * 1.6f - 0.8f, 0.55f + R() * 0.45f, R() * 1.6f - 0.4f).normalized;   // 落叶粘在上半球、偏后
                    var tan = Vector3.Cross(d, Vector3.up).normalized; if (tan.sqrMagnitude < 1e-3f) tan = Vector3.right;
                    mc.LeafShape(d * 1.01f, Quaternion.LookRotation(Quaternion.AngleAxis(R() * 360, d) * tan, d), 0.42f, 0.18f, 0.03f, lc[i % 3], d, 10, 5);
                }
                snowballMesh = mc.ToMesh("Snowball");
            }
            var t = VK.Node("Snowball", parent);
            var body = VK.MeshWith("Body", t, snowballMesh, VK.Felt("FeltWhite"), true);
            body.localScale = Vector3.one * r;
            return t;
        }

        // ───────── 蒲公英绒球：一根根种子伞（细柄 + 一小撮白绒），中间是褐色的种托 ─────────
        public static Transform DandelionPuff(Transform parent, float radius, int seeds = 70)
        {
            var mc = new MeshCombiner();
            mc.Ellipsoid(Vector3.zero, Vector3.one * radius * 0.2f, Quaternion.identity, Hex("#8a6a48"), Vector3.zero, 10, 8);
            float ga = Mathf.PI * (3 - Mathf.Sqrt(5));
            for (int i = 0; i < seeds; i++)
            {
                float y = 1 - (i + 0.5f) / seeds * 1.7f;                 // 底下留一块空（连着花茎）
                float rr = Mathf.Sqrt(Mathf.Max(0, 1 - y * y)), th = ga * i;
                var d = new Vector3(Mathf.Cos(th) * rr, y, Mathf.Sin(th) * rr);
                var a = d * radius * 0.18f; var b = d * radius * 0.82f;
                mc.Tube(new List<Vector3> { a, b }, radius * 0.012f, radius * 0.008f, 4, Hex("#f2ead8"), Vector3.zero);
                // 种子伞：一小撮往外散开的白绒
                var bx = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var bz = Vector3.Cross(d, bx);
                for (int k = 0; k < 5; k++)
                {
                    float an = k / 5f * Mathf.PI * 2 + i;
                    var dir = (d * 0.75f + (bx * Mathf.Cos(an) + bz * Mathf.Sin(an)) * 0.6f).normalized;
                    mc.Cone(b, dir, radius * 0.018f, radius * 0.2f, 3, Vector3.zero, Color.white);
                }
            }
            return VK.MeshWith("Puff", parent, mc.ToMesh("DandelionPuff"), VK.Felt("Fluff"), false);
        }

        // ───────── 常春藤叶：心形、五道叶脉压纹、叶缘微卷（叶柄在原点，叶尖朝 +Z，正面朝 +Y） ─────────
        public static Mesh IvyLeaf()
        {
            if (ivyLeaf) return ivyLeaf;
            var mc = new MeshCombiner();
            int st = mc.VertexCount;
            mc.LeafShape(new Vector3(0, 0, 0.45f), Quaternion.identity, 1f, 0.42f, 0.06f, Color.white, Vector3.zero, 12, 6);
            // 心形：叶基两侧往后鼓出两瓣
            mc.LeafShape(new Vector3(-0.2f, -0.005f, 0.22f), Quaternion.Euler(0, -48, 0), 0.5f, 0.2f, 0.05f, Color.white, Vector3.zero, 8, 5);
            mc.LeafShape(new Vector3(0.2f, -0.005f, 0.22f), Quaternion.Euler(0, 48, 0), 0.5f, 0.2f, 0.05f, Color.white, Vector3.zero, 8, 5);
            // 叶脉颜色浅一点、叶缘深一点
            mc.Recolor(st, (p, n, c) => { float vein = Mathf.Exp(-Mathf.Pow(p.x / 0.025f, 2)); float edge = Mathf.Clamp01(new Vector2(p.x, p.z - 0.45f).magnitude * 1.6f); return Color.Lerp(Color.white * 0.82f, Color.white * 1.12f, vein * 0.8f) * (1 - 0.18f * edge); });
            mc.Tube(new List<Vector3> { new Vector3(0, 0, -0.1f), new Vector3(0, 0.01f, 0.05f) }, 0.035f, 0.03f, 5, Color.white * 0.8f, Vector3.zero);
            ivyLeaf = mc.ToMesh("IvyLeaf");
            return ivyLeaf;
        }
    }
}
