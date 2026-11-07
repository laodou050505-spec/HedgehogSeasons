// 谜题点表现（一）：小河、藤蔓坎、红果坡、蜂巢、风车吊桥、花朵电梯。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public static class PropFit
    {
        /// <summary>把道具的最长水平边转到本地 Z，并整体缩放到这个长度。</summary>
        public static void AlongZ(Transform t, float length)
        {
            var b = LocalBounds(t);
            if (b.size.x > b.size.z) { t.localRotation *= Quaternion.Euler(0, 90, 0); b = LocalBounds(t); }
            float k = length / Mathf.Max(1e-4f, Mathf.Max(b.size.z, b.size.x));
            t.localScale *= k;
        }
        /// <summary>整体缩放到这个高度。</summary>
        public static void Height(Transform t, float h)
        {
            var b = LocalBounds(t);
            t.localScale *= h / Mathf.Max(1e-4f, b.size.y);
        }
        /// <summary>道具在父节点坐标系下的包围盒（只看 LOD0 / 第一层渲染器）。</summary>
        public static Bounds LocalBounds(Transform t)
        {
            var parent = t.parent;
            bool first = true; var bb = new Bounds();
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("LOD") && !r.name.StartsWith("LOD0") && r.transform.parent && r.transform.parent.name.StartsWith("LOD")) continue;
                var mf = r.GetComponent<MeshFilter>(); var mesh = mf ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                if (!mesh) continue;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = r.transform.TransformPoint(c);
                    var l = parent ? parent.InverseTransformPoint(w) : w;
                    if (first) { bb = new Bounds(l, Vector3.zero); first = false; } else bb.Encapsulate(l);
                }
                if (r.transform.parent && r.transform.parent.name.StartsWith("LOD")) break;
            }
            return bb;
        }
    }

    // ───────── 小河：春汛涨水、夏天正常、秋天水浅（踏脚石露出来）、冬天结冰 ─────────
    public class RiverView : GateView
    {
        Transform surf, iceEdge, ice, iceDeco; Material water; float waterY, baseY, iceF = -1;
        readonly List<Transform> fallIce = new List<Transform>();
        Mesh iceMesh; double ia, ib;
        readonly List<Transform> falls = new List<Transform>(); readonly List<Material> fallMats = new List<Material>();
        readonly List<Transform> stones = new List<Transform>();
        Transform log; Vector3 logHomeP, logSlotP; Quaternion logHomeR, logSlotR; float logK;
        float fallK = 1, iceK, flowV = 0.35f, fallA = 0.92f, iceV, logR = 0.017f, logHomeY, logSlotY;
        public readonly List<double> StoneS = new List<double>();
        public override IEnumerable<Transform> Supports()
        {
            if (log && logK > 0.97f) yield return log;               // 推到位、架在两岸的木头
            foreach (var t in stones) yield return t;
        }

        /// <summary>刺猬过河时脚下的高度（ice 冰面 / stones 踏脚石顶 / log 木头顶），浮岛本地坐标。</summary>
        public float CrossY(string method)
        {
            if (method == "stones" && stones.Count > 0) { float y = float.MinValue; foreach (var t in stones) y = Mathf.Max(y, TopOf(t)); return y - 0.002f; }
            if (method == "log" && log) return TopOf(log) - 0.003f;
            return waterY + 0.003f;
        }

        /// <summary>s 处冰层顶面的高度：冰还没冻到 s（从两岸往中间冻，按前沿参差最慢的那处保守算）返回 float.MinValue。</summary>
        public float IceTopAt(double s)
        {
            if (iceF <= 0.001f || !ice) return float.MinValue;
            float ff = Mathf.Clamp01(iceF), c = ff * (1 - 0.18f * (1 - ff));
            double im = (ia + ib) / 2;
            bool on = (s >= ia && s <= ia + (im - ia) * c) || (s <= ib && s >= ib + (im - ib) * c);
            return on ? waterY + 0.0045f - 0.001f : float.MinValue;
        }

        protected override void Build()
        {
            double a = G.S0 + 0.012, b = G.S1 - 0.012, sm = (a + b) / 2;
            baseY = BaseY(G.S0);
            water = VK.NewWater(VK.Hex("#5fa6e6"), VK.Hex("#2f6fb8"), 0.35f);
            surf = VK.MeshWith("Water", Root, VK.Strip(Lay, Path, a - 0.02, b + 0.02, 0.5f, 20, 16, (s, u) => IslandBuilder.RiverShift(Lay, s, u), -0.0015f, (s, sd) => IslandBuilder.EdgeU(Lay, s, sd)), water);   // 水面收在木框里侧，木框缺口处由瀑布的沿口接上
            waterY = baseY - 0.012f;
            // 岛的内外两侧各一道从岛边垂下的小瀑布（毛毡水，竖着流）
            foreach (int side in new[] { -1, 1 })
            {
                if (!HasFall(Lay, Path, G, baseY, side)) continue;   // 河道两头收在岛内：没有瀑布
                var fm = VK.NewWater(VK.Hex("#8cc6f2"), VK.Hex("#4f93d8"), 1.4f);
                fm.SetFloat("_Alpha", 0.92f);
                var mesh = FallMesh(Lay, Path, G, baseY, a + 0.018, b - 0.018, side);
                var fallT = VK.MeshWith("Fall", Root, mesh, fm);
                FallDeco(fallT, Lay, Path, G, baseY, a + 0.018, b - 0.018, side);
                falls.Add(fallT); fallMats.Add(fm);
                // 冬天这道水帘冻成冰帘：从岸沿往下一根根长出冰凌（节点在岸沿高度，沿 y 缩放 = 从上往下长）
                var mv = mesh.vertices; var lipY = baseY - 0.011f;
                var ic = new MeshCombiner(); var rr = new System.Random(side * 31 + G.Gi);
                for (int vi = 0; vi + FallRows - 1 < mv.Length; vi += FallRows)
                {
                    if ((vi / FallRows) % 2 == 1 && rr.NextDouble() < 0.4) continue;
                    var top = mv[vi + 2]; var bot = mv[vi + FallRows - 1]; float len = (top.y - bot.y) * (0.75f + 0.3f * (float)rr.NextDouble());
                    var tp = new Vector3(top.x, 0, top.z);
                    ic.Cone(tp, (bot - top).normalized, 0.0042f + 0.002f * (float)rr.NextDouble(), len, 6, tp, VK.Hex(rr.NextDouble() < 0.5 ? "#e6f6ff" : "#c9e7fb"));
                }
                var icN = VK.Node("FallIce", Root); icN.localPosition = new Vector3(0, lipY, 0);
                var icT = VK.MeshObj("Icicles", icN, ic, "Ice"); icT.localPosition = Vector3.zero;
                icN.localScale = new Vector3(1, 0.001f, 1); VK.SetVisible(icN, false);
                fallIce.Add(icN);
            }
            // 冬天岛边的冰柱（只挂在有瀑布口的那一侧；河道收在岛内时不挂）
            var mc = new MeshCombiner();
            for (int i = 0; i < (falls.Count > 0 ? 12 : 0); i++)
            {
                double s = a + (b - a) * (i + 0.5) / 12;
                foreach (int side in new[] { -1, 1 })
                {
                    if ((i + (side > 0 ? 1 : 0)) % 2 == 1) continue;
                    float uu = side * (Width(s) * 0.5f + IslandBuilder.RimT * 0.8f);
                    var p = Path.Pos(s + IslandBuilder.RiverShift(Lay, s, uu), uu); p.y = baseY - 0.034f;
                    float h = 0.025f + 0.015f * ((i * 7) % 3) / 2f;
                    mc.Cone(p, Vector3.down, 0.004f, h, 6, p, Color.white);
                }
            }
            iceEdge = VK.MeshObj("Icicles", Root, mc, "Ice");
            ia = a - 0.016; ib = b + 0.016;
            iceMesh = new Mesh { name = "RiverIce" };
            ice = VK.MeshWith("Ice", Root, iceMesh, VK.Felt("FeltWhite"), false);
            VK.SetVisible(ice, false);
            iceDeco = BuildIceDeco();
            VK.SetVisible(iceDeco, false);
            // 踏脚石（秋天水浅时露出来）
            if (G.Stones)
                for (int i = 0; i < 3; i++)
                {
                    double s = a + 0.035 + (b - a - 0.07) * i / 2.0;
                    var st = VK.Prop("StepStone", Root);
                    if (!st) st = VK.Ball("Stone", Root, Vector3.zero, new Vector3(0.022f, 0.009f, 0.019f), "Stone");
                    else { PropFit.Height(st, 0.014f); }
                    VK.Place(st, Path, s, (i - 1) * 0.012f, 0, i * 47);
                    st.localPosition = new Vector3(st.localPosition.x, baseY - 0.031f, st.localPosition.z);
                    stones.Add(st); StoneS.Add(s);
                }
            // 木头（夏秋推到河上当桥，春汛冲走）
            if (G.Log)
            {
                // 木头：直径约 3.4 厘米（比刺猬矮，迈得上去），长度跨过整条河、两头搭在河岸上；推到位后稳稳架在两岸，刺猬沿着木头顶走过去
                log = VK.Node("Log", Root);
                var prop = VK.MeshWith("Body", log, LogMesh((float)G.Len + 0.06f, logR), VK.Felt("FeltWhite"), true);   // 程序化木头：截面是正圆，不会被压扁
                LogDeco(prop);
                OutlineKit.Add(log, OutlineKit.Cream);
                logHomeP = Path.Pos(sm, Width(sm) * 0.3f); logHomeR = Path.Rot(sm) * Quaternion.Euler(0, 15, 0);
                logHomeY = IslandBuilder.TopY(Lay, Path, sm, Width(sm) * 0.3f, out _, out _) + logR * 0.85f;
                // 架在两岸：取两头河岸的高度，木头略微压进土里一点
                logSlotP = Path.Pos(sm, 0); logSlotR = Path.Rot(sm);
                logSlotY = Mathf.Max(IslandBuilder.TopY(Lay, Path, G.S0 - 0.01, 0, out _, out _), IslandBuilder.TopY(Lay, Path, G.S1 + 0.01, 0, out _, out _)) + logR * 0.6f;
            }
        }

        /// <summary>程序化毛毡木头（沿 Z、中心在原点）：略微不规则的圆截面、一道道树皮纹、两头的年轮断面、一截小枝杈。</summary>
        static Mesh LogMesh(float len, float r)
        {
            var mc = new MeshCombiner();
            var bark = SeasonDirector.Hex("#8a5a36"); var dark = SeasonDirector.Hex("#5e3b22"); var wood = SeasonDirector.Hex("#e0bf8a"); var ring = SeasonDirector.Hex("#b98b55");
            // 树皮：圆截面上一道道纵向的浅沟（半径起伏、沟里颜色深），中段略鼓、两头略细，整根微微弯
            const int NK = 28, NJ = 24;
            mc.Surface(NK, NJ, (k, j) =>
            {
                float th = k / (float)NK * Mathf.PI * 2, z = -len / 2 + len * j / NJ, q = j / (float)NJ;
                float groove = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(th * 9 + 0.8f * Mathf.Sin(z * 55) + 0.5f * Mathf.Sin(th * 4)), 3);
                float rr = r * (1 + 0.04f * Mathf.Sin(q * Mathf.PI) - 0.1f * groove + 0.02f * Mathf.Sin(z * 140 + th * 3));
                if (j == 0 || j == NJ) rr *= 0.97f;
                var off = new Vector3(0.0015f * Mathf.Sin(q * 3.1f), 0.0012f * Mathf.Sin(q * 2.2f + 1), 0);
                var col = Color.Lerp(Color.Lerp(bark, SeasonDirector.Hex("#a5754a"), 0.5f + 0.5f * Mathf.Sin(z * 23 + th * 2)), SeasonDirector.Hex("#3e2614"), groove);
                return (off + new Vector3(Mathf.Cos(th) * rr, Mathf.Sin(th) * rr, z), col);
            }, Vector3.zero);
            // 两个树节：鼓起的小疙瘩
            mc.Ellipsoid(new Vector3(-r * 0.75f, r * 0.62f, -len * 0.22f), new Vector3(r * 0.28f, r * 0.22f, r * 0.34f), Quaternion.Euler(0, 0, 40), dark, Vector3.zero, 10, 6);
            mc.Ellipsoid(new Vector3(r * 0.2f, -r * 0.95f, len * 0.3f), new Vector3(r * 0.24f, r * 0.18f, r * 0.3f), Quaternion.identity, dark, Vector3.zero, 10, 6);
            // 两头：浅色断面 + 一圈年轮 + 中心
            foreach (int e in new[] { -1, 1 })
            {
                float z = e * (len / 2 + (e > 0 ? 0 : 0.0015f));
                var c = new Vector3(0, 0, z);
                mc.Ellipsoid(c, new Vector3(r * 0.96f, r * 0.96f, 0.0018f), Quaternion.identity, wood, c, 18, 4);
                mc.Ellipsoid(c + Vector3.forward * e * 0.0007f, new Vector3(r * 0.62f, r * 0.62f, 0.0014f), Quaternion.identity, ring, c, 16, 3);
                mc.Ellipsoid(c + Vector3.forward * e * 0.0012f, new Vector3(r * 0.42f, r * 0.42f, 0.0012f), Quaternion.identity, wood, c, 14, 3);
                mc.Ellipsoid(c + Vector3.forward * e * 0.0016f, new Vector3(r * 0.12f, r * 0.12f, 0.001f), Quaternion.identity, dark, c, 8, 3);
            }
            // 一截斜伸出来的小枝杈
            var bp = new Vector3(r * 0.7f, r * 0.7f, len * 0.18f);
            mc.Tube(new List<Vector3> { bp * 0.9f, bp + new Vector3(0.004f, 0.006f, 0.006f), bp + new Vector3(0.006f, 0.011f, 0.012f) }, r * 0.28f, r * 0.12f, 6, bark, bp);
            return mc.ToMesh("Log");
        }

        /// <summary>冰面上的细节：中线上挤起的几道冰棱、裂纹、积雪块、冻在冰里的小气泡。</summary>
        Transform BuildIceDeco()
        {
            var mc = new MeshCombiner(); var rnd = new System.Random(G.Gi * 17 + 3);
            float R() => (float)rnd.NextDouble();
            float iy = baseY - 0.012f + 0.0045f;
            for (int i = 0; i < 9; i++)
            {
                double s = ia + (ib - ia) * (0.12 + 0.76 * i / 8.0);
                float hw = IslandBuilder.WidthAt(Lay, s) * 0.5f;
                // 裂纹：冰面上一道道浅色细线
                var p0 = Path.Pos(s + IslandBuilder.RiverShift(Lay, s, 0), (R() - 0.5f) * hw * 0.6f); p0.y = iy + 0.0006f;
                var d = Quaternion.Euler(0, R() * 360, 0) * Vector3.forward;
                var c = new List<Vector3> { p0 - d * 0.02f, p0 + Quaternion.Euler(0, 25, 0) * d * 0.004f, p0 + d * 0.022f };
                mc.Tube(c, 0.0006f, 0.0004f, 4, SeasonDirector.Hex("#f4fbff"), p0);
                // 冰棱：中线附近几片斜着挤起的冰块
                if (i % 2 == 0)
                {
                    double qs = (ia + ib) / 2 + (R() - 0.5f) * 0.012; float qu = (i / 8f - 0.5f) * hw * 1.6f;
                    var q = Path.Pos(qs + IslandBuilder.RiverShift(Lay, qs, qu), qu); q.y = iy;
                    // 挤起来的冰片：两三片薄冰斜着竖起、互相顶着
                    float yaw = R() * 360;
                    for (int k2 = 0; k2 < 3; k2++)
                    {
                        var o = q + Quaternion.Euler(0, yaw, 0) * new Vector3((k2 - 1) * 0.006f, 0.0035f, 0);
                        mc.Ellipsoid(o, new Vector3(0.0045f + 0.002f * R(), 0.0042f + 0.002f * R(), 0.0011f), Quaternion.Euler(0, yaw + 90 + (R() - 0.5f) * 30, (k2 - 1) * 28 + (R() - 0.5f) * 14), SeasonDirector.Hex(k2 == 1 ? "#e9f7ff" : "#b5dcf6"), q, 8, 5);
                    }
                }
                // 积雪：靠岸的一小块一小块
                double ss = R() < 0.5f ? ia + 0.008 + 0.012 * R() : ib - 0.008 - 0.012 * R(); float su = (R() - 0.5f) * hw * 1.6f;
                var sn = Path.Pos(ss + IslandBuilder.RiverShift(Lay, ss, su), su); sn.y = iy;
                mc.Ellipsoid(sn + Vector3.up * 0.0012f, new Vector3(0.007f + 0.006f * R(), 0.0022f, 0.006f + 0.005f * R()), Quaternion.Euler(0, R() * 360, 0), Color.white, sn, 10, 5);
                // 冻在冰里的小气泡
                var bb = Path.Pos(s + IslandBuilder.RiverShift(Lay, s, 0), (R() - 0.5f) * hw); bb.y = iy - 0.0004f;
                mc.Ellipsoid(bb, new Vector3(0.0018f, 0.0006f, 0.0018f), Quaternion.identity, SeasonDirector.Hex("#ffffff"), bb, 6, 3);
            }
            return VK.MeshObj("IceDeco", Root, mc, "FeltWhite", false);
        }

        /// <summary>按结冰程度重建冰层：从两岸（河道在 s 方向的两头）往河中线冻（f = 0 没冰，1 冻满），横向铺满整条河宽；
        ///   冰层有厚度，正在冻的那条前沿看得见冰的断面。</summary>
        void RebuildIce(float f)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            float top = waterY + 0.0045f, thick = 0.006f;
            var edgeC = SeasonDirector.Hex("#cdeafc"); var midC = SeasonDirector.Hex("#7fbde8"); var sideC = SeasonDirector.Hex("#e4f5ff");
            double im = (ia + ib) / 2, sm = im;
            float uL = IslandBuilder.EdgeU(Lay, sm, -1) + 0.012f, uR = IslandBuilder.EdgeU(Lay, sm, 1) - 0.012f;   // 收在岛边以内（河道两头收进岸里，冰面两端埋进河岸）
            const int N = 24, M = 8;
            float ff = Mathf.Clamp01(f);
            foreach (int sd in new[] { -1, 1 })
            {
                int b0 = v.Count;
                for (int i = 0; i <= N; i++)
                {
                    float uu = Mathf.Lerp(uL, uR, i / (float)N);
                    for (int j = 0; j <= M; j++)
                    {
                        // 前沿参差：不同 u 处冻得快慢不一，冻满时两边在中线合拢
                        float jag = (1 - ff) * 0.18f * (Mathf.Sin(uu * 70 + sd * 2) * 0.6f + Mathf.Sin(uu * 160 + sd) * 0.4f);
                        float tt = j / (float)M * Mathf.Clamp01(ff * (1 + jag)) ;
                        double s = sd < 0 ? ia + (im - ia) * tt : ib + (im - ib) * tt;
                        var p = Path.Pos(s + IslandBuilder.RiverShift(Lay, s, uu), uu);
                        p.y = top + 0.0007f * Mathf.Sin((float)s * 90 + uu * 70) + (j == 0 ? 0.0015f : 0);   // 贴岸处略鼓起
                        v.Add(p); c.Add(Color.Lerp(edgeC, midC, tt));
                    }
                }
                for (int i = 0; i < N; i++) for (int j = 0; j < M; j++)
                    {
                        int a0 = b0 + i * (M + 1) + j, a1 = a0 + 1, c0 = a0 + M + 1, c1 = c0 + 1;
                        if (sd > 0) t.AddRange(new[] { a0, a1, c0, a1, c1, c0 }); else t.AddRange(new[] { a0, c0, a1, a1, c0, c1 });
                    }
                if (ff > 0.995f) continue;   // 合拢后不再有前沿断面
                // 正在冻的前沿：一道冰的断面（两面各一套顶点，法线不会互相抵消）
                foreach (int face in new[] { 1, -1 })
                {
                    int s0 = v.Count;
                    for (int i = 0; i <= N; i++)
                    {
                        var p = v[b0 + i * (M + 1) + M];
                        v.Add(p); c.Add(sideC); v.Add(p - Vector3.up * thick); c.Add(midC);
                    }
                    for (int i = 0; i < N; i++)
                    {
                        int a0 = s0 + i * 2;
                        if (face * sd > 0) t.AddRange(new[] { a0, a0 + 2, a0 + 1, a0 + 2, a0 + 3, a0 + 1 });
                        else t.AddRange(new[] { a0, a0 + 1, a0 + 2, a0 + 2, a0 + 1, a0 + 3 });
                    }
                }
            }
            iceMesh.Clear(); iceMesh.SetVertices(v); iceMesh.SetColors(c); iceMesh.SetTriangles(t, 0); iceMesh.RecalculateNormals(); iceMesh.RecalculateBounds();
        }

        /// <summary>木头上的小细节：一片苔藓、一簇小蘑菇、冒出的一根嫩芽（建在木头自己的坐标里，跟着木头动）。</summary>
        static void LogDeco(Transform log)
        {
            var b = new Bounds(); bool first = true;
            foreach (var r in log.GetComponentsInChildren<Renderer>())
                foreach (var c in new[] { r.bounds.min, r.bounds.max }) { var l = log.InverseTransformPoint(c); if (first) { b = new Bounds(l, Vector3.zero); first = false; } else b.Encapsulate(l); }
            float k = 1f / Mathf.Max(1e-4f, log.lossyScale.x);       // 米 → 木头本地单位
            float rad = b.extents.y, len = b.extents.z;
            var top = b.center + Vector3.up * rad * 0.92f;
            var mc = new MeshCombiner();
            // 苔藓：几团贴着树皮的小绿团
            for (int i = 0; i < 11; i++)
            {
                var p = top + Vector3.forward * (-0.16f + 0.09f * Mathf.Sin(i * 2.7f)) * len + Vector3.right * Mathf.Cos(i * 1.9f) * rad * 0.4f;   // 成簇，不排成一排
                p.y -= Mathf.Abs(Mathf.Cos(i * 1.9f)) * rad * 0.1f;
                float g = 0.85f + 0.15f * Mathf.Sin(i * 1.3f);
                mc.Ellipsoid(p, new Vector3(0.0042f, 0.0014f, 0.0036f) * (0.7f + 0.3f * Mathf.Sin(i * 3.3f)) * k, Quaternion.Euler(0, i * 40, 0), SeasonDirector.Hex("#6f9a3e") * g, p, 10, 6);
            }
            // 小蘑菇：长在木头侧面（菌柄横着伸出、菌盖朝上翘）
            var side = b.center + Vector3.right * rad * 0.85f + Vector3.forward * len * 0.3f;
            foreach (var (off, sz) in new[] { (Vector3.zero, 0.0055f), (Vector3.forward * 0.008f + Vector3.up * 0.003f, 0.004f), (Vector3.back * 0.006f - Vector3.up * 0.002f, 0.0032f) })
            {
                var sb = side + off * k; var cap = sb + (Vector3.right * 0.6f + Vector3.up * 0.8f).normalized * sz * 1.1f * k;
                mc.Tube(new List<Vector3> { sb, cap }, sz * 0.28f * k, sz * 0.24f * k, 6, SeasonDirector.Hex("#efe2c8"), sb);
                mc.Ellipsoid(cap, new Vector3(sz, sz * 0.5f, sz) * k, Quaternion.identity, SeasonDirector.Hex("#d39a5c"), sb, 12, 7);
            }
            var sp = top + Vector3.forward * len * 0.3f;
            mc.Tube(new List<Vector3> { sp, sp + new Vector3(0.001f, 0.008f, 0.002f) * k }, 0.0009f * k, 0.0006f * k, 5, SeasonDirector.Hex("#7cbf4a"), sp);
            mc.LeafShape(sp + new Vector3(0.002f, 0.008f, 0.002f) * k, Quaternion.Euler(-30, 40, 0), 0.007f * k, 0.003f * k, 0.0008f * k, SeasonDirector.Hex("#86c752"), sp, 8, 4);
            mc.LeafShape(sp + new Vector3(-0.001f, 0.0075f, 0.002f) * k, Quaternion.Euler(-30, -130, 0), 0.006f * k, 0.0026f * k, 0.0008f * k, SeasonDirector.Hex("#86c752"), sp, 8, 4);
            var d = VK.MeshObj("Deco", log, mc, "FeltWhite");
            d.localPosition = Vector3.zero; d.localRotation = Quaternion.identity; d.localScale = Vector3.one;
        }

        /// <summary>从岛缘木框缺口垂下的水帘（小河、河狸湾急流共用）。</summary>
        public const int FallRows = 7;   // 每列顶点数：0~2 是水面漫过木框沿口的圆弧，3~6 是垂下去的水帘
        /// <summary>只在岛缘木框的缺口处落水：岸边地面低于水面的那一段。</summary>
        /// <summary>岛边哪一段岸低于水面（要落水）；河道两头收在岛内时没有这一段，返回 ok = false（不建瀑布）。</summary>
        static (double a, double b, bool ok) FallSpan(LevelLayout Lay, PathMap Path, Gate G, float baseY, double a, double b, int side)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            for (double x = G.S0 - 0.04; x <= G.S1 + 0.04; x += 0.001)
            {
                float ue = IslandBuilder.EdgeU(Lay, x, side);
                if (IslandBuilder.TopY(Lay, Path, x, ue, out _, out _) + IslandBuilder.RimUp + 0.0028f < baseY - 0.014f) { lo = System.Math.Min(lo, x); hi = System.Math.Max(hi, x); }
            }
            return lo < hi ? (lo, hi, true) : (a, b, false);
        }
        public static bool HasFall(LevelLayout Lay, PathMap Path, Gate G, float baseY, int side) => FallSpan(Lay, Path, G, baseY, 0, 0, side).ok;

        /// <summary>水帘的点缀：沿口一道起伏的白水花（水漫过木框的地方），水帘底下一簇水雾毛毡团（水帘化成雾，不在半空一刀切断）。挂在水帘下面，跟着水帘一起显隐。</summary>
        public static void FallDeco(Transform fall, LevelLayout Lay, PathMap Path, Gate G, float baseY, double a, double b, int side)
        {
            bool ok; (a, b, ok) = FallSpan(Lay, Path, G, baseY, a, b, side); if (!ok) return;
            float wy = baseY - 0.012f;
            var foam = new MeshCombiner(); var pts = new List<Vector3>();
            var rnd = new System.Random(G.Gi * 13 + side * 7);
            int N = 22;
            for (int i = 0; i <= N; i++)
            {
                float fi = i / (float)N, c = (fi - 0.5f) * 2;
                double s = (a + b) / 2 + (b - a) / 2 * c * 0.96f;
                float ue = IslandBuilder.EdgeU(Lay, s, side);
                var p = Path.Pos(s, ue + side * IslandBuilder.RimT * 0.95f);
                pts.Add(new Vector3(p.x, wy - 0.0012f + 0.0012f * Mathf.Sin(fi * 23 + side), p.z));
                if (i % 3 == 1) foam.Ellipsoid(pts[pts.Count - 1] + Vector3.up * 0.0008f, new Vector3(0.0042f, 0.0026f, 0.0042f) * (0.8f + 0.5f * (float)rnd.NextDouble()), Quaternion.identity, Color.white, Vector3.zero, 10, 6);
            }
            foam.Tube(pts, 0.0026f, 0.0026f, 7, Color.white, Vector3.zero);
            var ft = VK.MeshObj("Foam", fall, foam, "FeltWhite", false); ft.localPosition = Vector3.zero;
            // 水雾：水帘底边下一串圆鼓鼓的白毛毡团，中间大、两头小
            var mist = new MeshCombiner();
            int M = 7;
            for (int i = 0; i < M; i++)
            {
                float fi = (i + 0.5f) / M, c = (fi - 0.5f) * 2;
                double s = (a + b) / 2 + (b - a) / 2 * c * 0.86f;
                float ue = IslandBuilder.EdgeU(Lay, s, side);
                float len = 0.11f * (1 - 0.32f * c * c * c * c);
                var p = Path.Pos(s, ue + side * (IslandBuilder.RimT + 0.0018f)) + Path.Outward(s) * side * 0.018f;
                float r = 0.011f + 0.008f * (1 - c * c) + 0.003f * (float)rnd.NextDouble();
                var ctr = new Vector3(p.x, wy - 0.0035f - len * 0.97f, p.z);
                mist.Ellipsoid(ctr, new Vector3(r * 1.25f, r * 0.85f, r), Quaternion.Euler(0, (float)rnd.NextDouble() * 180, 0), Color.white, Vector3.zero, 14, 10);
                if (i % 2 == 0) mist.Ellipsoid(ctr + Vector3.down * r * 0.6f + Path.Outward(s) * side * r * 0.5f, new Vector3(r, r * 0.7f, r * 0.8f) * 0.75f, Quaternion.identity, Color.white, Vector3.zero, 12, 8);
            }
            var mt = VK.MeshObj("Mist", fall, mist, "FeltWhite", false); mt.localPosition = Vector3.zero;
        }

        public static Mesh FallMesh(LevelLayout Lay, PathMap Path, Gate G, float baseY, double a, double b, int side)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            bool ok; (a, b, ok) = FallSpan(Lay, Path, G, baseY, a, b, side);
            int N = 28; float wy = baseY - 0.012f;   // 水面高度（和河面同高）
            for (int i = 0; i <= N; i++)
            {
                float fi = i / (float)N, c = (fi - 0.5f) * 2;
                // 水帘：宽度基本不收，底边是一道柔和的圆弧（中间长、两头略短），不会收成尖角
                float len = 0.11f * (1 - 0.32f * c * c * c * c) * (0.93f + 0.14f * IslandBuilder.Noise1(fi * 6, 61));
                float vAcc = 0; Vector3 prev = Vector3.zero;
                for (int j = 0; j < FallRows; j++)
                {
                    float d = j < 3 ? 0 : (j - 2) / (float)(FallRows - 3);   // 0 = 沿口，1 = 水帘底
                    double s = (a + b) / 2 + (b - a) / 2 * c * (1 - 0.1f * d);
                    float ue = IslandBuilder.EdgeU(Lay, s, side);
                    float uu; float y;
                    if (j == 0) { uu = ue - side * 0.008f; y = wy; }                                          // 接着河面（木框里侧）
                    else if (j == 1) { uu = ue + side * IslandBuilder.RimT * 0.45f; y = wy + 0.0006f; }       // 漫过木框顶，水面微微鼓起
                    else if (j == 2) { uu = ue + side * (IslandBuilder.RimT + 0.0018f); y = wy - 0.0035f; }    // 沿口圆弧往下弯
                    else { uu = ue + side * (IslandBuilder.RimT + 0.0018f); y = wy - 0.0035f - d * len; }
                    var p = Path.Pos(s, uu);
                    var o = Path.Outward(s) * side;
                    var q = new Vector3(p.x, y, p.z) + (j >= 3 ? o * (0.002f + d * d * 0.016f) : Vector3.zero);   // 水往外抛一点，越往下离崖越远
                    if (j > 0) vAcc += Vector3.Distance(q, prev); prev = q;
                    v.Add(q); uv.Add(new Vector2(fi, -vAcc * 10f));
                }
            }
            for (int i = 0; i < N; i++)
                for (int j = 0; j < FallRows - 1; j++)
                {
                    int k = i * FallRows + j, k2 = k + FallRows;
                    if (side > 0) tri.AddRange(new[] { k, k + 1, k2, k + 1, k2 + 1, k2 });
                    else tri.AddRange(new[] { k, k2, k + 1, k + 1, k2, k2 + 1 });
                }
            var m = new Mesh { name = "Fall" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public override IEnumerable<Handle> Handles() { if (log) yield return H("push", log.position + Vector3.up * 0.012f, 0.06f, log); }

        public override Vector3? BerryPos()
        {
            if (G.StonesBerry && stones.Count > 1)
            {
                // 踏脚石淹在水下（春夏水深）时浆果也藏着；秋天水退、石头露出来，浆果才在石头上出现
                float top = Root.parent.InverseTransformPoint(stones[1].position).y + 0.004f;
                return top > waterY + 0.001f ? stones[1].position + Vector3.up * 0.014f : (Vector3?)null;
            }
            if (G.LogBerry && log) return log.position + Vector3.up * (logR + 0.012f);
            return null;
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            // 换季都要有过程：水位慢慢涨落、冰从边上慢慢冻上 / 化开、水帘先冻住再收走、冰凌一根根长出来
            float target = se == Season.Spring ? baseY - 0.004f : se == Season.Summer ? baseY - 0.013f : se == Season.Autumn ? baseY - 0.027f : baseY - 0.012f;
            waterY = VK.Damp(waterY, target, 1.4f, dt);
            surf.localPosition = new Vector3(0, waterY, 0);
            bool winter = se == Season.Winter;
            iceV = VK.Damp(iceV, winter ? 1 : 0, 1.5f, dt);
            water.SetFloat("_Ice", iceV);
            flowV = VK.Damp(flowV, se == Season.Spring ? 0.9f : winter ? 0.03f : 0.35f, 1.2f, dt);
            water.SetFloat("_Flow", flowV);
            fallK = VK.Damp(fallK, winter && iceF > 0.7f ? 0 : 1, 1.1f, dt);   // 冰帘长到大半，水才停
            fallA = VK.Damp(fallA, se == Season.Autumn ? 0.35f : se == Season.Spring ? 0.9f : 0.75f, 1.2f, dt);
            for (int i = 0; i < falls.Count; i++)
            {
                VK.SetVisible(falls[i], fallK > 0.02f);
                fallMats[i].SetFloat("_Alpha", fallA * Mathf.Clamp01(fallK * 1.6f));
                fallMats[i].SetFloat("_Ice", 1 - fallK);
                falls[i].localScale = new Vector3(1, Mathf.Lerp(0.55f, 1, fallK), 1);
            }
            iceK = VK.Damp(iceK, winter ? 1 : 0, 1.0f, dt);
            Grower.Set(iceEdge, iceK);
            // 冰层：冬天从两岸往中间冻，冻满后冰棱、裂纹、积雪出现；开春从中间化开
            float iceT = winter ? 1 : 0;
            // 刺猬正踩着冰过河：冰冻得快一点（1.4/秒），冰的前沿始终跑在刺猬前面——刺猬只踩看得见的冰，不会走到还没冻上的水面
            bool hogOnIce = sim != null && sim.Hog.Mode == HogMode.Cross && sim.Hog.Next == G.Gi && sim.Hog.Method == "ice";
            float nf = Mathf.MoveTowards(Mathf.Max(0, iceF), iceT, dt * (winter ? (hogOnIce ? 1.4f : 0.55f) : 0.4f));
            if (Mathf.Abs(nf - iceF) > 0.004f || (nf != iceF && (nf == 0 || nf == 1))) { iceF = nf; if (iceF > 0.001f) RebuildIce(iceF); }
            VK.SetVisible(ice, iceF > 0.001f);
            Grower.Set(iceDeco, Mathf.Clamp01((iceF - 0.85f) / 0.15f));
            // 水帘冻成冰帘：从岸沿往下长（冰凌长满后水帘才消失）
            for (int i = 0; i < fallIce.Count; i++)
            {
                float k2 = Mathf.Clamp01(iceF * 1.3f);
                VK.SetVisible(fallIce[i], k2 > 0.01f);
                fallIce[i].localScale = new Vector3(1, Mathf.Max(0.001f, k2), 1);
            }
            if (log)
            {
                bool placed = st != null && (st.Log || st.LogT > 0);
                logK = VK.Damp(logK, placed ? 1 : 0, placed ? 3 : 1.5f, dt);
                // 推的过程中滑过水面（浮着、轻轻晃），到位后落在两岸上不再晃
                var p = Vector3.Lerp(logHomeP, logSlotP, logK);
                float mid = Mathf.Sin(Mathf.Clamp01(logK) * Mathf.PI);
                float floatY = Mathf.Max(waterY + logR * 0.7f, Mathf.Lerp(logHomeY, logSlotY, logK) - 0.01f);
                float y = Mathf.Lerp(Mathf.Lerp(logHomeY, logSlotY, logK), floatY, mid) + (winter ? 0 : Mathf.Sin(T * 2) * 0.0015f * mid);
                log.localPosition = new Vector3(p.x, y, p.z);
                log.localRotation = Quaternion.Slerp(logHomeR, logSlotR, logK);
            }
        }
    }

    // ───────── 藤蔓坎：一眼看得出“刺猬顺着它爬上去” ─────────
    //   三股粗藤从坎脚一丛根出发，贴着真实崖面（CliffPoint）爬到坎顶、再翻过坎沿铺一段；叶子大而密、平贴崖面。
    //   春天：嫩绿、短（只够矮坎，高坎上明显够不到顶）；夏天：深绿、爬满整面、开小白花；
    //   秋天：叶子变橙、一片片飘落；冬天：缩成干枯的短藤桩。季节之间一律慢慢长 / 缩 / 变色。
    //   刺猬沿中间那股（小路中线 u = 0）往上爬。
    public class VineView : GateView
    {
        class Strand { public Mesh mesh; public MeshRenderer r; public int full; public float lag; }
        class Leaf { public Transform t; public float at, size, drop, spin, press; public Vector3 pos, n; public Quaternion rot, flat; public bool drops, red; public Renderer[] rs; }
        readonly List<Strand> strands = new List<Strand>();
        readonly List<Leaf> leaves = new List<Leaf>();
        readonly List<(Transform t, float at)> flowers = new List<(Transform, float)>();
        readonly List<(Transform t, float at)> tendrils = new List<(Transform, float)>();
        MaterialPropertyBlock mpb;
        float grow = 1, reachSpring, leafK = 1, flowerK;
        Color stemCol, leafCol, leafRed;
        Vector3 tipPos;

        double SOf(Vector3 p) { float th = Mathf.Atan2(p.x, p.z); return (th - Path.Theta0) * Path.R; }

        protected override void Build()
        {
            var (at, foot, top) = Ledge();
            float h = top - foot;
            int dir = G.H > 0 ? -1 : 1;              // 低的一侧在 s 的哪边；往上爬 = 朝 -dir
            mpb = new MaterialPropertyBlock();
            var rnd = new System.Random(G.Gi * 131 + 7);
            float R() => (float)rnd.NextDouble();
            float[] us = { 0, -0.018f, 0.017f, -0.034f };   // 第 4 股在靠玩家的一侧
            var inward = -Path.Outward(at);                  // 指向玩家（玩家站在浮岛圆心）
            List<Vector3> mainPts = null; List<Vector3> mainN = null; float mainLen = 0;
            for (int si = 0; si < us.Length; si++)
            {
                float u0 = us[si], ph = R() * 6.28f, wig = si == 0 ? 0.0025f : 0.005f;
                var pts = new List<Vector3>(); var nrm = new List<Vector3>();
                const int climb = 18;
                for (int k = 0; k <= climb; k++)
                {
                    float t = k / (float)climb, uk = u0 + wig * Mathf.Sin(t * 7 + ph);
                    float y = foot + 0.0015f + (h - 0.0035f) * t;
                    var (p, n) = IslandBuilder.CliffPoint(Lay, Path, at, dir, uk, y);
                    pts.Add(p + n * 0.0064f); nrm.Add(n);
                }
                // 翻过坎沿，在坎顶铺一段
                var lip = pts[pts.Count - 1]; double sLip = SOf(lip);
                for (int k = 1; k <= 6; k++)
                {
                    double sk = sLip - dir * (0.004 + 0.0065 * k);
                    float uk = u0 + wig * Mathf.Sin(1.2f * k + ph);
                    var p = Path.Pos(sk, uk); p.y = IslandBuilder.TopY(Lay, Path, sk, uk, out _, out _) + 0.0035f;
                    pts.Add(p); nrm.Add(Vector3.up);
                }
                float len = 0; for (int i = 1; i < pts.Count; i++) len += Vector3.Distance(pts[i - 1], pts[i]);
                var mc = new MeshCombiner();
                mc.Tube(pts, si == 0 ? 0.0076f : 0.0056f, si == 0 ? 0.0046f : 0.0032f, 8, Color.white, pts[0]);
                var mesh = mc.ToMesh("VineStem" + si);
                var tr = VK.MeshWith("Stem" + si, Root, mesh, VK.Felt("Stem"), true);
                strands.Add(new Strand { mesh = mesh, r = tr.GetComponent<MeshRenderer>(), full = (int)mesh.GetIndexCount(0), lag = si == 0 ? 0 : 0.06f });
                if (si == 0) { mainPts = pts; mainN = nrm; mainLen = len; }
                // 叶子：沿藤每 1 厘米左右一片，左右互生，平贴崖面（叶尖斜朝上）
                float acc = 0; int side = si == 2 ? -1 : 1;
                for (int i = 1; i < pts.Count; i++)
                {
                    float seg = Vector3.Distance(pts[i - 1], pts[i]); acc += seg;
                    if (acc < 0.0072f) continue;
                    acc = 0; side = -side;
                    float along = 0; for (int j = 1; j <= i; j++) along += Vector3.Distance(pts[j - 1], pts[j]);
                    var n = nrm[i]; var dirUp = (pts[i] - pts[i - 1]).normalized;
                    var sideV = Vector3.Cross(n, dirUp).normalized * side;
                    // 坎面正对小路方向，玩家（站在圆心）看它永远是侧面：大部分叶子从岩壁上翘出来、叶面朝向玩家，侧面看是一排翘起的叶子；
                    // 少数平贴岩壁（从别的角度看也有叶子）
                    bool stickOut = n.y < 0.6f && R() < 0.7f;
                    Vector3 tip, faceN;
                    if (stickOut) { tip = (n * 0.8f + dirUp * 0.4f + sideV * 0.35f).normalized; faceN = (inward * 0.9f + dirUp * 0.2f).normalized; }
                    else { tip = (sideV * 0.92f + dirUp * 0.38f).normalized; faceN = n; }
                    var lf = VK.MeshWith("Leaf", Root, PropKit.IvyLeaf(), VK.Felt("Stem"), true);
                    var lp = pts[i] + (stickOut ? n * 0.003f + inward * 0.002f : sideV * 0.0055f + n * 0.0014f);
                    var rot = Quaternion.LookRotation(tip, faceN) * Quaternion.Euler(0, 0, (R() - 0.5f) * 25);
                    float size = (si == 0 ? 0.026f : 0.021f) * (0.85f + 0.3f * R());
                    var flat = Quaternion.LookRotation((sideV * 0.92f + dirUp * 0.38f).normalized, n);
                    leaves.Add(new Leaf { t = lf, at = along / len, size = size, pos = lp, n = n, rot = rot, flat = flat, drops = R() < 0.6f, red = R() < 0.3f, spin = R() * 360, rs = lf.GetComponentsInChildren<Renderer>() });
                }
            }
            // 坎脚的根丛：几片叶子贴地围着藤根
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2 + R();
                var (p0, n0) = IslandBuilder.CliffPoint(Lay, Path, at, dir, Mathf.Cos(a) * 0.02f, foot + 0.002f);
                var p = p0 + n0 * (0.008f + 0.008f * R()) + Path.Outward(at) * Mathf.Sin(a) * 0.01f; p.y = foot + 0.002f;
                var lf = VK.MeshWith("Leaf", Root, PropKit.IvyLeaf(), VK.Felt("Stem"), true);
                var tip = (n0 + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.6f); tip.y = 0.15f;
                leaves.Add(new Leaf { t = lf, at = 0.0f, size = 0.018f, pos = p, n = Vector3.up, rot = Quaternion.LookRotation(tip.normalized, Vector3.up), flat = Quaternion.LookRotation(tip.normalized, Vector3.up), drops = false, spin = 0, rs = lf.GetComponentsInChildren<Renderer>() });
            }
            // 夏天的小白花（沿中间那股）
            for (int i = 0; i < 7; i++)
            {
                float t = 0.15f + 0.8f * i / 6f;
                var p = PointAt(mainPts, t); var n = mainN[Mathf.Clamp(Mathf.RoundToInt(t * (mainN.Count - 1)), 0, mainN.Count - 1)];
                var mc = new MeshCombiner();
                var up = Vector3.Cross(n, Vector3.Cross(Vector3.up, n).sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, n).normalized : Vector3.right);
                var rot = Quaternion.LookRotation(up.sqrMagnitude > 1e-4f ? up : Vector3.forward, n);
                for (int k = 0; k < 5; k++) { var q = Quaternion.AngleAxis(k * 72, n) * (rot * Vector3.forward) * 0.0032f; mc.Ellipsoid(q, new Vector3(0.0022f, 0.0008f, 0.0032f), Quaternion.LookRotation(q.normalized, n), Color.white, Vector3.zero, 8, 4); }
                mc.Ellipsoid(n * 0.0008f, Vector3.one * 0.0015f, Quaternion.identity, VK.Hex("#f2c93a"), Vector3.zero, 8, 5);
                var f = VK.MeshObj("Blossom", Root, mc, "FeltWhite", false);
                f.localPosition = p + n * 0.003f + Vector3.Cross(n, Vector3.up).normalized * ((i % 2 == 0 ? 1 : -1) * 0.006f);
                flowers.Add((f, t));
            }
            // 卷须：从主藤侧面伸出的小螺旋，一看就是“会攀爬的藤”
            for (int i = 0; i < 5; i++)
            {
                float t = 0.22f + 0.13f * i;
                int idx = Mathf.Clamp(Mathf.RoundToInt(t * (mainPts.Count - 1)), 1, mainPts.Count - 1);
                var p0 = mainPts[idx]; var n = mainN[idx];
                var up = (mainPts[idx] - mainPts[idx - 1]).normalized;
                var side = Vector3.Cross(n, up).normalized * (i % 2 == 0 ? 1 : -1);
                var sp = new List<Vector3>();
                for (int k = 0; k <= 16; k++)
                {
                    float q = k / 16f, ang = q * Mathf.PI * 3.2f, rad = 0.0045f * (1 - 0.6f * q);
                    sp.Add(side * (0.003f + 0.008f * q) + (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * rad - side * rad + n * (0.002f + 0.003f * q));
                }
                var tm = new MeshCombiner(); tm.Tube(sp, 0.0011f, 0.0006f, 5, Color.white, Vector3.zero);
                var tr = VK.MeshObj("Tendril", Root, tm, "Stem"); tr.localPosition = p0;
                tendrils.Add((tr, t));
            }
            OutlineKit.Add(Root, OutlineKit.Leafy, 0.0007f);   // 深绿描边：在岩壁上把藤和叶的轮廓勾出来
            reachSpring = Mathf.Min(1, ((float)Levels.VineShort + 0.02f) / mainLen);
            tipPos = mainPts[mainPts.Count - 1] + Vector3.up * 0.012f;
            stemCol = VK.Hex("#3f7f2e"); leafCol = VK.Hex("#4f9238"); leafRed = leafCol;
        }

        static Vector3 PointAt(List<Vector3> pts, float t)
        {
            float f = Mathf.Clamp01(t) * (pts.Count - 1); int i = Mathf.Min(pts.Count - 2, (int)f);
            return Vector3.Lerp(pts[i], pts[i + 1], f - i);
        }

        public override Vector3? BerryPos() => G.VineBerry && grow > 0.6f ? Root.TransformPoint(tipPos) : (Vector3?)null;   // 藤长出来才有浆果（冬天枯了就藏起来）

        static Color CDamp(Color a, Color b, float k, float dt) => Color.Lerp(a, b, Mathf.Min(1, k * dt));

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            // 长度：春短、夏满、秋枯缩（够不到坎顶，和“秋天藤不能爬”的规则一致）、冬缩成干藤桩
            float target = se == Season.Spring ? reachSpring : se == Season.Summer ? 1 : se == Season.Autumn ? Mathf.Min(grow, reachSpring * 0.5f) : 0.12f;
            grow = Mathf.MoveTowards(grow, target, dt * 0.55f);
            leafK = VK.Damp(leafK, se == Season.Winter ? 0 : 1, 1.1f, dt);
            flowerK = VK.Damp(flowerK, se == Season.Summer ? 1 : 0, 1.2f, dt);
            stemCol = CDamp(stemCol, VK.Hex(se == Season.Spring ? "#7fae47" : se == Season.Summer ? "#5f7f34" : se == Season.Autumn ? "#8f7a3c" : "#8a6b4c"), 1.2f, dt);
            leafCol = CDamp(leafCol, VK.Hex(se == Season.Spring ? "#a6da66" : se == Season.Summer ? "#5fa83f" : se == Season.Autumn ? "#de8f35" : "#9b7a55"), 1.0f, dt);
            leafRed = CDamp(leafRed, VK.Hex(se == Season.Autumn ? "#c8552f" : se == Season.Spring ? "#a6da66" : se == Season.Summer ? "#5fa83f" : "#9b7a55"), 1.0f, dt);
            foreach (var sd in strands)
            {
                float g = Mathf.Clamp01(grow - sd.lag);
                int n = Mathf.Clamp(Mathf.FloorToInt(sd.full * g / 6f) * 6, 0, sd.full);
                var sm = sd.mesh.GetSubMesh(0);
                if (sm.indexCount != n) { sm.indexCount = n; sd.mesh.SetSubMesh(0, sm, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds); }
                sd.r.enabled = n > 0;
                sd.r.GetPropertyBlock(mpb); mpb.SetColor("_Color", stemCol); sd.r.SetPropertyBlock(mpb);
            }
            bool autumn = se == Season.Autumn;
            foreach (var l in leaves)
            {
                float k = Mathf.Clamp01((grow - l.at) / 0.08f) * leafK;
                // 秋天：一部分叶子松脱，打着旋飘落；回到别的季节、叶子重新长出来前把它“捡回”原位
                if (autumn && l.drops) l.drop = Mathf.MoveTowards(l.drop, 1, dt * 0.45f);
                else if (k < 0.02f) l.drop = 0;
                float d = l.drop, e = k * k * (3 - 2 * k) + 0.12f * Mathf.Sin(k * Mathf.PI);
                float sc = l.size * e * (1 - Mathf.Clamp01((d - 0.75f) / 0.25f));
                VK.SetVisible(l.t, sc > 0.01f);
                if (sc <= 0.01f) continue;
                l.t.localPosition = l.pos - Vector3.up * d * d * 0.07f + l.n * d * 0.018f + Path.Outward(G.At) * Mathf.Sin(d * 9 + l.spin) * 0.008f * d;
                // 刺猬爬过时，身边翘起来的叶子被压平、让开（不会穿过刺猬身体）
                float hd = GateView.HogActive ? Vector3.Distance(GateView.HogLocal, l.pos) : 9;
                l.press = Mathf.MoveTowards(l.press, hd < 0.06f ? 1 : 0, dt * 6);
                var baseRot = Quaternion.Slerp(l.rot, l.flat, l.press);
                l.t.localRotation = d > 0 ? Quaternion.AngleAxis(d * 540 + l.spin * d, Vector3.up) * baseRot * Quaternion.Euler(d * 60, 0, 0) : baseRot;
                l.t.localScale = Vector3.one * sc * (1 - 0.3f * l.press);
                var c = l.red ? leafRed : leafCol;
                foreach (var r in l.rs) { r.GetPropertyBlock(mpb); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb); }
            }
            foreach (var (f, t) in flowers) Grower.Set(f, flowerK * Mathf.Clamp01((grow - t) / 0.05f));
            foreach (var (tr, t) in tendrils)
            {
                Grower.Set(tr, Mathf.Clamp01((grow - t) / 0.06f));
                var r = tr.GetComponent<Renderer>(); if (r) { r.GetPropertyBlock(mpb); mpb.SetColor("_Color", stemCol); r.SetPropertyBlock(mpb); }
            }
        }
    }

    // ───────── 红果坡：秋天摇树，红果堆成斜坡；每堆一层，高坎要两堆；春天烂掉 ─────────
    public class AppleView : GateView
    {
        class Layer { public int K; public bool Overflow; public Transform Root, Body; public List<(Vector3 p, float delay, float spin)> Targets = new List<(Vector3, float, float)>(); public List<Vector3> Starts = new List<Vector3>(); public List<Transform> Fruits = new List<Transform>(); public string State = "off"; public float T; public Vector3 From; public int Landed; }
        Transform tree; TreeAnim treeA;
        float shakeT;
        readonly List<Layer> layers = new List<Layer>(); Layer overflow;
        (double at, float foot, float top) L;
        const float FruitW = 0.036f;
        public override IEnumerable<Transform> Supports() { foreach (var l in layers) if (l.Body && (l.State == "on" || (l.State == "falling" && l.Landed > l.Targets.Count / 2))) yield return l.Body; }   // 果堆一显出来就能踩（和画面一致）
        static float SlopeH(int c, float d) => Mathf.Max(0, c * (float)Levels.PileH - d * (float)Levels.PileH / (float)Levels.PileRun);
        const float MoundW = FruitW * 1.35f;
        /// <summary>圆润果堆的高度：中线是坡高，往两边像一堆东西一样塌下去（顶上比较平，刺猬走得稳）。</summary>
        static float MoundH(int c, float d, float u) { float q = Mathf.Clamp01(Mathf.Abs(u) / MoundW); return SlopeH(c, d) * Mathf.Sqrt(Mathf.Max(0, 1 - q * q * q * q)); }

        protected override void Build()
        {
            L = Ledge();
            tree = TreeKit.Make("TreeFruit", Root, 0.13f, out treeA);
            foreach (Transform c in tree.GetComponentsInChildren<Transform>(true)) if (c.name.Contains("Trunk")) OutlineKit.Add(c, OutlineKit.Cream);   // 能摇的树：树干描边
            VK.Place(tree, Path, L.at + 0.05, 0.05f);
            tree.localPosition = new Vector3(tree.localPosition.x, L.top, tree.localPosition.z);
            for (int k = 1; k <= G.N; k++) layers.Add(MakeLayer(k, false));
            overflow = MakeLayer(G.N + 1, true);
        }

        Layer MakeLayer(int k, bool over)
        {
            var l = new Layer { K = k, Overflow = over, Root = VK.Node(over ? "Overflow" : $"Pile{k}", Root) };
            int n = over ? 30 : 30 * (2 * k - 1);
            int seed = k * 977 + (over ? 7 : 0);
            float Rnd() { seed = (int)((seed * 16807L) % 2147483647); return seed / 2147483647f; }
            int guard = 0;
            while (l.Targets.Count < n && guard++ < 20000)
            {
                if (over)
                {
                    float dd = Rnd() * 0.03f, uu = (Rnd() * 2 - 1) * FruitW;
                    var pp = Path.Pos(L.at - dd, uu); pp.y = L.top + 0.007f;
                    l.Targets.Add((pp, Rnd() * 0.5f, Rnd() * 360)); continue;
                }
                float d = Rnd() * k * (float)Levels.PileRun;
                float u = (Rnd() * 2 - 1) * MoundW * 0.92f;
                float hi = MoundH(k, d, u), lo = MoundH(k - 1, d, u);
                if (hi <= lo + 0.002f) continue;
                var p = Path.Pos(L.at - d, u);
                float y = hi - 0.006f - (Rnd() < 0.85f ? Rnd() * 0.004f : Rnd() * (hi - lo));
                p.y = L.foot + Mathf.Max(0.005f, y);
                l.Targets.Add((p, Rnd() * 0.55f, Rnd() * 360));
            }
            // 每颗果子从树冠里的不同位置掉下来
            var crownC = Root.InverseTransformPoint(tree.TransformPoint(new Vector3(0, 0.11f, 0)));
            foreach (var tg in l.Targets)
            {
                l.Starts.Add(crownC + new Vector3((Rnd() - 0.5f) * 0.07f, (Rnd() - 0.5f) * 0.035f, (Rnd() - 0.5f) * 0.07f));
                var f = VK.Prop("RedFruit", l.Root);
                if (!f) f = VK.Ball("Fruit", l.Root, Vector3.zero, Vector3.one * 0.0085f, "RedFruit");
                l.Fruits.Add(f);
            }
            if (!over)
            {
                // 圆润的果堆实体（在果子下面，把缝隙填满；两边自然塌到地面，不是直上直下的楔块）
                var v = new List<Vector3>(); var tri = new List<int>();
                const int N = 10, M = 10;
                for (int i = 0; i <= N; i++)
                {
                    float d = i / (float)N * k * (float)Levels.PileRun;
                    for (int j = 0; j <= M; j++)
                    {
                        float u = Mathf.Lerp(-MoundW, MoundW, j / (float)M);
                        var p = Path.Pos(L.at - d, u);
                        v.Add(new Vector3(p.x, L.foot + Mathf.Max(0.0003f, MoundH(k, d, u) - 0.008f), p.z));
                    }
                }
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < M; j++)
                    {
                        int a = i * (M + 1) + j, b = a + M + 1;
                        tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                    }
                var m = new Mesh { name = "PileBody" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals();
                if (m.normals[(N / 2) * (M + 1) + M / 2].y < 0) { tri.Reverse(); m.SetTriangles(tri, 0); m.RecalculateNormals(); }
                m.RecalculateBounds();
                l.Body = VK.MeshWith("Body", l.Root, m, VK.Felt("RedFruit"), false);
            }
            SetLayer(l, 0);
            return l;
        }

        void SetLayer(Layer l, float dt)
        {
            l.T += dt;
            int landed = 0; const float fallDur = 0.62f;
            var outward = Path.Outward(L.at);
            for (int i = 0; i < l.Targets.Count; i++)
            {
                var (p0, delay, spin) = l.Targets[i];
                var f = l.Fruits[i];
                float s = 1; var P = p0;
                if (l.State == "falling")
                {
                    // 从树冠里脱落：先被摇得往外一抛，然后按重力加速落到果堆上，弹一下、滚到位
                    var st0 = i < l.Starts.Count ? l.Starts[i] : l.From;
                    float tt = (l.T - delay * 1.2f) / fallDur;   // 最晚一颗 0.55×1.2+0.62×1.35≈1.5 秒落稳，早于逻辑的 Tune.AppleFall（1.6 秒），刺猬不会踩到还没落好的果堆
                    if (tt <= 0) { P = st0; s = 0.001f; }
                    else if (tt >= 1.35f) { landed++; }
                    else if (tt < 1)
                    {
                        var hor = Vector3.Lerp(st0, p0, Mathf.SmoothStep(0, 1, Mathf.Min(1, tt * 1.15f)));
                        float vy0 = 0.03f;                               // 往上一抛的初速度（相对）
                        float y = st0.y + vy0 * tt - (st0.y + vy0 - p0.y) * tt * tt;   // 二次曲线：t=1 时正好落到目标高度
                        P = new Vector3(hor.x, y, hor.z);
                        s = Mathf.Min(1, tt * 6);
                    }
                    else { float b = (tt - 1) / 0.35f; P = p0 + Vector3.up * Mathf.Sin(b * Mathf.PI) * 0.007f * (1 - b); }
                }
                else if (l.State == "rot") s = Mathf.Max(0.001f, 1 - l.T * 0.9f);
                else if (l.State == "away")
                {
                    float tt = l.T - delay * 0.4f;
                    P = p0 + outward * Mathf.Max(0, tt) * 0.16f;
                    P.y -= Mathf.Pow(Mathf.Max(0, tt - 0.3f), 2) * 1.4f;
                    if (tt > 1.2f) s = 0.001f;
                }
                f.localPosition = P; f.localRotation = Quaternion.Euler(spin, spin * 2, 0); f.localScale = Vector3.one * s;
                VK.SetVisible(f, l.State != "off");
            }
            l.Landed = landed;
            if (l.State == "falling" && landed == l.Targets.Count) l.State = l.Overflow ? "away" : "on";
            if (l.State == "away" && l.T > 1.8f) l.State = "off";
            if (l.State == "rot" && l.T > 1.1f) l.State = "off";
            if (l.Body) VK.SetVisible(l.Body, l.State == "on" || (l.State == "falling" && landed > l.Targets.Count / 2) || (l.State == "rot" && l.T < 0.8f));
        }

        public override Vector3? BerryPos() => G.TreeBerry ? tree.TransformPoint(new Vector3(-0.022f, 0.1f, 0.03f)) : (Vector3?)null;
        public override IEnumerable<Handle> Handles() { yield return H("shake", tree.position + Vector3.up * 0.11f, 0.065f, tree); }

        public override void OnEvent(SimEvent e)
        {
            if (e.Type == "appleDrop")
            {
                shakeT = 0.6f;
                var next = layers.Find(x => x.State == "off") ?? overflow;
                next.State = "falling"; next.T = 0; next.From = Root.InverseTransformPoint(tree.TransformPoint(new Vector3(0, 0.12f, 0)));
            }
            if (e.Type == "shake" || e.Type == "treeBerry") shakeT = 0.6f;
            if (e.Type == "rot") foreach (var l in layers) if (l.State != "off") { l.State = "rot"; l.T = 0; }
        }

        /// <summary>编辑器预览 / 读档：直接摆出 n 堆。</summary>
        public void SnapPiles(int n) { for (int i = 0; i < layers.Count; i++) { layers[i].State = i < n ? "on" : "off"; layers[i].T = 0; SetLayer(layers[i], 0); } }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            TreeKit.Season(treeA, se, st != null && st.Ripe, dt);
            if (shakeT > 0)
            {
                shakeT -= dt;
                tree.localRotation = Path.Rot(L.at + 0.05) * Quaternion.Euler(Mathf.Cos(shakeT * 33) * 3 * shakeT, 0, Mathf.Sin(shakeT * 40) * 5 * shakeT);
            }
            foreach (var l in layers) if (l.State != "off" && l.State != "on") SetLayer(l, dt);
            if (overflow.State != "off") SetLayer(overflow, dt);
        }
    }

    // ───────── 树：P2 树干 + 程序化树冠（叶 / 花 / 果分开，四季慢慢变：花一朵朵开、果一颗颗挂上、叶子落光再长） ─────────
    public class TreeAnim { public Transform canopy, blossoms, fruits; public float canopyK = 1, blossomK, fruitK; }

    public static class TreeKit
    {
        /// <summary>优先用“Tree_Trunk + Canopy_xxx”，没有就用旧的 Blender 树（子物体名 Tree_Canopy / Tree_Blossom / Tree_Fruits）。</summary>
        public static Transform Make(string kind, Transform parent, float height, out TreeAnim anim)
        {
            var root = VK.Node(kind, parent);
            anim = new TreeAnim();
            var trunk = VK.Prop("Tree_Trunk", root);
            var crown = VK.Prop(kind == "TreeFruit" ? "Canopy_Fruit" : "Canopy_Leaf", root);
            if (trunk && crown)
            {
                PropFit.Height(trunk, height);
                crown.localScale = trunk.localScale;
            }
            else
            {
                if (trunk) Object.DestroyImmediate(trunk.gameObject);
                if (crown) Object.DestroyImmediate(crown.gameObject);
                crown = VK.Prop(kind, root);
                if (crown) PropFit.Height(crown, height * 1.3f);
            }
            if (crown)
                foreach (Transform c in crown.GetComponentsInChildren<Transform>(true))
                {
                    if (c.name.Contains("Canopy") || c.name.Contains("Leaves")) anim.canopy = c;
                    else if (c.name.Contains("Blossom")) anim.blossoms = c;
                    else if (c.name.Contains("Fruit")) anim.fruits = c;
                }
            return root;
        }

        public static void Season(TreeAnim a, Season se, bool ripe, float dt)
        {
            a.canopyK = VK.Damp(a.canopyK, se == Siji.Logic.Season.Winter ? 0 : 1, 1.2f, dt);
            // 新树的叶子由着色器跟着换季波纹一片片缩放（Tree_Leaves）；旧的整团树冠才在这里慢慢缩
            if (a.canopy && !a.canopy.name.Contains("Leaves")) Grower.Set(a.canopy, a.canopyK);
            a.blossomK = VK.Damp(a.blossomK, se == Siji.Logic.Season.Spring ? 1 : 0, 1.3f, dt);
            Grower.Set(a.blossoms, a.blossomK);
            a.fruitK = VK.Damp(a.fruitK, ripe ? 1 : 0, 1.3f, dt);
            Grower.Set(a.fruits, a.fruitK);
        }
    }

    // ───────── 蜂巢：夏天一群蜜蜂绕着小路飞，刺猬不敢过；其他季节躲在巢里 ─────────
    public class BeesView : GateView
    {
        // 夏天：蜂群在蜂巢前横着小路结成一道“蜂墙”，绕 8 字来回巡逻，刺猬靠近时往它那边冲；
        // 春 / 秋：三四只在巢口慢慢绕（看得出蜂巢里有蜂）；冬天全躲进巢里。
        Transform hive; Vector3 center, home;
        readonly List<(Transform t, float ph, float r, float sp)> bees = new List<(Transform, float, float, float)>();
        float k, idle, agit;

        protected override void Build()
        {
            double sm = (G.S0 + G.S1) / 2;
            center = Path.Pos(sm, 0) + Vector3.up * 0.045f;
            hive = VK.Prop("Beehive", Root);
            if (!hive) hive = VK.Ball("Hive", Root, Vector3.zero, new Vector3(0.02f, 0.025f, 0.02f), "BeeYellow");
            VK.Place(hive, Path, sm + 0.01, Width(sm) * 0.33f, 0, 90);   // 巢口朝小路
            home = hive.localPosition + Vector3.up * 0.03f - Path.Outward(sm) * 0.035f;
            for (int i = 0; i < 16; i++)
            {
                var b = VK.Prop("Bee", Root);
                if (!b) b = VK.Ball("Bee", Root, Vector3.zero, new Vector3(0.009f, 0.007f, 0.007f), "BeeYellow");
                else PropFit.Height(b, 0.018f);
                bees.Add((b, i * 1.7f, 0.02f + (i % 4) * 0.011f, 2.2f + (i % 3) * 0.8f));
            }
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            k = VK.Damp(k, se == Season.Summer ? 1 : 0, 2.5f, dt);
            idle = VK.Damp(idle, se == Season.Spring || se == Season.Autumn ? 1 : 0, 2f, dt);
            double sm = (G.S0 + G.S1) / 2;
            var tan = Path.Tangent(sm); var o = Path.Outward(sm);
            // 刺猬走近（被拦在前面）时蜂群激动起来、往它那边压过去
            float near = sim != null && sim.Hog.Next == G.Gi && se == Season.Summer ? Mathf.Clamp01(1 - (float)((G.S0 - sim.Hog.S) / 0.2)) : 0;
            agit = VK.Damp(agit, near, 3, dt);
            var front = center - tan * agit * 0.035f;
            for (int i = 0; i < bees.Count; i++)
            {
                var (b, ph, r, sp) = bees[i];
                float a = T * sp * (1 + agit * 0.6f) + ph;
                // 夏天：8 字巡逻，横跨整条小路（沿 Outward 方向拉开），前后有点厚度
                var swarm = front + o * Mathf.Sin(a) * (0.045f + r) + tan * Mathf.Sin(a * 2) * r * 0.5f + Vector3.up * (Mathf.Sin(a * 1.3f + i) * 0.018f);
                if (i % 5 == 0) swarm += -tan * Mathf.Max(0, Mathf.Sin(T * 3 + i)) * 0.03f * (0.4f + agit);   // 时不时有一只朝来路冲一下
                // 春秋：巢口附近慢慢绕的几只
                var lazy = home + o * Mathf.Cos(a * 0.5f) * 0.018f + tan * Mathf.Sin(a * 0.5f) * 0.018f + Vector3.up * Mathf.Sin(a * 0.7f) * 0.008f;
                var p = Vector3.Lerp(home, swarm, k);
                bool lazyOne = i < 4;
                if (lazyOne) p = Vector3.Lerp(p, lazy, idle * (1 - k));
                var prev = b.localPosition;
                b.localPosition = p;
                var vel = p - prev; vel.y *= 0.3f;
                if (vel.sqrMagnitude > 1e-9f) b.localRotation = Quaternion.Slerp(b.localRotation, Quaternion.LookRotation(vel.normalized, Vector3.up), Mathf.Min(1, dt * 12));
                float vis = Mathf.Max(k, lazyOne ? idle : 0);
                VK.SetVisible(b, vis > 0.05f);
                b.localScale = Vector3.one * Mathf.Clamp01(vis * 1.5f) * BeeScale(b);
            }
        }

        readonly Dictionary<Transform, float> beeS = new Dictionary<Transform, float>();
        float BeeScale(Transform b) { if (!beeS.TryGetValue(b, out var v)) { v = b.localScale.x; beeS[b] = v; } return v; }
    }

    // ───────── 风车吊桥：秋风把吊桥放下；其他季节捏一下风车或张手扇风，撑 FanTime（5）秒 ─────────
    public class BridgeView : GateView
    {
        Transform mill, sails, hub, hinge, deck; float angle = 75, spin, deckTilt;
        public override IEnumerable<Transform> Supports() { if (angle < 4) yield return deck; }

        public override IEnumerable<Handle> Handles() { if (mill) yield return H("fan", mill.position + Vector3.up * 0.07f, 0.17f, mill); }

        protected override void Build()
        {
            float y = BaseY(G.S0);
            mill = VK.Prop("Windmill_Body", Root);
            if (!mill) mill = VK.Ball("Mill", Root, Vector3.zero, new Vector3(0.02f, 0.06f, 0.02f), "FeltCream");
            else PropFit.Height(mill, 0.15f);
            VK.Place(mill, Path, G.S0 - 0.03, 0.125f, 0, -90);   // 正面（门）朝玩家；离路中线 12.5 厘米（刺猬停在旁边等吊桥时不贴着风车叶）
            mill.localPosition = new Vector3(mill.localPosition.x, y, mill.localPosition.z);
            var mb = PropFit.LocalBounds(mill);
            OutlineKit.Add(mill, OutlineKit.Cream);
            // 风车叶片：挂在塔身朝玩家一侧、约 3/4 高处的轮毂上；叶片绕自己真正的转轴转（模型最薄的那个方向，P2 叶片是本地 X）
            var inward = -Path.Outward(G.S0 - 0.03);
            hub = VK.Node("Hub", Root);
            hub.localPosition = new Vector3(mill.localPosition.x, y + mb.size.y * 0.72f, mill.localPosition.z) + inward * (mb.size.x * 0.5f + 0.008f);
            hub.localRotation = Quaternion.LookRotation(inward, Vector3.up);
            sails = VK.Prop("WindmillSails", hub);
            if (!sails) { sails = VK.Node("Sails", hub); }
            else
            {
                PropFit.Height(sails, 0.11f);
                // 找模型自己的最薄轴，转到轮毂的前方（叶片平面正对玩家）
                var mf = sails.GetComponentInChildren<MeshFilter>();
                var bb = mf ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
                var thin = bb.size.x <= bb.size.y && bb.size.x <= bb.size.z ? Vector3.right : bb.size.y <= bb.size.z ? Vector3.up : Vector3.forward;
                var thinInSails = sails.InverseTransformDirection(mf ? mf.transform.TransformDirection(thin) : thin);
                sails.localRotation = Quaternion.FromToRotation(thinInSails, Vector3.forward);
                // 轮毂中心对准叶片的中心
                var cW = mf ? mf.transform.TransformPoint(bb.center) : sails.position;
                sails.localPosition -= hub.InverseTransformPoint(cW);
            }
            OutlineKit.Add(sails, OutlineKit.Cream);
            // 吊桥：铰链在近岸崖边（浮岛在缺口前 4.5 厘米处断开），放下时桥板搭在两岸上——近端压在近岸上、远端落在对岸上，桥板顶面高出地面一点点（盖过崖沿的苔团）
            double hingeS = G.S0 + 0.025, farS = G.S1 - 0.015;
            float yNear = IslandBuilder.TopY(Lay, Path, hingeS, 0, out _, out _), yFar = IslandBuilder.TopY(Lay, Path, farS, 0, out _, out _);
            var pN = Path.Pos(hingeS); var pF = Path.Pos(farS);
            float span = Vector2.Distance(new Vector2(pN.x, pN.z), new Vector2(pF.x, pF.z));
            deckTilt = Mathf.Atan2(yNear - yFar, span) * Mathf.Rad2Deg;      // 两岸不一样高时桥板微微倾斜，两头都落在地上
            hinge = VK.Node("Hinge", Root);
            VK.Place(hinge, Path, hingeS);
            hinge.localPosition = new Vector3(hinge.localPosition.x, yNear + 0.004f, hinge.localPosition.z);
            deck = VK.Prop("Bridge", hinge);
            if (deck)
            {
                PropFit.AlongZ(deck, span);
                var b = PropFit.LocalBounds(deck);
                deck.localPosition = new Vector3(-b.center.x, -b.min.y - 0.004f, -b.min.z);   // 桥板底面贴着铰链下方的地面
            }
            else
            {
                deck = VK.Node("Deck", hinge);
                var mc = new MeshCombiner();
                for (int i = 0; i < 6; i++) mc.Ellipsoid(new Vector3(0, 0, (i + 0.5f) * span / 6), new Vector3(0.035f, 0.003f, span / 12 - 0.001f), Quaternion.identity, Color.white, Vector3.zero, 8, 4);
                VK.MeshObj("Planks", deck, mc, "Wood");
            }
        }

        public override Vector3? BerryPos() => G.FanBerry ? Root.TransformPoint(Path.Pos((G.S0 + G.S1) / 2) + Vector3.up * 0.03f) : (Vector3?)null;

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            bool down = se == Season.Autumn || (st != null && st.FanT > 0) || (sim != null && sim.Hog.Mode == HogMode.Cross && sim.Hog.Next == G.Gi);   // 刺猬正在桥上：桥一直放着，过完才收
            angle = VK.Damp(angle, down ? 0 : 75, down ? 5 : 2.5f, dt);
            var pa = Path.Pos(G.S0 + 0.025); var pb = Path.Pos(G.S1 - 0.015); var chord = pb - pa; chord.y = 0;
            hinge.localRotation = Quaternion.LookRotation(chord.normalized, Vector3.up) * Quaternion.Euler(deckTilt - angle, 0, 0);
            // 桥放着就让风车转着（包括刺猬正在过桥、季节已经换走的时候）：桥是风车带下来的，风车停了桥还放着看着不对
            float spd = se == Season.Autumn ? 5 : st != null && st.FanT > 0 ? 8 : down ? 3.5f : 0.25f;
            spin = VK.Damp(spin, spd, 3, dt);
            hub.localRotation *= Quaternion.Euler(0, 0, spin * dt * Mathf.Rad2Deg);   // 绕轮毂前方（叶片的转轴）转
        }
    }

    // ───────── 花朵电梯：春天伸手拉开花苞，刺猬站上去；夏天长到坎顶 ─────────
    public class FlowerView : GateView
    {
        Transform fl, stem, head, bud, petals, bridge; MeshRenderer stemR; MaterialPropertyBlock mpb;
        float h = 0.03f, open, hmax, budK = 1, bridgeK; Vector3 basePos, budS, petalS; Color stemC = new Color(0.44f, 0.68f, 0.24f);
        public double StandS => G.At - 0.068;   // 离坎足够远：刺猬朝前站在花台上，鼻尖碰不到崖
        float lean, leanMax, platOff = 0.011f;
        /// <summary>花台此刻所在的小路位置（长到顶时花茎朝坎沿弯过去，花台搭上坎沿）。</summary>
        public double HeadS => StandS + h * Mathf.Sin(lean);
        public override IEnumerable<Transform> Obstacles() { if (open > 0.97f) yield return petals; if (bridgeK > 0.97f) yield return bridge; }
        public override IEnumerable<Transform> Supports() { if (open > 0.97f && h > hmax * 0.9f) yield return petals; if (bridgeK > 0.97f) yield return bridge; }   // 长到顶的花台：刺猬从花瓣上、踩着搭到坎沿的叶子走到坎顶

        public override IEnumerable<Handle> Handles() { var t = bud ? bud : head; if (t) yield return H("pull", t.position, 0.05f, t); }

        protected override void Build()
        {
            var (at, foot, top) = Ledge();
            hmax = top - foot;
            leanMax = 0;   // 花茎笔直往上长（不再朝坎沿弯，看起来像被推倒）；长到顶时花台边缘离崖约 2 厘米，刺猬一步就迈上坎顶
            basePos = Path.Pos(at - 0.068, 0); basePos.y = foot;
            fl = VK.Node("Flower", Root); fl.localPosition = basePos; fl.localRotation = Path.Rot(at);
            var mc = new MeshCombiner();
            mc.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, 0.5f, 0), Vector3.up }, 0.0045f, 0.0038f, 8, Color.white, Vector3.zero);
            stem = VK.MeshObj("Stem", fl, mc, "Stem");
            stemR = stem.GetComponent<MeshRenderer>(); mpb = new MaterialPropertyBlock();
            head = VK.Node("Head", fl);
            bud = VK.Prop("FlowerBud", head);
            if (!bud) bud = VK.Ball("Bud", head, new Vector3(0, 0.012f, 0), new Vector3(0.013f, 0.02f, 0.013f), "Petal");
            else PropFit.Height(bud, 0.034f);
            petals = VK.Prop("FlowerPlatform", head);
            if (!petals) { petals = VK.Node("Petals", head); var pm = new MeshCombiner(); for (int i = 0; i < 8; i++) { float a = i / 8f * 360; pm.Ellipsoid(Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.022f), new Vector3(0.012f, 0.004f, 0.022f), Quaternion.Euler(0, a, 0), Color.white, Vector3.zero, 10, 6); } VK.MeshObj("P", petals, pm, "Petal"); }
            else { var b = PropFit.LocalBounds(petals); petals.localScale *= 0.095f / Mathf.Max(b.size.x, b.size.z); }   // 花台够大，刺猬能舒服地坐进去
            budS = bud.localScale; petalS = petals.localScale;
            // 搭桥的叶子：长到顶时从花台朝坎沿伸出一片，盖住花台边和崖之间约 2 厘米的缝（刺猬踩着它上坎，脚不会悬空）
            {
                var mcB = new MeshCombiner();
                mcB.Ellipsoid(Vector3.zero, new Vector3(0.017f, 0.0035f, 0.025f), Quaternion.identity, Color.white, Vector3.zero, 16, 8);
                mcB.Ellipsoid(new Vector3(0, 0.0034f, 0), new Vector3(0.0012f, 0.0006f, 0.022f), Quaternion.identity, VK.Hex("#cfe6a8"), Vector3.zero, 6, 4);   // 叶脉
                bridge = VK.MeshObj("Bridge", head, mcB, "Stem");
                bridge.gameObject.SetActive(false);
            }
            // 实测花台表面比花头高多少（取刺猬脚下一圈里最高的点）：临时加碰撞体打几根射线
            {
                var tmp = new List<MeshCollider>();
                foreach (var mf in petals.GetComponentsInChildren<MeshFilter>()) { if (mf.name.StartsWith("LOD") && !mf.name.StartsWith("LOD0")) continue; if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue; var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; tmp.Add(c); }
                Physics.SyncTransforms();
                float best = -1;
                foreach (var o in new[] { Vector2.zero, new Vector2(0.012f, 0), new Vector2(-0.012f, 0), new Vector2(0, 0.012f), new Vector2(0, -0.012f) })
                {
                    var from = head.position + head.right * o.x + head.forward * o.y + Vector3.up * 0.2f;
                    foreach (var c in tmp) if (c.Raycast(new Ray(from, Vector3.down), out var hit, 0.4f)) best = Mathf.Max(best, hit.point.y - head.position.y);
                }
                if (best > -1) platOff = best / Mathf.Max(1e-4f, Root.lossyScale.y) + 0.001f;
                foreach (var c in tmp) Object.DestroyImmediate(c);
            }
            OutlineKit.Add(bud, OutlineKit.Cream);
            // 花苞上一颗露珠
            var dew = VK.Ball("Dew", bud, Vector3.zero, Vector3.one * 0.0022f, "Ice");
            dew.position = bud.position + Vector3.up * 0.022f + Path.Outward(at) * -0.009f;
            dew.localScale = Vector3.one / Mathf.Max(1e-4f, bud.lossyScale.x);
            foreach (int sx in new[] { -1, 1 })
            {
                var lf = VK.Prop("VineLeaf", fl);
                if (!lf) lf = VK.Ball("Leaf", fl, Vector3.zero, new Vector3(0.016f, 0.003f, 0.007f), "Stem");
                lf.localPosition = new Vector3(sx * 0.006f, 0.008f, 0); lf.localRotation = Quaternion.Euler(-20, sx * 90, 0); lf.localScale = Vector3.one * 1.3f;
            }
        }

        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        public float PlatformY => basePos.y + h * Mathf.Cos(lean) + platOff;   // 站在花台表面上（platOff 建好时从花台模型上实测）

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            bool tall = st != null && st.Tall, isOpen = st != null && (st.Open || st.Tall);
            float hTop = hmax - platOff + 0.008f;   // 长到顶：花台表面比坎顶高一点，刺猬往下迈一小步上坎（齐平时身体会压进花瓣和坎沿）
            float target = tall ? hTop : isOpen ? 0.03f : se == Season.Winter ? 0.004f : 0.03f;   // 开花时保持花苞的高度，之后只往上长、不缩回
            bool riding = sim != null && sim.Hog.Next == G.Gi && sim.Hog.Mode == HogMode.Lift;
            if (riding) h = Mathf.Max(h, Mathf.Lerp(0.03f, hTop, Smooth01((float)sim.Hog.Prog))); else h = VK.Damp(h, target, 2.5f, dt);
            open = VK.Damp(open, isOpen ? 1 : 0, 3, dt);
            // 长到顶的过程中花茎慢慢朝坎沿弯过去；花缩回去时再直起来
            lean = Mathf.Lerp(lean, tall ? leanMax * Mathf.Clamp01(h / Mathf.Max(0.01f, hmax)) : 0, Mathf.Min(1, dt * 4));
            fl.localRotation = Path.Rot(G.At) * Quaternion.Euler(lean * Mathf.Rad2Deg, 0, 0);
            head.localPosition = new Vector3(0, h, 0);
            head.localRotation = Quaternion.Euler(-lean * Mathf.Rad2Deg, 0, 0);   // 花茎弯、花台保持水平（刺猬站得稳）
            stem.localScale = new Vector3(1, Mathf.Max(0.002f, h), 1);
            // 花苞：冬天缩小埋进雪里；拉开时慢慢收拢消失、花瓣同时一片片展开
            budK = VK.Damp(budK, se == Season.Winter ? 0.6f : 1, 1.2f, dt);
            float bk = budK * Mathf.Clamp01(1 - open * 1.4f);
            VK.SetVisible(bud, bk > 0.01f);
            bud.localScale = budS * Mathf.Max(0.001f, bk);
            VK.SetVisible(petals, open > 0.02f);
            petals.localScale = petalS * Mathf.Max(0.02f, open * open * (3 - 2 * open) + 0.1f * Mathf.Sin(open * Mathf.PI));
            // 搭桥叶：花快长到顶时伸出来（从花台底下往坎沿方向长），花缩回时收起
            bridgeK = VK.Damp(bridgeK, tall && open > 0.9f && h > hmax * 0.72f ? 1 : 0, 6, dt);   // 花台升到四分之三就开始伸，刺猬迈步前已经搭好
            if (bridgeK > 0.995f) bridgeK = 1;
            bool bOn = bridgeK > 0.01f;
            if (bridge.gameObject.activeSelf != bOn) bridge.gameObject.SetActive(bOn);
            if (bOn)
            {
                // 叶面从花台面（platOff）略低处斜向下搭到坎顶（比花台面低 8 毫米），伸出的长度随 bridgeK 变化
                float k = bridgeK * bridgeK * (3 - 2 * bridgeK);
                bridge.localRotation = Quaternion.Euler(12, 0, 0);
                bridge.localPosition = new Vector3(0, platOff - 0.008f + 0.004f * (1 - k), Mathf.Lerp(0.03f, 0.056f, k));
                bridge.localScale = new Vector3(Mathf.Lerp(0.5f, 1, k), 1, Mathf.Max(0.05f, k));
            }
            stemC = Color.Lerp(stemC, se == Season.Autumn ? VK.Hex("#a08a50") : VK.Hex("#6fae3e"), Mathf.Min(1, dt * 1.2f));
            stemR.GetPropertyBlock(mpb); mpb.SetColor("_Color", stemC); stemR.SetPropertyBlock(mpb);
        }
    }
}
