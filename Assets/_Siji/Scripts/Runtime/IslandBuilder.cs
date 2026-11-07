// 环绕浮岛：按关卡布局程序化生成毛毡浮岛。
//   · 岛面（草地材质，跟着四季换色、冬天积雪）+ 圆润的毛毡包边 + 土层侧面 + 凹凸的岛底
//   · 谜题点处加宽；河道 / 急流下凹成横沟；雪球坑是路中间的圆坑；吊桥、枯树、深谷、蒲公英崖处断开
//   · 岛面装饰（草丛、春花、夏花、落叶、雪团、卵石、小蘑菇）按季节长出 / 缩回；岛底挂根须
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public static class IslandBuilder
    {
        public const float BaseW = 0.17f, GateW = 0.2f;

        // ───────── 噪声 ─────────
        static float Hash(float n) { float x = Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f; return x - Mathf.Floor(x); }
        public static float Noise1(float x, float seed = 0)
        {
            float i = Mathf.Floor(x), f = x - i;
            float a = Hash(i + seed * 57), b = Hash(i + 1 + seed * 57);
            float t = f * f * (3 - 2 * f);
            return a + (b - a) * t;
        }

        // ───────── 形状函数 ─────────
        public static float WidthAt(LevelLayout lay, double sd)
        {
            float s = (float)sd;
            float w = BaseW + 0.025f * (Noise1(s * 3.1f, 2) - 0.5f);
            foreach (var g in lay.Gates)
            {
                float c = (float)(g.S0 + g.S1) / 2, d = (s - c) / 0.17f;
                w += GateW * Mathf.Exp(-d * d);
            }
            // 小场景处岛面加宽（放果园、树林、石头园）
            foreach (var v in Vignettes(lay)) { float d = (s - (float)v.s) / 0.11f; w += 0.12f * Mathf.Exp(-d * d); }
            float dh = (s - (float)lay.L) / 0.2f; w += 0.16f * Mathf.Exp(-dh * dh);
            float d0 = s / 0.16f; w += 0.08f * Mathf.Exp(-d0 * d0);
            return w;
        }

        public static bool IsGap(GateType t) => t == GateType.Bridge || t == GateType.Tree || t == GateType.Geese || t == GateType.Dande || t == GateType.Swing;
        /// <summary>岛面上挖出水道的谜题点（小河、急流、乌龟渡口、荷叶塘）。</summary>
        public static bool IsWater(GateType t) => t == GateType.River || t == GateType.Dam || t == GateType.Turtle || t == GateType.Lily;

        /// <summary>小河在平面上弯一弯：河道中线随横向 u 在 s 方向上偏移（小路中线 u=0 处不偏，踏脚石 / 木头位置不变）。</summary>
        public static float RiverShift(LevelLayout lay, double sd, float u)
        {
            foreach (var g in lay.Gates)
            {
                if (!IsWater(g.Type)) continue;
                if (sd < g.S0 - 0.06 || sd > g.S1 + 0.06) continue;
                float hw = WidthAt(lay, (g.S0 + g.S1) / 2) * 0.5f;
                float q = Mathf.Clamp(u / hw, -1.2f, 1.2f);
                float amp = g.Type == GateType.Dam ? 0.022f : 0.03f;
                return amp * Mathf.Sin(q * 2.2f) + 0.008f * q * q * (g.Gi % 2 == 0 ? 1 : -1);
            }
            return 0;
        }

        /// <summary>岛缘（木框内侧）的横向位置：side = 1 外侧，-1 内侧（谜题点 / 河道处不收圆角时的值）。</summary>
        public static float EdgeU(LevelLayout lay, double s, int side) => side * WidthAt(lay, s) * (0.5f + 0.1f * (Noise1((float)s * 7, side > 0 ? 9 : 5) - 0.5f));

        public static float RiverDip(LevelLayout lay, double sd, float u = 0)
        {
            float d = 0;
            foreach (var g in lay.Gates)
            {
                if (!IsWater(g.Type)) continue;
                double x = sd - RiverShift(lay, sd, u);
                // 河宽沿 u 微微变化（宽窄相间的河湾）
                double pad = 0.015 + 0.008 * System.Math.Sin(u * 60 + g.Gi);
                double a = g.S0 + pad, b = g.S1 - pad;
                if (x <= a || x >= b) continue;
                float t = (float)((x - a) / (b - a));
                // 河道不切穿岛边：靠近岛缘时河床慢慢收浅到岸高，两头是圆润的河岸（不露截面、不需要瀑布）
                float edge = Mathf.Abs(EdgeU(lay, sd, u >= 0 ? 1 : -1));
                float end = Mathf.Clamp01((edge - 0.016f - Mathf.Abs(u)) / 0.034f);
                end = end * end * (3 - 2 * end);
                d = Mathf.Max(d, Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.6f) * 0.034f * end);
            }
            return d;
        }

        public static float PitDip(LevelLayout lay, double sd, float uu)
        {
            float d = 0;
            foreach (var g in lay.Gates)
            {
                if (g.Type != GateType.Pit) continue;
                float c = (float)(g.S0 + g.S1) / 2, r = (float)(g.S1 - g.S0) * 0.5f;
                float ds = ((float)sd - c) / r;
                float q = 1 - ds * ds - (uu / 0.55f) * (uu / 0.55f);
                if (q > 0) { float e = 1 - q; d = Mathf.Max(d, (1 - e) * (1 - e) * (1 + 2 * e) * 0.045f); }   // 碗形：坑口斜率为 0，网格能顺滑地表现
            }
            return d;
        }

        static float SmoothHeight(LevelLayout lay, double s)
        {
            double y = 0, wsum = 0;
            for (int k = -6; k <= 6; k++)
            {
                double w = System.Math.Exp(-(k * k) / 12.0);
                double x = System.Math.Min(lay.L, System.Math.Max(0, s + k * 0.05));
                y += lay.HeightAt(x) * w; wsum += w;
            }
            return (float)(y / wsum);
        }

        // ───────── 岛体 ─────────
        public static GameObject Build(LevelLayout lay, PathMap path, Transform parent)
        {
            var root = new GameObject("Island");
            root.transform.SetParent(parent, false);
            var cuts = new List<(double, double)>();
            foreach (var g in lay.Gates) if (IsGap(g.Type)) cuts.Add((g.S0 + 0.045, g.S1 - 0.045));
            double a = -0.16;
            var pieces = new List<(double, double)>();
            foreach (var c in cuts) { pieces.Add((a, c.Item1)); a = c.Item2; }
            pieces.Add((a, lay.L + 0.22));
            int n = 0;
            foreach (var (p0, p1) in pieces)
            {
                var go = new GameObject($"Piece{n++}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = BuildPiece(lay, path, p0, p1);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { FeltLibrary.Get("IslandGrass"), FeltLibrary.Get("IslandSoil"), FeltLibrary.Get("IslandPath"), FeltLibrary.Get("IslandRock"), FeltLibrary.Get("IslandRim") };
            }
            BuildUnderStones(root.transform);
            BuildGapCliffs(root.transform);
            BuildIcicles(lay, path, root.transform);
            BuildCliffs(lay, path, root.transform);
            BuildPits(lay, path, root.transform);
            BuildRiverBanks(lay, path, root.transform);
            BuildStart(lay, path, root.transform);
            BuildScenery(lay, path, root.transform);
            BuildDecor(lay, path, root.transform);
            return root;
        }

        // ───────── 岛面高度 ─────────
        /// <summary>坎线在平面上的形状：小路口（u=0，刺猬爬 / 跳的位置）不动，两侧向低处鼓出两块台地的圆边。</summary>
        public static double LedgeBulge(LevelLayout lay, double at, double h, float u)
        {
            double hw = WidthAt(lay, at) * 0.5, q = System.Math.Min(1, System.Math.Abs(u) / hw);
            return (h > 0 ? -1 : 1) * 0.016 * System.Math.Pow(System.Math.Sin(q * System.Math.PI), 1.3) * (0.8 + 0.4 * Noise1((float)at * 9 + (u > 0 ? 3 : 7), 41));
        }

        /// <summary>坎（坎面在横向上是波浪形的，不是一刀切的直线）：返回 s、u 处坎带来的高度，steep = 落在坎面上的程度（0~1）。</summary>
        static float LedgeY(LevelLayout lay, double sc, float u, out float steep)
        {
            double y = lay.BaseRise * System.Math.Min(1, System.Math.Max(0, sc / lay.L));
            steep = 0;
            foreach (var l in lay.Ledges)
            {
                double at = l.at + LedgeBulge(lay, l.at, l.h, u) + 0.0024 * System.Math.Sin(u * 95 + l.at * 17) * System.Math.Min(1, System.Math.Abs(u) / 0.03) + 0.0014 * System.Math.Sin(u * 211 + 3) * System.Math.Min(1, System.Math.Abs(u) / 0.03);
                // 高坎分成几级叠起来的毛毡岩台（每级之间留一道窄窄的台面），矮坎就是一级圆润的台阶
                // 一整面陡崖：上沿圆、坎脚圆，中段接近竖直（岩层条纹在着色器里画；不分级，免得在凸弧上交错出锯齿斜线）
                double run = 0.010 + 0.035 * System.Math.Abs(l.h);
                double t = (sc - (at - run * 0.5)) / run;
                if (t <= 0) continue;
                if (t >= 1) { y += l.h; continue; }
                y += l.h * t * t * t * (t * (t * 6 - 15) + 10);
                steep = Mathf.Max(steep, (float)(4 * t * (1 - t)));
            }
            return (float)y;
        }

        /// <summary>小路中线 / 半宽（米色小径，微微蜿蜒；刺猬走在 u=0，小径中线偏移很小）。</summary>
        public static float PathCenter(double s) => 0.008f * (Noise1((float)s * 2.7f, 21) * 2 - 1);
        public static float PathHalf(double s) => 0.03f + 0.007f * Noise1((float)s * 4.3f, 23);

        /// <summary>草地上的矮丘：只在小径两侧、远离谜题点的地方鼓起来，岛缘处回落到 0 好接木框。</summary>
        static float Hill(LevelLayout lay, double s, float u, float halfW)
        {
            float m = 1;
            foreach (var g in lay.Gates)
            {
                double d = s < g.S0 ? g.S0 - s : s > g.S1 ? s - g.S1 : 0;
                m = Mathf.Min(m, Mathf.Clamp01((float)(d - 0.03) / 0.06f));
            }
            foreach (var l in lay.Ledges) m = Mathf.Min(m, Mathf.Clamp01((float)(System.Math.Abs(s - l.at) - 0.025) / 0.05f));
            if (s < 0.05 || s > lay.L - 0.05) m *= 0.4f;
            if (m <= 0) return 0;
            float pc = PathCenter(s), pe = PathHalf(s) + 0.012f;
            float d2 = Mathf.Abs(u - pc) - pe; if (d2 <= 0) return 0;
            float q = Mathf.Clamp01(d2 / Mathf.Max(0.01f, halfW - pe - Mathf.Abs(pc)));
            float side = u > pc ? 31 : 37;
            float amp = 0.003f + 0.008f * Mathf.Pow(Noise1((float)s * 6.5f, side), 2.2f);
            float hill = m * amp * Mathf.Pow(Mathf.Max(0, Mathf.Sin(q * Mathf.PI)), 1.4f);
            // 小场景的土丘：圆润隆起，靠小径一侧渐缓
            float pathFade = Mathf.Clamp01(d2 / 0.02f);
            foreach (var v in Vignettes(lay))
            {
                float ds = (float)(s - v.s) / v.rs, du = (u - v.u) / v.ru, dd = ds * ds + du * du;
                if (dd < 1) hill += v.h * (1 - dd) * (1 - dd) * pathFade;
            }
            return hill;
        }

        /// <summary>家所在的小圆坡：房子坐在坡顶（底座埋进去），坡脚缓缓落回岛面。</summary>
        public static Vector3 HomePos(LevelLayout lay, PathMap path) => path.Pos(lay.L) + path.Tangent(lay.L) * 0.07f;
        static float HomeHill(LevelLayout lay, double s, float u)
        {
            float ds = (float)(s - (lay.L + 0.07));
            float d = Mathf.Sqrt(ds * ds + u * u);
            float t = Mathf.Clamp01((d - 0.08f) / 0.11f);
            return 0.016f * (1 - t * t * (3 - 2 * t));
        }

        /// <summary>岛面（草地 / 小径 / 坎面 / 坑）在 s、u 处的高度。装饰也用它落地。</summary>
        public static float TopY(LevelLayout lay, PathMap path, double s, float u, out float steep, out float pit)
        {
            double sc = s < 0 ? 0 : s > lay.L ? lay.L : s;
            float halfW = WidthAt(lay, s) * 0.5f;
            float uu = Mathf.Clamp(u / halfW, -1, 1);
            float y = path.Y0 + LedgeY(lay, sc, u, out steep);
            pit = PitDip(lay, sc, uu);
            return y - RiverDip(lay, sc, u) - pit - 0.004f * Mathf.Pow(Mathf.Abs(uu), 6) + Hill(lay, s, u, halfW) + HomeHill(lay, s, u);
        }

        /// <summary>兼容旧调用：小路中线的岛面高度。</summary>
        public static float VisualHeight(LevelLayout lay, PathMap path, double s) => TopY(lay, path, s, 0, out _, out _);

        // ───────── 岛块 ─────────
        //   截面（外 → 内）：岛面 23 点（外草 8 段 | 小径 6 段 | 内草 8 段）‖ 内侧木框 5 点 ‖ 岛底 ‖ 外侧木框 5 点
        //   ‖ 处断开（顶点不共用，材质交界的法线不糊）
        const int SubGrass = 0, SubSoil = 1, SubPath = 2, SubRock = 3, SubRim = 4;
        const float EndR = 0.08f;   // 断口 / 两头的圆头半径（沿小路方向）
        public const float RimUp = 0.006f, RimDown = 0.016f, RimT = 0.005f;

        /// <summary>水道处木框能降到的最低高度（木框顶面只比水面低 3.5 毫米：一道浅浅的平底沿口，水平平地漫过去，
        /// 不再跟着河床陷成一个深 U 形——那样头显里截面很显眼、很粗糙）。不在水道里返回 -9。</summary>
        public static float RimFloor(LevelLayout lay, PathMap path, double s, float u)
        {
            float f = -9;
            double x = s - RiverShift(lay, s, u);   // 河道在岛边是弯过去的：按弯过去以后的位置判断
            foreach (var g in lay.Gates)
            {
                if (!IsWater(g.Type) || x < g.S0 - 0.03 || x > g.S1 + 0.03) continue;
                float water = path.Height(g.S0) - (g.Type == GateType.Dam ? 0.008f : 0.012f);
                f = Mathf.Max(f, water - 0.0035f - RimUp - 0.0028f);   // 木框圆顶（+RimUp+0.0028）刚好在水面下
            }
            return f;
        }

        struct RP { public float u, y, v; public Color c; public int sub; public bool rock, pit; }
        // 断崖口的边缘点 / 岩壁点（BuildPiece 里收集，BuildGapCliffs 用来摆苔、草、嵌石）
        static readonly List<(Vector3 p, Vector3 n)> gapEdges = new List<(Vector3, Vector3)>(), gapFaces = new List<(Vector3, Vector3)>();

        static Mesh BuildPiece(LevelLayout lay, PathMap path, double a, double b)
        {
            const int GO = 8, GP = 6, GI = 8, BOT = 11;
            const int NT = GO + GP + GI + 1;                 // 23 个岛面点，中间那个（c = 11）在小径中线上
            const int CEN = GO + GP / 2;
            // 主体沿小路从 a+EndR 扫到 b-EndR；两头各用一个“半截面绕竖轴转半圈”的圆头封上（木框、草面、小径、岛底都跟着绕过去）
            double sa = a + EndR, sb = b - EndR;
            var ss = new List<double>();
            for (double s = sa; s < sb; s += 0.007) ss.Add(s);
            ss.Add(sb);
            foreach (var l in lay.Ledges) if (l.at > sa - 0.02 && l.at < sb + 0.02) for (double x = l.at - 0.03; x <= l.at + 0.03; x += 0.0007) if (x > sa && x < sb) ss.Add(x);
            foreach (var g in lay.Gates) if (IsWater(g.Type)) for (double x = g.S0 - 0.04; x <= g.S1 + 0.04; x += 0.003) if (x > sa && x < sb) ss.Add(x);
            foreach (var g in lay.Gates) if (g.Type == GateType.Pit) for (double x = g.S0; x <= g.S1; x += 0.0025) if (x > sa && x < sb) ss.Add(x);
            ss.Sort();
            for (int i = ss.Count - 1; i > 0; i--) if (ss[i] - ss[i - 1] < 0.0004) ss.RemoveAt(i);

            var pos = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>();
            var tris = new List<int>[5]; for (int k = 0; k < 5; k++) tris[k] = new List<int>();
            Color soil = SeasonDirector.Hex("#8b6343"), deep = SeasonDirector.Hex("#563a26");

            void Widths(double s, out float wl, out float wr)
            {
                float taperA = s < -0.05 ? Mathf.Max(0.2f, 1 + (float)(s + 0.05) * 6) : 1;
                float taperB = s > lay.L + 0.1 ? Mathf.Max(0.2f, 1 - (float)(s - lay.L - 0.1) * 6) : 1;
                float k = taperA * taperB;
                wl = -EdgeU(lay, s, -1) * k; wr = EdgeU(lay, s, 1) * k;
            }

            // 一个完整截面（外 → 内）：岛面 23 | 内侧木框 5 | 土 1 | 岛底 9 | 土 1 | 外侧木框 5，共 44 点；sub = 到下一点那段的子网格（-1 断开）
            List<RP> Ring(double s)
            {
                var r = new List<RP>(44);
                double sc = s < 0 ? 0 : s > lay.L ? lay.L : s;
                Widths(s, out float wl, out float wr);
                float pc = PathCenter(s), ph = PathHalf(s);
                float yB = path.Y0 + SmoothHeight(lay, sc);
                float grassVar = 0.94f + 0.1f * Noise1((float)s * 11, 3);
                void Add(float u, float y, Color c, float v, int sub, bool rock = false, bool pit = false) => r.Add(new RP { u = u, y = y, c = c, v = v, sub = sub, rock = rock, pit = pit });
                float yEo = 0, yEi = 0, yLow = float.MaxValue;
                for (int c = 0; c < NT; c++)
                {
                    float u; int sub;
                    if (c <= GO) { u = Mathf.Lerp(wr, pc + ph, c / (float)GO); sub = SubGrass; }
                    else if (c <= GO + GP) { u = Mathf.Lerp(pc + ph, pc - ph, (c - GO) / (float)GP); sub = SubPath; }
                    else { u = Mathf.Lerp(pc - ph, -wl, (c - GO - GP) / (float)GI); sub = SubGrass; }
                    if (c == GO || c == GO + GP) u += 0.003f * (Noise1((float)s * 37 + c, 27) - 0.5f);   // 小径边缘抖一抖（毛毡剪出来的边）
                    int segSub = c == NT - 1 ? -1 : (c < GO ? SubGrass : c < GO + GP ? SubPath : SubGrass);
                    float y = TopY(lay, path, s, u, out float steep, out float pd) + 0.0016f * (Noise1((float)s * 23 + c * 3.7f, 1) - 0.5f);
                    if (sub == SubPath) y -= 0.0012f;   // 小径比草地低一点点，像踩实的土
                    if (pd > 0) y -= 0.012f * Mathf.Clamp01(pd / 0.004f);   // 坑里的岛面藏到光滑坑面下面（坑面由 BuildPits 单独建）
                    bool rock = steep > 0.3f, pit = pd > 0.003f;
                    Color cc;
                    if (rock) { float g = 0.95f + 0.08f * Noise1((float)s * 61 + c, 15); cc = new Color(g, g, g); }   // 岩层条纹在着色器里按世界高度画
                    else if (sub == SubPath) { float g = 0.95f + 0.08f * Noise1((float)s * 19 + c * 1.3f, 17); cc = new Color(g, g, g); }
                    else
                    {
                        float edgeAO = 1 - 0.07f * Mathf.Pow(Mathf.Abs(u) / Mathf.Max(wl, wr), 8);
                        foreach (var l in lay.Ledges)
                        {
                            if (System.Math.Abs(l.h) < 0.02) continue;
                            int ld = l.h > 0 ? -1 : 1;                                   // 低处在 s 的哪边
                            double dl = (s - (l.at + LedgeBulge(lay, l.at, l.h, u))) * ld; // 离崖脚多远（低处为正）
                            if (dl > -0.004 && dl < 0.035) edgeAO *= Mathf.Lerp(0.62f, 1, Mathf.Clamp01((float)(dl + 0.004) / 0.039f));
                        }
                        cc = new Color(grassVar * edgeAO, grassVar * edgeAO, grassVar * edgeAO);
                    }
                    Add(u, y, cc, c / (float)(NT - 1), segSub, rock, pit);
                    if (c == 0) yEo = y; if (c == NT - 1) yEi = y;
                    yLow = Mathf.Min(yLow, y);
                }
                // 内侧木框（贴着草地边立起来的弯木条，上沿圆）；水道处木框顶不跟着河床往下陷，只降到水面下一点（yRi）
                Color rimC = Color.white;
                float yRi = Mathf.Max(yEi, RimFloor(lay, path, s, -wl)), yRo = Mathf.Max(yEo, RimFloor(lay, path, s, wr));
                Add(-wl, yEi - 0.002f, rimC * 0.92f, 1.0f, SubRim);
                Add(-wl, yRi + RimUp, rimC, 1.05f, SubRim);
                Add(-wl - RimT * 0.5f, yRi + RimUp + 0.0028f, rimC, 1.1f, SubRim);
                Add(-wl - RimT, yRi + RimUp, rimC, 1.15f, SubRim);
                Add(-wl - RimT, yRi - RimDown, rimC * 0.85f, 1.3f, -1);
                // 岛底：从内侧木框下沿开始，往下鼓成一团团毛毡土，一层层深浅
                float yTopLow = Mathf.Min(Mathf.Min(yEo, yEi), Mathf.Min(yB, yLow));
                float depth = 0.07f + 0.08f * Noise1((float)s * 2.3f, 4) + 0.05f * Mathf.Exp(-Mathf.Pow(((float)s - (float)lay.L) / 0.3f, 2));
                Add(-wl - RimT, yRi - RimDown, Color.Lerp(soil, deep, 0.2f), 2.0f, SubSoil);
                for (int k = 1; k < BOT - 1; k++)
                {
                    float t = k / (float)(BOT - 1);
                    float uu = Mathf.Lerp(-1, 1, t);
                    float u = uu * Mathf.Lerp(wl, wr, t) * 0.9f;
                    float lump = 0.022f * Noise1((float)s * 13 + k * 1.9f, 6) + 0.012f * Noise1((float)s * 31 + k * 4.1f, 8);
                    float y = yTopLow - RimDown - depth * Mathf.Pow(Mathf.Max(0, 1 - uu * uu), 0.7f) - lump * (1 - 0.5f * uu * uu);
                    float band = Mathf.Sin((y - path.Y0) * 260 + 1.7f * Noise1((float)s * 9 + uu * 3, 33)) * 0.5f + 0.5f;
                    var sc0 = Color.Lerp(deep, soil, 0.45f * (1 - Mathf.Abs(uu)));
                    Add(u, y, Color.Lerp(sc0 * 0.86f, sc0 * 1.12f, band), 2 + t, SubSoil);
                }
                Add(wr + RimT, yRo - RimDown, Color.Lerp(soil, deep, 0.2f), 3.0f, -1);
                // 外侧木框
                Add(wr + RimT, yRo - RimDown, rimC * 0.85f, 3.3f, SubRim);
                Add(wr + RimT, yRo + RimUp, rimC, 3.45f, SubRim);
                Add(wr + RimT * 0.5f, yRo + RimUp + 0.0028f, rimC, 3.5f, SubRim);
                Add(wr, yRo + RimUp, rimC, 3.55f, SubRim);
                Add(wr, yEo - 0.002f, rimC * 0.92f, 3.6f, -1);
                return r;
            }

            // ── 主体 ──
            int ring = 44;
            var rockFlag = new List<bool>(); var pitFlag = new List<bool>(); int[] ringSub = null;
            foreach (var s in ss)
            {
                var r = Ring(s);
                ringSub ??= r.ConvertAll(q => q.sub).ToArray();
                foreach (var q in r)
                {
                    var p = path.Pos(s, q.u); p.y = q.y;
                    pos.Add(p); col.Add(q.c); uv.Add(new Vector2((float)s * 3.2f, q.v));
                    rockFlag.Add(q.rock); pitFlag.Add(q.pit);
                }
            }
            int nS = ss.Count;
            for (int i = 0; i < nS - 1; i++)
                for (int k = 0; k < ring - 1; k++)
                {
                    int sub = ringSub[k];
                    if (sub < 0) continue;
                    int a0 = i * ring + k, a1 = a0 + 1, b0 = a0 + ring, b1 = b0 + 1;
                    if ((sub == SubGrass || sub == SubPath) && (rockFlag[a0] || rockFlag[a1] || rockFlag[b0] || rockFlag[b1])) sub = SubRock;
                    var list = tris[sub];
                    list.Add(a0); list.Add(b0); list.Add(a1);
                    list.Add(a1); list.Add(b0); list.Add(b1);
                }

            // ── 两头的圆头 ──
            //   半截面：从中轴（小径中线）往外：岛面 12 | 木框 5 | 土 1 | 岛底 5（回到中轴底部），共 23 点
            int[] outerIdx = { 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0, 43, 42, 41, 40, 39, 38, 37, 36, 35, 34, 33 };
            int[] innerIdx = { 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33 };
            int HP = outerIdx.Length;
            int[] halfSub = new int[HP];
            for (int i = 0; i < HP - 1; i++) halfSub[i] = i < 3 ? SubPath : i < 11 ? SubGrass : i == 11 ? -1 : i < 16 ? SubRim : i == 16 ? -1 : SubSoil;
            // 圆头：level 两端是展台端头（木框绕过去）；谜题点的断口是自然断崖——
            //   木框在崖口截断，断面是一整面带岩层的竖直岩壁，轮廓凹凸不平，往下略往里收
            void Cap(double se, int endDir, bool cliff)
            {
                var r = Ring(se);
                Widths(se, out float wl, out float wr);
                float pc = PathCenter(se);
                var T = path.Tangent(se);
                const int NPH = 36;
                int c0 = pos.Count;
                float seedE = (float)se * 7.3f;
                var fws = new float[NPH + 1];
                float yBotC = Mathf.Lerp(r[innerIdx[HP - 1]].y, r[outerIdx[HP - 1]].y, 0.5f);
                Color rockC = new Color(0.97f, 0.95f, 0.9f);
                for (int j = 0; j <= NPH; j++)
                {
                    float phi = j / (float)NPH * Mathf.PI;
                    bool outer = j * 2 <= NPH;
                    var idx = outer ? outerIdx : innerIdx;
                    float edgeU = outer ? wr : -wl;
                    float cosA = Mathf.Abs(Mathf.Cos(phi)), sinA = Mathf.Sin(phi);
                    float wBlend = (Mathf.Cos(phi) + 1) * 0.5f;     // 1 = 外侧半截面，0 = 内侧（岛底高度按它混合，圆头正前方不起棱）
                    float fw = cliff ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.12f, 0.45f, sinA)) : 0;   // 断崖程度：正前方 1，两侧 0（和主体平滑接上）
                    fws[j] = fw;
                    float jag = 1 + fw * (0.3f * (Noise1(phi * 2.3f + seedE, 71) - 0.5f) + 0.14f * (Noise1(phi * 7.7f + seedE * 3, 73) - 0.5f));   // 崖口轮廓凹凸
                    float endLen = EndR * (cliff ? Mathf.Lerp(1, 0.7f, fw) : 1);
                    Vector3 At(float f) { var p = path.Pos(se + endDir * sinA * endLen * f * jag, pc + cosA * f * jag * (edgeU - pc)); return p; }
                    var axis = At(0); var edge = At(1);
                    var radial = edge - axis; radial.y = 0; radial = radial.sqrMagnitude > 1e-10f ? radial.normalized : T * endDir;
                    double sEdge = se + endDir * sinA * endLen * jag; float uEdge = pc + cosA * jag * (edgeU - pc);
                    float yEdge = TopY(lay, path, sEdge, uEdge, out _, out _) + (r[idx[11]].y - TopY(lay, path, se, edgeU, out _, out _));
                    float yTopFace = yEdge - 0.0035f;
                    for (int k = 0; k < HP; k++)
                    {
                        var q = r[idx[k]];
                        float d = (q.u - pc) / (edgeU - pc);
                        Vector3 p; float y; Color cc = q.c;
                        if (k < 12)
                        {
                            // 岛面：按实际位置重新取高度（保留截面上的细小起伏 / 小径下沉）
                            p = At(d);
                            float s2 = (float)(se + endDir * sinA * endLen * d * jag);
                            y = TopY(lay, path, s2, pc + cosA * d * jag * (edgeU - pc), out _, out _) + (q.y - TopY(lay, path, se, q.u, out _, out _));
                        }
                        else if (k < 17)
                        {
                            // 木框：在边缘点的基础上沿径向往外偏移；断崖处收进崖口（木框到这里断掉）
                            float extra = Mathf.Abs(q.u - pc) - Mathf.Abs(edgeU - pc);
                            p = edge + radial * extra * (1 - fw);
                            y = Mathf.Lerp(yEdge + (q.y - r[idx[11]].y), yEdge - 0.0012f * (k - 11), fw);
                            cc = Color.Lerp(q.c, rockC, fw);
                        }
                        else if (k == HP - 1)
                        {
                            p = At(0); y = Mathf.Lerp(r[innerIdx[k]].y, r[outerIdx[k]].y, wBlend);
                        }
                        else
                        {
                            // 岛底：圆头处是往中轴收的土包；断崖处是一面竖直往下、略往里收、凹凸不平的岩壁
                            float dd = Mathf.Max(0, d);
                            Vector3 pBowl = k == 17 ? edge + radial * RimT : At(dd);
                            float yBowl = k == 17 ? yEdge + (q.y - r[idx[11]].y) : Mathf.Lerp(r[innerIdx[k]].y, r[outerIdx[k]].y, wBlend);
                            float t = (k - 17) / (float)(HP - 2 - 17 + 1);                   // 0 崖口 → 接近 1 崖底
                            // 崖面一层层：横向的凸台和凹槽（同一高度上连成一道，像风化的岩层），偶尔上沿略往外探
                            float band = Noise1(t * 7.5f + seedE, 81) - 0.5f, band2 = Noise1(t * 17f + seedE * 2, 83) - 0.5f;
                            float ff = 1 - 0.05f * t - 0.18f * t * t + 0.07f * band + 0.03f * band2 + 0.035f * (Noise1(phi * 5.1f + t * 3 + seedE, 75) - 0.5f);
                            var pFace = At(ff) + radial * 0.006f * (Noise1(t * 9 + phi * 4 + seedE, 77) - 0.5f);
                            float yFace = Mathf.Lerp(yTopFace, yBotC, Mathf.Pow(t, 0.85f));
                            p = Vector3.Lerp(pBowl, pFace, fw); y = Mathf.Lerp(yBowl, yFace, fw);
                            cc = Color.Lerp(q.c, rockC * (0.92f + 0.08f * Noise1(k * 3.1f + phi * 5, 79)), fw);
                        }
                        p.y = y;
                        pos.Add(p); col.Add(cc); uv.Add(new Vector2((float)se * 3.2f + sinA * 0.3f, q.v));
                        if (cliff && fw > 0.6f && k == 11 && j % 2 == 0) gapEdges.Add((p, radial));
                        if (cliff && fw > 0.6f && k >= 18 && k <= HP - 3) gapFaces.Add((p + radial * 0.0f + Vector3.up * 0.006f * (Noise1(j * 3.7f + k, 85) - 0.5f), radial));
                    }
                }
                // 三角形：相邻两条射线之间按点序连；断崖那几条射线之间，木框 / 岛底段改成岩面，木框和岩面之间的缝也封上
                var tmp = new List<int>[5]; for (int k = 0; k < 5; k++) tmp[k] = new List<int>();
                for (int j = 0; j < NPH; j++)
                {
                    bool rock = (fws[j] + fws[j + 1]) * 0.5f > 0.5f;
                    for (int k = 0; k < HP - 1; k++)
                    {
                        int sub = halfSub[k];
                        if (rock && k >= 12) sub = k == HP - 2 ? SubSoil : SubRock;
                        if (sub < 0) continue;
                        int a0 = c0 + j * HP + k, a1 = a0 + 1, b0 = a0 + HP, b1 = b0 + 1;
                        tmp[sub].Add(a0); tmp[sub].Add(b0); tmp[sub].Add(a1);
                        tmp[sub].Add(a1); tmp[sub].Add(b0); tmp[sub].Add(b1);
                    }
                }
                // 绕序：岛面第一块四边形的法线应朝上，否则整个圆头翻过来
                {
                    int a0 = c0 + 4, a1 = a0 + 1, b0 = a0 + HP;
                    var n = Vector3.Cross(pos[b0] - pos[a0], pos[a1] - pos[a0]);
                    bool flip = n.y < 0;
                    for (int k = 0; k < 5; k++)
                    {
                        var L = tmp[k];
                        if (flip) for (int t = 0; t < L.Count; t += 3) { int x = L[t + 1]; L[t + 1] = L[t + 2]; L[t + 2] = x; }
                        tris[k].AddRange(L);
                    }
                }
            }
            Cap(sa, -1, a > -0.1);
            Cap(sb, 1, b < lay.L + 0.1);

            var m = new Mesh { name = "IslandPiece", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(pos); m.SetColors(col); m.SetUVs(0, uv);
            m.subMeshCount = 5;
            for (int k = 0; k < 5; k++) m.SetTriangles(tris[k], k);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }


        /// <summary>坎的崖面上、横向 u、高度 y 处的点和朝外法线（在坎附近沿 s 二分查找岛面高度 = y 的位置）。dir：低处在 s 的哪边。</summary>
        public static (Vector3 p, Vector3 n) CliffPoint(LevelLayout lay, PathMap path, double at, int dir, float u, float y)
        {
            double lo = at - 0.04, hi = at + 0.04;                      // 高的一侧在 -dir
            if (dir < 0) { var t = lo; lo = hi; hi = t; }
            for (int it = 0; it < 22; it++)
            {
                double mid = (lo + hi) * 0.5;
                if (TopY(lay, path, mid, u, out _, out _) > y) lo = mid; else hi = mid;
            }
            double sm = (lo + hi) * 0.5;
            var p = path.Pos(sm, u); p.y = y;
            // 法线：崖面在 s 方向的坡度 + 横向的起伏
            float e = 0.0015f;
            float dyds = (TopY(lay, path, sm + e, u, out _, out _) - TopY(lay, path, sm - e, u, out _, out _)) / (2 * e);
            var T = path.Tangent(sm);
            var n = (T * dir + Vector3.up * (1f / Mathf.Max(0.3f, Mathf.Abs(dyds)))).normalized;
            return (p, n);
        }

        // ───────── 崖：坎面上叠一层层圆角毛毡岩板，顶上一圈苔，挂几缕垂藤 ─────────
        static void BuildCliffs(LevelLayout lay, PathMap path, Transform parent)
        {
            var shC = new MeshCombiner();
            var rock = new MeshCombiner(); var moss = new MeshCombiner(); var vine = new MeshCombiner(); var vl = new MeshCombiner(); var footGrass = new MeshCombiner();
            var rnd = new System.Random(11);
            float R() => (float)rnd.NextDouble();
            foreach (var l in lay.Ledges)
            {
                float hh = Mathf.Abs((float)l.h);
                if (hh < 0.02f) continue;
                bool gap = false;
                foreach (var g in lay.Gates) if (IsGap(g.Type) && l.at > g.S0 - 0.01 && l.at < g.S1 + 0.01) gap = true;
                if (gap) continue;                                   // 断开的谜题点（蒲公英崖等）没有崖面
                int dir = l.h > 0 ? -1 : 1;              // 低的一侧在 s 的哪边
                float top = path.Y0 + (float)lay.HeightAt(l.at + 0.05 * -dir), foot = path.Y0 + (float)lay.HeightAt(l.at + 0.05 * dir);
                float w = WidthAt(lay, l.at) * 0.5f;
                var T = path.Tangent(l.at);
                var rot = Quaternion.LookRotation(T);
                int tiers = Mathf.Max(1, Mathf.RoundToInt(hh / 0.034f));
                float pc = PathCenter(l.at), ph = PathHalf(l.at) + 0.01f;
                for (float u = -w + 0.004f; u < w; u += 0.011f + R() * 0.006f)
                {
                    if (Mathf.Abs(u - pc) < ph) continue;          // 小径口留出来（刺猬爬藤 / 往下跳的地方）
                    float edgeK = 1 - Mathf.Pow(Mathf.Abs(u) / w, 4) * 0.5f;
                    if (R() < 0.22f && Mathf.Abs(u) < w * 0.7f)
                    {
                        float rr = 0.008f + 0.008f * R();
                        var c = path.Pos(l.at + LedgeBulge(lay, l.at, l.h, u) + dir * (0.024 + 0.01 * R()), u); c.y = foot + rr * 0.35f;
                        float g = 0.88f + 0.12f * R();
                        rock.Ellipsoid(c, new Vector3(rr * 1.2f, rr * 0.75f, rr), rot * Quaternion.Euler(0, R() * 90, 0), new Color(g, g * 0.97f, g * 0.93f), c, 12, 8);
                        var cf = c; cf.y = foot + 0.0005f; shC.ShadowBlob(cf, rr * 2f, rr * 1.8f, 0.45f);
                    }
                    // 顶沿的苔：压扁的草色团子盖住岩板和草地的交界
                    if (R() < 0.75f)
                    {
                        // 一团团大小不一的苔，坐在崖沿上、略探出崖边（不连成一根管子）
                        var (ep, en) = CliffPoint(lay, path, l.at, dir, u, top - 0.003f);
                        var mp = ep - en * 0.003f; mp.y = top - 0.0025f;
                        float mr = 0.004f + 0.004f * R();
                        float gg = 0.88f + 0.16f * R();
                        moss.Lump(mp, new Vector3(mr * 1.3f, mr * 0.6f, mr), R() * 10, new Color(gg, gg, gg), mp, 12, 8);
                    }
                    // 崖根：一丛丛草贴着崖脚长（盖住草地和岩面的分界），偶尔一块小石头
                    {
                        var (fp, fn) = CliffPoint(lay, path, l.at, dir, u, foot + 0.0035f);
                        var g0 = fp + fn * 0.002f; g0.y = foot;
                        int nb = 4 + (int)(R() * 4);
                        for (int bI = 0; bI < nb; bI++)
                        {
                            float a2 = R() * 6.28f; var od = (new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * 0.5f + fn).normalized;
                            float gg = 0.86f + 0.2f * R();
                            footGrass.Blade(g0 + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * 0.002f - Vector3.up * 0.001f, (Vector3.up + od * 0.35f).normalized, od, 0.012f + 0.01f * R(), 0.0016f + 0.0006f * R(), new Color(gg, gg, gg), g0, 3);
                        }
                    }
                    // 常春藤：贴着崖面往下垂的细藤，叶片平贴在崖壁上（崖面位置按高度二分查找，不会浮空也不会插进岩里）
                    bool fall = false; foreach (var g in lay.Gates) if (g.Type == GateType.Icefall && System.Math.Abs(g.At - l.at) < 0.01 && Mathf.Abs(u) < WidthAt(lay, l.at) * 0.4f) fall = true;   // 冰瀑水帘后面不长藤
                    // 装饰垂藤不能让人误以为能爬：藤蔓坎上不长（只留真正能爬的那条）；别的崖避开刺猬走的小路中段，而且最多垂到一半、绝不落地
                    bool climbVine = false; foreach (var g in lay.Gates) if (g.Type == GateType.Vine && System.Math.Abs(g.At - l.at) < 0.01) climbVine = true;
                    if (!fall && R() < 0.3f && Mathf.Abs(u) < w * 0.85f && !climbVine && Mathf.Abs(u) > 0.05f)
                    {
                        var pts = new List<Vector3>(); var nrms = new List<Vector3>();
                        float len = (top - foot) * (0.22f + 0.24f * R());
                        float vph = R() * 6.28f;
                        for (int k = 0; k <= 10; k++)
                        {
                            float tt = k / 10f, uk = u + 0.005f * Mathf.Sin(tt * 4.5f + vph);
                            float y = top - 0.002f - len * tt;
                            var (q, nq) = CliffPoint(lay, path, l.at, dir, uk, y);
                            pts.Add(q + nq * 0.0012f); nrms.Add(nq);
                        }
                        vine.Tube(pts, 0.0007f, 0.0005f, 6, new Color(0.75f, 0.7f, 0.6f), pts[0]);
                        for (int k = 1; k <= 10; k++)
                        {
                            var q = pts[k]; var nq = nrms[k];
                            {
                                int sd = (k % 2 == 0) ? 1 : -1;                                    // 互生
                                if (R() < 0.15f) continue;
                                var along = (pts[k] - pts[k - 1]).normalized;
                                var sideV = Vector3.Cross(nq, along).normalized * sd;
                                var leafDir = (sideV * 0.55f + along * 0.85f).normalized;          // 叶尖朝下、略偏向一侧
                                float sz = 0.0038f + 0.0018f * R();
                                var lrot = Quaternion.LookRotation(leafDir, nq) * Quaternion.Euler(0, 0, (R() - 0.5f) * 30);
                                vl.Ellipsoid(q + leafDir * sz * 0.55f + nq * 0.0008f, new Vector3(sz * 0.8f, sz * 0.18f, sz), lrot, new Color(0.9f + 0.15f * R(), 0.9f + 0.15f * R(), 0.9f + 0.15f * R()), q, 8, 5);
                            }
                        }
                    }
                }
            }
            if (footGrass.VertexCount > 0) footGrass.Build("CliffFootGrass", parent, FeltLibrary.Get("Tuft"));
            BuildShadows(shC, "ContactShadowsCliff", parent);
            if (rock.VertexCount > 0) rock.Build("CliffRocks", parent, FeltLibrary.Get("IslandRockSlab"));
            if (moss.VertexCount > 0) moss.Build("CliffMoss", parent, FeltLibrary.Get("IslandGrass"));
            if (vine.VertexCount > 0) vine.Build("CliffVines", parent, FeltLibrary.Get("Bark"));
            if (vl.VertexCount > 0) vl.Build("CliffVineLeaves", parent, FeltLibrary.Get("Stem"));   // 常春藤四季常绿
        }


        // ───────── 小场景（设计过的布景，不是随机撒点） ─────────
        //   每段平路按主题摆一处：果园 / 花坡 / 小树林 / 石头园，左右交替；那里岛面加宽、隆起一个小土丘
        public enum VigType { Orchard, Meadow, Copse, Rocks }
        public class Vig { public double s; public int side; public VigType type; public float u, rs, ru, h; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LevelLayout, List<Vig>> vigCache = new System.Runtime.CompilerServices.ConditionalWeakTable<LevelLayout, List<Vig>>();
        static readonly VigType[] VigCycle = { VigType.Orchard, VigType.Meadow, VigType.Rocks, VigType.Copse, VigType.Meadow, VigType.Copse, VigType.Orchard, VigType.Rocks };

        // 高的（果园、树林）只放岛外侧（u > 0，离玩家远）；靠玩家的内侧只放低矮的花坡、石头园，不挡刺猬
        static readonly VigType[] OuterCycle = { VigType.Orchard, VigType.Copse, VigType.Orchard, VigType.Rocks, VigType.Copse };
        static readonly VigType[] InnerCycle = { VigType.Meadow, VigType.Rocks, VigType.Meadow, VigType.Rocks, VigType.Meadow };
        static VigType Pick(int side, int k) => side > 0 ? OuterCycle[k % OuterCycle.Length] : InnerCycle[k % InnerCycle.Length];

        public static List<Vig> Vignettes(LevelLayout lay)
        {
            if (vigCache.TryGetValue(lay, out var list)) return list;
            list = new List<Vig>();
            int seed = (int)(lay.L * 997) + lay.Gates.Count * 7, idx = 0;
            foreach (var it in lay.Items)
            {
                if (it.Type != GateType.Walk) continue;
                double a = System.Math.Max(it.S0 + 0.13, 0.24), b = System.Math.Min(it.S1 - 0.13, lay.L - 0.32);
                if (b < a) continue;
                int n = System.Math.Max(1, (int)System.Math.Round((b - a) / 0.42) + 1);
                for (int k = 0; k < n; k++, idx++)
                {
                    double s = n == 1 ? (a + b) / 2 : a + (b - a) * k / (n - 1);
                    int side = ((idx + seed / 3) % 2 == 0) ? 1 : -1;
                    var t = Pick(side, idx + seed);
                    var v = new Vig { s = s, side = side, type = t, rs = 0.08f, ru = 0.058f, h = t == VigType.Rocks ? 0.012f : t == VigType.Meadow ? 0.016f : 0.022f };
                    v.u = side * (side > 0 ? 0.1f : 0.088f);
                    list.Add(v);
                    // 对面错开半个间距再放一处（类型错开），两侧都有东西看
                    double s2 = s + 0.21;
                    if (s2 < b + 0.05 && s2 < lay.L - 0.32)
                    {
                        var t2 = Pick(-side, idx + seed + 1);
                        if (t2 == t) t2 = Pick(-side, idx + seed + 2);
                        var v2 = new Vig { s = s2, side = -side, type = t2, rs = 0.075f, ru = 0.055f, h = t2 == VigType.Rocks ? 0.01f : t2 == VigType.Meadow ? 0.013f : 0.018f };
                        v2.u = -side * 0.09f;
                        list.Add(v2);
                    }
                }
            }
            vigCache.Add(lay, list);
            return list;
        }

        /// <summary>小场景的权重（0~1）：p 离某类小场景中心多近。</summary>
        static float VigWeight(LevelLayout lay, double s, float u, VigType t, float scale = 1.5f)
        {
            float w = 0;
            foreach (var v in Vignettes(lay))
            {
                if (v.type != t) continue;
                float ds = (float)(s - v.s) / (v.rs * scale), du = (u - v.u) / (v.ru * scale);
                w = Mathf.Max(w, Mathf.Exp(-(ds * ds + du * du) * 2));
            }
            return w;
        }

        static void BuildScenery(LevelLayout lay, PathMap path, Transform parent)
        {
            var rnd = new System.Random(23);
            float R() => (float)rnd.NextDouble();
            var treesRoot = new GameObject("SceneryTrees").transform; treesRoot.SetParent(parent, false);
            var shS = new MeshCombiner();
            var bush = new MeshCombiner(); var stone = new MeshCombiner(); var moss = new MeshCombiner(); var fern = new MeshCombiner(); var apples = new MeshCombiner();
            Vector3 At(double s, float u) { var p = path.Pos(s, u); p.y = TopY(lay, path, s, u, out _, out _); return p; }
            // 小场景里的局部坐标 → (s, u)：x 沿小路（米），z 横向（米，正 = 往岛外缘方向）
            (double s, float u) L(Vig v, float x, float z) => (v.s + x, v.u + v.side * z);

            void Tree(Vig v, float x, float z, string kind, float scale)
            {
                var (s, u) = L(v, x, z);
                u = Mathf.Clamp(u, EdgeU(lay, s, -1) + 0.045f, EdgeU(lay, s, 1) - 0.045f);   // 树根别伸出木框
                var pf = Resources.Load<GameObject>("Props/" + kind);
                if (!pf) return;
                var b = At(s, u);
                var t = Object.Instantiate(pf, treesRoot, false).transform;
                t.name = pf.name;
                t.localPosition = b - Vector3.up * 0.002f;
                t.localRotation = Quaternion.Euler(0, R() * 360, 0);
                t.localScale = pf.transform.localScale * scale;
                var fr = t.Find("Tree_Fruits");
                if (fr) fr.gameObject.AddComponent<SeasonDecor>().mask = new Vector4(0, 1, 1, 0);   // 果子夏秋才挂
                shS.ShadowBlob(b, 0.03f * scale, 0.03f * scale, 0.5f);
                // 树根一圈短草
                for (int k = 0; k < 7; k++) { float a = k * 0.9f + R(); var od = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); float gg = 0.85f + 0.2f * R(); fern.Blade(b + od * 0.006f, (Vector3.up + od * 0.5f).normalized, od, 0.009f + 0.006f * R(), 0.0015f, new Color(gg, gg, gg), b, 3); }
            }
            void Bush(Vig v, float x, float z, float size)
            {
                int n = 3 + rnd.Next(3);
                for (int k = 0; k < n; k++)
                {
                    float a = k * 2.3f + R(), d = k == 0 ? 0 : size * (0.8f + 0.4f * R());
                    var (s, u) = L(v, x + Mathf.Cos(a) * d, z + Mathf.Sin(a) * d);
                    var c = At(s, u) - Vector3.up * 0.002f;
                    float r2 = k == 0 ? size : size * (0.55f + 0.3f * R());
                    float g = 0.84f + 0.18f * R();
                    bush.Lump(c, new Vector3(r2 * 1.12f, r2 * 0.92f, r2 * 1.12f), R() * 10, new Color(g, g, g), c, 14, 10);
                    shS.ShadowBlob(c + Vector3.up * 0.002f, r2 * 1.75f, r2 * 1.75f, 0.45f);
                }
            }
            void Rock(Vig v, float x, float z, float r, bool mossy)
            {
                var (s, u) = L(v, x, z);
                var c = At(s, u);
                float g = 0.8f + 0.18f * R();
                var rot = Quaternion.Euler(R() * 12, R() * 180, R() * 12);
                stone.Lump(c - Vector3.up * r * 0.3f, new Vector3(r * 1.25f, r * 0.85f, r), R() * 10, new Color(g, g * 0.98f, g * 0.94f), c, 16, 11);
                shS.ShadowBlob(c, r * 2.1f, r * 1.9f, 0.55f);
                if (mossy)
                    for (int k = 0; k < 3; k++)
                    {
                        float a = R() * 6.28f; var mp = c + Vector3.up * r * 0.95f + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r * 0.35f;
                        float mr = r * (0.35f + 0.2f * R());
                        moss.Lump(mp - Vector3.up * mr * 0.5f, new Vector3(mr * 1.2f, mr * 0.5f, mr), R() * 10, Color.white, mp, 12, 8);
                    }
                // 石头脚下几片蕨叶 / 草
                for (int k = 0; k < 5; k++) { float a = R() * 6.28f; var od = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var fb = c + od * r * 1.15f; float gg = 0.85f + 0.2f * R(); fern.Blade(fb, (Vector3.up + od * 0.6f).normalized, od, 0.011f + 0.008f * R(), 0.0018f, new Color(gg, gg, gg), fb, 3); }
            }

            foreach (var v in Vignettes(lay))
            {
                switch (v.type)
                {
                    case VigType.Orchard:
                        // 果园：三棵果树站成三角，树下秋天落几颗红果
                        Tree(v, -0.035f, 0.022f, "TreeSmall2", 1.45f + 0.2f * R());
                        Tree(v, 0.032f, 0.016f, "TreeSmall2", 1.3f + 0.2f * R());
                        Tree(v, 0.0f, 0.05f, "TreeSmall2", 1.2f + 0.2f * R());
                        for (int k = 0; k < 7; k++)
                        {
                            var (s, u) = L(v, (R() - 0.5f) * 0.09f, (R() - 0.3f) * 0.06f);
                            var p = At(s, u); float r = 0.0042f + 0.0012f * R();
                            apples.Ellipsoid(p + Vector3.up * r * 0.8f, new Vector3(r, r * 0.92f, r), Quaternion.identity, Color.white, p, 12, 8);
                        }
                        break;
                    case VigType.Copse:
                        // 小树林：两棵树一前一后，树间两丛灌木
                        Tree(v, -0.03f, 0.03f, R() < 0.5f ? "TreeSmall0" : "TreeSmall1", 1.55f + 0.2f * R());
                        Tree(v, 0.035f, 0.045f, R() < 0.5f ? "TreeSmall1" : "TreeSmall0", 1.3f + 0.2f * R());
                        Bush(v, 0.005f, 0.0f, 0.012f);
                        Bush(v, 0.06f, -0.01f, 0.009f);
                        break;
                    case VigType.Rocks:
                        // 石头园：一块长苔的大石头，旁边两三块小的
                        Rock(v, 0, 0.012f, 0.019f + 0.004f * R(), true);
                        Rock(v, 0.032f, -0.006f, 0.011f, R() < 0.5f);
                        Rock(v, -0.028f, -0.01f, 0.008f, false);
                        Rock(v, 0.012f, 0.04f, 0.006f, false);
                        Bush(v, -0.05f, 0.03f, 0.009f);
                        break;
                    case VigType.Meadow:
                        // 花坡：坡顶一丛灌木，花在 BuildDecor 里按权重往这里聚
                        Bush(v, 0.02f, 0.035f, 0.011f);
                        Rock(v, -0.04f, 0.02f, 0.007f, false);
                        break;
                }
            }
            bush.Build("SceneryBushes", parent, FeltLibrary.Get("Foliage"), FeltLibrary.Get("FoliageFuzz"));
            stone.Build("SceneryStones", parent, FeltLibrary.Get("IslandRockSlab"));
            moss.Build("SceneryMoss", parent, FeltLibrary.Get("Tuft"), FeltLibrary.Get("FoliageFuzz"));
            fern.Build("SceneryFerns", parent, FeltLibrary.Get("Tuft"));
            var ap = apples.Build("SceneryApples", parent, FeltLibrary.Get("RedFruit"));
            if (ap) ap.AddComponent<SeasonDecor>().mask = new Vector4(0, 0, 1, 0);
            BuildShadows(shS, "ContactShadowsScenery", parent);
        }


        // ───────── 雪球坑：坑口一圈鼓起的毛毡唇边（盖住岛面网格的锯齿），坑底铺一层深色土 ─────────
        static void BuildPits(LevelLayout lay, PathMap path, Transform parent)
        {
            var lip = new MeshCombiner(); var floor = new MeshCombiner();
            foreach (var g in lay.Gates)
            {
                if (g.Type != GateType.Pit) continue;
                float c = (float)(g.S0 + g.S1) / 2, r = (float)(g.S1 - g.S0) * 0.5f;
                float hw = WidthAt(lay, c) * 0.5f;
                // 一整圈连续的卷边（毛毡条卷起来的样子），粗细微微起伏
                int N = 64; var ring = new List<Vector3>();
                for (int k = 0; k <= N; k++)
                {
                    float a = (k % N) / (float)N * Mathf.PI * 2;
                    double s = c + Mathf.Cos(a) * r * 1.02f; float u = Mathf.Sin(a) * 0.55f * hw * 1.02f;
                    var p = path.Pos(s, u);
                    p.y = TopY(lay, path, s, u, out _, out _) + 0.001f;
                    ring.Add(p);
                }
                // 一根闭合的粗管（首尾同点），截面法线朝外；粗细沿圈起伏
                var rs = new List<Vector3>(); for (int k = 0; k <= N; k++) rs.Add(ring[k % N]);
                rs.Insert(0, ring[N - 1]); rs.Add(ring[1]);
                lip.Tube(rs.GetRange(1, N + 1), 0.0042f, 0.0042f, 10, new Color(0.95f, 0.95f, 0.95f), ring[0]);
                // 坑面：极坐标网格的光滑碗（比岛面高 0.6 毫米盖住它），土色从坑口到坑底渐深
                floor.Bowl(N, 10, (k, j) =>
                {
                    float a = k / (float)N * Mathf.PI * 2, t = j / 10f;
                    double s = c + Mathf.Cos(a) * r * t; float u = Mathf.Sin(a) * 0.55f * hw * t;
                    var p = path.Pos(s, u); p.y = TopY(lay, path, s, u, out _, out _) + 0.0006f;
                    return (p, Color.Lerp(SeasonDirector.Hex("#4a3020"), SeasonDirector.Hex("#9a7652"), t * t));
                });
            }
            if (lip.VertexCount > 0) lip.Build("PitLip", parent, FeltLibrary.Get("IslandGrass"));
            if (floor.VertexCount > 0) floor.Build("PitFloor", parent, FeltLibrary.Get("IslandSoil"));
        }


        // ───────── 河岸：沿两岸水线放一串大小卵石和几丛芦苇（小路口留空） ─────────
        static void BuildRiverBanks(LevelLayout lay, PathMap path, Transform parent)
        {
            var stone = new MeshCombiner(); var reed = new MeshCombiner(); var shB = new MeshCombiner();
            var rnd = new System.Random(5);
            float R() => (float)rnd.NextDouble();
            foreach (var g in lay.Gates)
            {
                if (!IsWater(g.Type)) continue;
                float hw = WidthAt(lay, (g.S0 + g.S1) / 2) * 0.5f;
                foreach (int bank in new[] { -1, 1 })
                {
                    for (float u = -hw + 0.01f; u < hw - 0.008f; u += 0.009f + 0.01f * R())
                    {
                        if (Mathf.Abs(u) < 0.04f || Mathf.Abs(u) > hw - 0.022f) continue;            // 刺猬过河的口；离木框远一点
                        // 找这一岸在 u 处的水线（RiverDip 刚好 > 0 的位置）
                        double s0 = bank < 0 ? g.S0 : g.S1, step = -bank * 0.002, s = s0;
                        for (int k = 0; k < 60 && RiverDip(lay, s, u) < 0.008f; k++) s += step;
                        var p = path.Pos(s, u); p.y = TopY(lay, path, s, u, out _, out _);
                        if (R() < 0.62f)
                        {
                            float r = 0.004f + 0.006f * R() * R();
                            float gg = 0.82f + 0.16f * R();
                            stone.Ellipsoid(p + Vector3.up * r * 0.2f, new Vector3(r * 1.25f, r * 0.7f, r), Quaternion.Euler(0, R() * 180, 0), new Color(gg, gg * 0.98f, gg * 0.95f), p, 10, 7);
                            shB.ShadowBlob(p + Vector3.up * 0.0005f, r * 1.9f, r * 1.7f, 0.4f);
                        }
                        if (R() < 0.18f)
                        {
                            // 芦苇：几根细长叶 + 一根顶着毛毡蒲棒的茎
                            var q = path.Pos(s - bank * 0.006, u); q.y = TopY(lay, path, s - bank * 0.006, u, out _, out _);
                            for (int b = 0; b < 4; b++)
                            {
                                float a = R() * 6.28f, h = 0.014f + 0.01f * R();
                                var rot = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0) * Quaternion.Euler(8 + R() * 14, 0, 0);
                                reed.Ellipsoid(q + rot * new Vector3(0, h, 0), new Vector3(0.0016f, h, 0.0008f), rot, new Color(0.95f, 0.95f, 0.95f), q, 6, 5);
                            }
                            var top = q + new Vector3(0, 0.03f + 0.008f * R(), 0);
                            reed.Cylinder(q, top, 0.0007f, new Color(0.95f, 0.95f, 0.95f), q);
                            reed.Ellipsoid(top + Vector3.up * 0.004f, new Vector3(0.0018f, 0.005f, 0.0018f), Quaternion.identity, SeasonDirector.Hex("#7a4a2a"), q, 8, 6);
                        }
                    }
                }
            }
            if (stone.VertexCount > 0) stone.Build("BankStones", parent, FeltLibrary.Get("IslandRockSlab"));
            BuildShadows(shB, "ContactShadowsBank", parent);
            if (reed.VertexCount > 0) reed.Build("BankReeds", parent, FeltLibrary.Get("Tuft"));
        }


        // ───────── 起点：木头路牌（指向家的方向）+ 一小丛蘑菇和石头 ─────────
        static void BuildStart(LevelLayout lay, PathMap path, Transform parent)
        {
            var wood = new MeshCombiner(); var mush = new MeshCombiner(); var stone = new MeshCombiner();
            double s = -0.06; float u = PathHalf(-0.06) + 0.022f;                    // 起点后面的岛尖上（刺猬起步的位置在 s≈0.06，不挡）
            var b = path.Pos(s, u); b.y = TopY(lay, path, s, u, out _, out _);
            var T = path.Tangent(s); var up = Vector3.up;
            float H = 0.06f;
            wood.Tube(new List<Vector3> { b - up * 0.004f, b + up * H * 0.5f + T * 0.0008f, b + up * H }, 0.0024f, 0.0021f, 8, new Color(0.82f, 0.74f, 0.66f));
            // 箭头木牌：圆角五边形（一头尖）挤出厚度；一块指向前方（家），一块略低、斜着指向玩家
            var arrow = new List<Vector2>();
            void Arc(float cx, float cy, float r, float a0, float a1) { for (int k = 0; k <= 3; k++) { float a = Mathf.Lerp(a0, a1, k / 3f) * Mathf.Deg2Rad; arrow.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r)); } }
            float L = 0.034f, Hh = 0.0062f, rc = 0.0016f;
            Arc(-L * 0.5f + rc, -Hh + rc, rc, 180, 270);         // 左下
            Arc(L * 0.28f, -Hh + rc, rc, 270, 330);               // 右下 → 箭头斜边
            Arc(L * 0.5f - rc * 0.6f, 0, rc * 0.8f, -50, 50);     // 箭头尖
            Arc(L * 0.28f, Hh - rc, rc, 30, 90);                  // 右上
            Arc(-L * 0.5f + rc, Hh - rc, rc, 90, 180);            // 左上
            void Board(Vector3 c, Vector3 dir, float tilt)
            {
                var rot = Quaternion.LookRotation(Vector3.Cross(dir, up), up) * Quaternion.Euler(0, 0, tilt);   // 局部 X = dir
                wood.Extrude(arrow, 0.0028f, c + dir * 0.012f, rot, Color.white);
            }
            Board(b + up * (H - 0.009f), T, 3);
            Board(b + up * (H - 0.024f), (-path.Outward(s) * 0.9f - T * 0.3f).normalized, -5);
            // 脚边
            var r = new System.Random(3);
            for (int i = 0; i < 3; i++)
            {
                float a = 0.8f + i * 1.3f; var q = b + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (0.012f + 0.004f * i);
                mush.Mushroom(q, 0.006f - 0.0013f * i, i == 1 ? SeasonDirector.Hex("#d9a066") : SeasonDirector.Hex("#c8402f"));
            }
            for (int i = 0; i < 2; i++)
            {
                var q = b - T * (0.018f + 0.008f * i) + path.Outward(s) * 0.006f * i; float rr = 0.007f - 0.002f * i;
                stone.Ellipsoid(q + up * rr * 0.3f, new Vector3(rr * 1.2f, rr * 0.75f, rr), Quaternion.Euler(0, i * 50, 0), new Color(0.92f, 0.9f, 0.86f), q, 10, 7);
            }
            wood.Build("StartSign", parent, FeltLibrary.Get("Wood"));
            mush.Build("StartMushrooms", parent, FeltLibrary.Get("DecorWarm"));
            stone.Build("StartStones", parent, FeltLibrary.Get("IslandRockSlab"));
        }

        // ───────── 根须 ─────────
        static void BuildRoots(LevelLayout lay, PathMap path, Transform parent)
        {
            var cb = new MeshCombiner();
            int count = Mathf.RoundToInt((float)lay.L * 4.5f);
            for (int i = 0; i < count; i++)
            {
                double s = 0.1 + i / (double)count * (lay.L - 0.2) + 0.08 * (Hash(i * 3.3f) - 0.5f);
                bool gap = false;
                foreach (var g in lay.Gates) if (IsGap(g.Type) && s > g.S0 - 0.02 && s < g.S1 + 0.02) gap = true;
                if (gap) continue;
                float u = 0.06f * (Hash(i * 7.1f) - 0.5f);
                var p = path.Pos(s, u);
                float yB = path.Y0 + SmoothHeight(lay, s) - 0.11f;
                float len = 0.07f + 0.14f * Hash(i * 2.2f);
                var pts = new List<Vector3>();
                for (int k = 0; k <= 5; k++)
                {
                    float t = k / 5f;
                    pts.Add(new Vector3(p.x + 0.025f * Mathf.Sin(i + t * 4) * t, yB - len * t, p.z + 0.025f * Mathf.Cos(i * 2 + t * 3) * t));
                }
                cb.Tube(pts, 0.0045f * (1 + Hash(i)), 0.0012f, 6);
            }
            cb.Build("Roots", parent, FeltLibrary.Get("Root"));
        }

        /// <summary>冬天：木框外沿下面挂一排长短不一的冰凌（只在冬天长出来）。</summary>
        static void BuildIcicles(LevelLayout lay, PathMap path, Transform root)
        {
            var mc = new MeshCombiner();
            var rnd = new System.Random(63);
            float R() => (float)rnd.NextDouble();
            for (double s = -0.1; s < lay.L + 0.15; s += 0.012 + 0.012 * R())
            {
                bool gap = false;
                foreach (var g in lay.Gates) if (IsGap(g.Type) && s > g.S0 - 0.03 && s < g.S1 + 0.03) gap = true;
                foreach (var g in lay.Gates) if (IsWater(g.Type) && s > g.S0 - 0.02 && s < g.S1 + 0.02) gap = true;
                if (gap || R() < 0.35f) continue;
                foreach (int side in new[] { -1, 1 })
                {
                    if (R() < 0.4f) continue;
                    float eu = EdgeU(lay, s, side) + side * (RimT + 0.0008f);
                    var p = path.Pos(s, eu); p.y = TopY(lay, path, s, EdgeU(lay, s, side), out _, out _) - RimDown + 0.001f;
                    int n = 1 + rnd.Next(3);
                    for (int k = 0; k < n; k++)
                    {
                        var q = p + path.Tangent(s) * (k - n / 2f) * 0.003f;
                        float h = 0.006f + 0.016f * R() * R();
                        mc.Cone(q, Vector3.down, 0.0016f + 0.0008f * R(), h, 6, q, new Color(0.9f, 0.96f, 1f));
                    }
                }
            }
            var go = mc.Build("Icicles", root, FeltLibrary.Get("DecorWinter"), false);
            if (go) go.AddComponent<SeasonDecor>().mask = new Vector4(0, 0, 0, 1);
        }

        /// <summary>断崖口：崖沿一串探出来的苔团和垂下的草，岩壁上嵌几块突出的石头。</summary>
        static void BuildGapCliffs(Transform root)
        {
            var moss = new MeshCombiner(); var grass = new MeshCombiner(); var rock = new MeshCombiner();
            var rnd = new System.Random(57);
            float R() => (float)rnd.NextDouble();
            foreach (var (p, n) in gapEdges)
            {
                if (R() < 0.8f)
                {
                    float mr = 0.004f + 0.005f * R();
                    var mp = p + n * mr * 0.25f - Vector3.up * mr * 0.35f;
                    float g = 0.86f + 0.16f * R();
                    moss.Lump(mp, new Vector3(mr * 1.3f, mr * 0.7f, mr * 1.1f), R() * 10, new Color(g, g, g), p, 12, 8);
                }
                if (R() < 0.5f)
                    for (int b = 0; b < 3; b++)
                    {
                        var side = Vector3.Cross(Vector3.up, n).normalized * (R() - 0.5f) * 0.6f;
                        var d = (n + side + Vector3.down * (0.4f + 0.6f * R())).normalized;     // 草从崖口往外、往下耷拉
                        float gg = 0.85f + 0.2f * R();
                        grass.Blade(p - Vector3.up * 0.001f, (n + Vector3.up * 0.4f).normalized, d, 0.012f + 0.01f * R(), 0.0015f, new Color(gg, gg, gg), p, 3);
                    }
            }
            foreach (var (p, n) in gapFaces)
            {
                if (R() > 0.06f) continue;
                float rr = R() < 0.3f ? 0.007f + 0.006f * R() : 0.003f + 0.003f * R();
                float g = 0.8f + 0.18f * R();
                rock.Lump(p - n * rr * 0.55f - Vector3.up * rr * 0.4f + Vector3.Cross(Vector3.up, n) * (R() - 0.5f) * 0.01f, new Vector3(rr * (1 + 0.6f * R()), rr * (0.55f + 0.4f * R()), rr), R() * 10, new Color(g, g * 0.97f, g * 0.92f), p, 10, 7);
            }
            gapEdges.Clear(); gapFaces.Clear();
            moss.Build("GapMoss", root, FeltLibrary.Get("IslandGrass"), FeltLibrary.Get("FoliageFuzz"));
            grass.Build("GapGrass", root, FeltLibrary.Get("Tuft"));
            rock.Build("GapRocks", root, FeltLibrary.Get("IslandRockSlab"));
        }

        /// <summary>岛底：在土面上随机嵌一些半埋的石块和小卵石（按三角形面积抽样，石块沿法线一半埋进土里）。</summary>
        static void BuildUnderStones(Transform root)
        {
            var mc = new MeshCombiner();
            var rnd = new System.Random(41);
            float R() => (float)rnd.NextDouble();
            foreach (Transform piece in root)
            {
                var mf = piece.GetComponent<MeshFilter>(); if (!mf) continue;
                var m = mf.sharedMesh; if (m.subMeshCount < 2) continue;
                var v = m.vertices; var tri = m.GetTriangles(SubSoil);
                int nTri = tri.Length / 3;
                int count = Mathf.Min(110, nTri / 60);
                for (int k = 0; k < count; k++)
                {
                    int t = rnd.Next(nTri) * 3;
                    Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]];
                    var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-12f) continue; n.Normalize();
                    if (n.y > 0.2f) n = -n;                            // 土面朝外（朝下 / 朝侧面）
                    if (n.y > -0.35f) continue;                         // 只放在朝下的土面上（别嵌到木框边上）
                    float r1 = R(), r2 = R(); if (r1 + r2 > 1) { r1 = 1 - r1; r2 = 1 - r2; }
                    var p = a + (b - a) * r1 + (c - a) * r2;
                    float rr = R() < 0.3f ? 0.012f + 0.01f * R() : 0.005f + 0.004f * R();
                    float g = 0.62f + 0.25f * R();
                    var rot = Quaternion.FromToRotation(Vector3.up, n);
                    mc.Lump(p - n * rr * 0.5f, new Vector3(rr * 1.25f, rr * 0.75f, rr), R() * 10, new Color(g, g * 0.95f, g * 0.88f), p, 8, 5);
                }
            }
            mc.Build("UnderStones", root, FeltLibrary.Get("IslandRockSlab"), false);
        }

        /// <summary>把一组接触阴影建成物体（不投影、不受光）；mask 不为空时挂季节开关。</summary>
        static void BuildShadows(MeshCombiner sh, string name, Transform parent, Vector4? mask = null)
        {
            if (sh.VertexCount == 0) return;
            var go = sh.Build(name, parent, Resources.Load<Material>("Felt/ContactShadow"), false);
            var mr = go.GetComponent<MeshRenderer>(); mr.receiveShadows = false;
            if (mask.HasValue) go.AddComponent<SeasonDecor>().mask = mask.Value;
        }

        // ───────── 岛面装饰 ─────────
        static void BuildDecor(LevelLayout lay, PathMap path, Transform parent)
        {
            var rnd = new System.Random(7);
            float R() => (float)rnd.NextDouble();
            bool Free(double s)
            {
                foreach (var g in lay.Gates) if (IsWater(g.Type) && s > g.S0 - 0.05 && s < g.S1 + 0.05) return false;
                foreach (var g in lay.Gates)
                {
                    if (IsGap(g.Type) && s > g.S0 - 0.06 && s < g.S1 + 0.06) return false;     // 断口两头在收圆
                    if ((g.Type == GateType.Pond || g.Type == GateType.Pit) && s > g.S0 - 0.02 && s < g.S1 + 0.02) return false;
                }
                foreach (var l in lay.Ledges) if (System.Math.Abs(s - l.at) < 0.035) return false;
                return true;
            }
            Vector3 Spot(out double s, out float u, float centerAvoid = 0.035f)
            {
                for (int guard = 0; guard < 60; guard++)
                {
                    s = R() * lay.L; if (!Free(s)) continue;
                    u = Mathf.Lerp(EdgeU(lay, s, -1) + 0.012f, EdgeU(lay, s, 1) - 0.012f, R());
                    if (Mathf.Abs(u) < centerAvoid && R() < 0.85f) continue; // 小路中间少放
                    if (Mathf.Abs(u - PathCenter(s)) < PathHalf(s) + 0.006f && centerAvoid > 0) continue; // 小径上不长花草
                    var p = path.Pos(s, u); p.y = TopY(lay, path, s, u, out _, out _);
                    return p;
                }
                s = 0; u = 0; return path.Pos(0);
            }
            float area = (float)lay.L;
            // 按权重挑点：w(s,u) 越大越容易落在那里（花聚到花坡、蘑菇聚到树下、卵石聚到石头园）
            Vector3 SpotW(System.Func<double, float, float> w, float centerAvoid = 0.035f)
            {
                for (int g = 0; g < 40; g++) { var p = Spot(out double ss, out float uu, centerAvoid); if (R() < w(ss, uu)) return p; }
                return Spot(out _, out _, centerAvoid);
            }
            float FlowerW(double s2, float u2) => 0.12f + 0.88f * Mathf.Max(VigWeight(lay, s2, u2, VigType.Meadow, 1.8f), 0.45f * VigWeight(lay, s2, u2, VigType.Orchard, 1.6f));
            float MushW(double s2, float u2) => 0.08f + 0.92f * Mathf.Max(VigWeight(lay, s2, u2, VigType.Copse, 1.6f), VigWeight(lay, s2, u2, VigType.Orchard, 1.4f));
            float PebbleW(double s2, float u2) => 0.25f + 0.75f * VigWeight(lay, s2, u2, VigType.Rocks, 1.8f);
            var shWarm = new MeshCombiner(); var shAll = new MeshCombiner(); var shSpring = new MeshCombiner(); var shSummer = new MeshCombiner(); var shAutumn = new MeshCombiner();

            // 草丛：5~8 片细长、渐尖、往外弯的毛毡草叶（中间的高、外圈的矮而更弯；跟着草地四季色）
            var tufts = new MeshCombiner();
            for (int i = 0; i < area * 80; i++)
            {
                var p = Spot(out _, out _);
                shWarm.ShadowBlob(p + Vector3.up * 0.0005f, 0.0095f, 0.0095f, 0.2f);
                int blades = 6 + rnd.Next(4);
                float hMax = 0.015f + R() * 0.011f, a0 = R() * 6.28f;
                for (int b = 0; b < blades; b++)
                {
                    float a = a0 + b * 2.39996f, k = b / (float)blades;                // 黄金角散开
                    var outDir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float len = hMax * (1 - 0.45f * k) * (0.85f + 0.3f * R());
                    var up = (Vector3.up + outDir * (0.15f + 0.45f * k)).normalized;
                    float g = 0.86f + R() * 0.22f;
                    tufts.Blade(p + outDir * 0.0016f * k - Vector3.up * 0.0008f, up, outDir, len, 0.0016f + 0.0007f * R(), new Color(g, g, g), p, 3);
                }
            }
            tufts.Build("Tufts", parent, FeltLibrary.Get("Tuft"));

            // 春花：五瓣小花（粉 / 白 / 浅紫）
            var spring = new MeshCombiner();
            Color[] sc = { SeasonDirector.Hex("#ffa9c6"), SeasonDirector.Hex("#fff6ea"), SeasonDirector.Hex("#d6b8ff"), SeasonDirector.Hex("#ffd6e6") };
            for (int i = 0; i < area * 26; i++) { var p = SpotW(FlowerW); shSpring.ShadowBlob(p + Vector3.up * 0.0005f, 0.0065f, 0.0065f, 0.22f); Flower(spring, p, sc[rnd.Next(sc.Length)], SeasonDirector.Hex("#ffd166"), 0.0075f + R() * 0.003f, R()); }
            spring.Build("SpringFlowers", parent, FeltLibrary.Get("DecorSpring"));

            // 夏花：雏菊 + 黄花
            var summer = new MeshCombiner();
            Color[] mc = { SeasonDirector.Hex("#fffaf0"), SeasonDirector.Hex("#ffd84d"), SeasonDirector.Hex("#ff8f6b") };
            for (int i = 0; i < area * 18; i++) { var p = SpotW(FlowerW); shSummer.ShadowBlob(p + Vector3.up * 0.0005f, 0.0065f, 0.0065f, 0.22f); Flower(summer, p, mc[rnd.Next(mc.Length)], SeasonDirector.Hex("#f2a93b"), 0.0085f + R() * 0.003f, R()); }
            summer.Build("SummerFlowers", parent, FeltLibrary.Get("DecorSummer"));

            // 落叶：扁平的叶片（橙 / 红 / 黄）
            var leaves = new MeshCombiner();
            Color[] lc = { SeasonDirector.Hex("#d9813f"), SeasonDirector.Hex("#b9553a"), SeasonDirector.Hex("#dfac57"), SeasonDirector.Hex("#a86c3e"), SeasonDirector.Hex("#c99a4a") };
            for (int i = 0; i < area * 70; i++) { var p = SpotW((s2, u2) => 0.3f + 0.7f * Mathf.Max(VigWeight(lay, s2, u2, VigType.Orchard, 1.8f), VigWeight(lay, s2, u2, VigType.Copse, 1.8f)), 0); leaves.Leaf(p + Vector3.up * 0.0015f, R() * 360, 0.0075f + R() * 0.004f, lc[rnd.Next(lc.Length)] * (0.92f + 0.12f * R()), R()); }
            leaves.Build("FallenLeaves", parent, FeltLibrary.Get("DecorAutumn"));

            // 小蘑菇（秋）
            var mush = new MeshCombiner();
            for (int i = 0; i < area * 6; i++) { var p = SpotW(MushW); shAutumn.ShadowBlob(p + Vector3.up * 0.0005f, 0.01f, 0.01f, 0.35f); mush.Mushroom(p, 0.007f + R() * 0.004f, R() < 0.6f ? SeasonDirector.Hex("#c8402f") : SeasonDirector.Hex("#b07a4a")); }
            mush.Build("Mushrooms", parent, FeltLibrary.Get("DecorAutumn"));

            // 雪团（冬）
            var snow = new MeshCombiner();
            for (int i = 0; i < area * 30; i++) { var p = Spot(out _, out _, 0); float r = 0.011f + R() * 0.011f; snow.Lump(p - Vector3.up * r * 0.25f, new Vector3(r, r * 0.38f, r * (0.8f + 0.3f * R())), R() * 10, Color.white, p, 12, 7); }   // 圆润的雪团（底部埋进地里）
            snow.Build("SnowLumps", parent, FeltLibrary.Get("DecorWinter"));

            // 卵石（四季都在）
            var pebbles = new MeshCombiner();
            for (int i = 0; i < area * 14; i++) { var p = SpotW(PebbleW); float g = 0.7f + R() * 0.2f; float pr = 0.005f + R() * 0.006f; pebbles.Lump(p - Vector3.up * pr * 0.25f, new Vector3(pr * 1.15f, pr * 0.55f, pr * 0.9f), R() * 10, new Color(g, g * 0.97f, g * 0.92f), p, 10, 7); shAll.ShadowBlob(p + Vector3.up * 0.0005f, pr * 1.9f, pr * 1.7f, 0.42f); }
            pebbles.Build("Pebbles", parent, FeltLibrary.Get("Pebble"));

            BuildShadows(shAll, "ContactShadows", parent);
            BuildShadows(shWarm, "ContactShadowsTufts", parent, new Vector4(1, 1, 0.85f, 0));
            BuildShadows(shSpring, "ContactShadowsSpring", parent, new Vector4(1, 0.12f, 0, 0));
            BuildShadows(shSummer, "ContactShadowsSummer", parent, new Vector4(0.15f, 1, 0.05f, 0));
            BuildShadows(shAutumn, "ContactShadowsAutumn", parent, new Vector4(0, 0, 1, 0.1f));
            foreach (Transform t in parent)
            {
                var mr = t.GetComponent<MeshRenderer>();
                if (!mr || !mr.sharedMaterial || !mr.sharedMaterial.HasProperty("_SeasonScale") || mr.sharedMaterial.GetFloat("_SeasonScale") < 0.5f) continue;
                var sd = t.gameObject.GetComponent<SeasonDecor>(); if (!sd) sd = t.gameObject.AddComponent<SeasonDecor>();
                sd.mask = mr.sharedMaterial.GetVector("_SeasonMask");
            }

            void Flower(MeshCombiner mc, Vector3 p, Color petal, Color core, float r, float rot)
            {
                // 毛毡小花：微弯的花茎带一片叶子，花瓣是上卷的小碗、每片深浅略不同，花心是一颗圆鼓的毛球
                var top = p + Vector3.up * (0.006f + r * 1.1f);
                var bend = new Vector3(Mathf.Cos(rot * 9), 0, Mathf.Sin(rot * 9)) * r * 0.25f;
                var stemC = new Color(0.62f, 0.8f, 0.45f);
                mc.Tube(new[] { p - Vector3.up * 0.001f, Vector3.Lerp(p, top, 0.5f) + bend, top }, 0.0011f, 0.0009f, 6, stemC, p);
                var lp = Vector3.Lerp(p, top, 0.35f) + bend * 0.6f;
                var leafDir = new Vector3(Mathf.Cos(rot * 6.28f + 2), 0, Mathf.Sin(rot * 6.28f + 2));
                mc.LeafShape(lp + leafDir * r * 0.35f, Quaternion.LookRotation(leafDir + Vector3.up * 0.5f), r * 0.75f, r * 0.24f, r * 0.05f, stemC, p, 6, 4);
                int np = 5 + (rot > 0.6f ? 1 : 0);
                for (int k = 0; k < np; k++)
                {
                    float a = rot * 6.28f + k * 6.2832f / np;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float tone = 0.9f + 0.16f * Mathf.Repeat(Mathf.Sin(k * 12.9f + rot * 78) * 43.7f, 1);
                    var pr = Quaternion.LookRotation(d + Vector3.up * 0.32f, Vector3.up);
                    mc.LeafShape(top + d * r * 0.08f, pr, r * 1.05f, r * 0.42f, r * 0.11f, petal * tone, p, 6, 4);
                }
                mc.Ellipsoid(top + Vector3.up * r * 0.12f, new Vector3(r * 0.3f, r * 0.22f, r * 0.3f), Quaternion.identity, core, p, 8, 5);
            }
        }
    }
}
