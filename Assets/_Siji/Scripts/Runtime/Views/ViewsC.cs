// 谜题点表现（三）：冰瀑、蘑菇弹床、蒲公英崖；以及家、浆果、季节玻璃罩。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    // ───────── 冰瀑：只有冬天冻成冰阶才爬得上去 ─────────
    public class IcefallView : GateView
    {
        Transform water, pool, ice; Material waterM, poolM; float k, poolIce, flowV = 1; Vector3 iceS;
        readonly List<Transform> steps = new List<Transform>();
        float[] stepQ;   // 每一级冰阶冻出来的程度
        // 每一级冻好就登记那一级（不等整片冰阶都冻好）：刺猬走到坎脚时前两级已经能踩，不会从冰块里穿过去
        public override IEnumerable<Transform> Supports() { if (stepQ == null) yield break; for (int i = 0; i < steps.Count && i < stepQ.Length; i++) if (stepQ[i] > 0.97f) yield return steps[i]; }
        double s0, ds; float[] stepTop;
        /// <summary>冰阶表面在小路中线 s 处的高度（建好时对着冰阶模型逐点量一遍；没有冰阶的地方返回很低的值）。</summary>
        public float StepTop(double s)
        {
            if (stepTop == null) return -9;
            double f = (s - s0) / ds; int i = (int)System.Math.Floor(f);
            if (i < 0 || i >= stepTop.Length - 1) return -9;
            float a = stepTop[i], b = stepTop[i + 1];
            if (a < -8 || b < -8) return Mathf.Max(a, b);
            return Mathf.Lerp(a, b, (float)(f - i));
        }

        protected override void Build()
        {
            var (at, foot, top) = Ledge();
            float H = top - foot, W = Width(at) * 0.7f;
            // 贴着坎面往下流的水帘
            waterM = VK.NewWater(VK.Hex("#8cc6f2"), VK.Hex("#4f93d8"), 1.0f);
            // 水帘：贴着（外凸的）崖面往下流，离崖面 3 毫米；上沿从崖顶探出一点、下沿落进水潭
            int dir = G.H > 0 ? -1 : 1;
            var tan = Path.Tangent(at);
            const int NU = 10, NV = 8;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= NU; i++)
                for (int j = 0; j <= NV; j++)
                {
                    float fu = i / (float)NU, fv = j / (float)NV;
                    float u = Mathf.Lerp(-W / 2, W / 2, fu) * (1 - 0.06f * fv * fv);          // 往下只收一点点（收太多两边露出崖面的缝）
                    float y = Mathf.Lerp(top - 0.002f, foot + 0.001f, fv);
                    var (p, n) = IslandBuilder.CliffPoint(Lay, Path, at, dir, u, y);
                    p += n * (0.003f + 0.004f * fv * fv);                                      // 越往下离崖面越远一点（水往外冲）
                    if (j == 0) p += -n * 0.006f + Vector3.up * 0.004f;   // 上沿翻过崖顶、搭在崖顶上（水是从上面流下来的，不留缝）
                    v.Add(p); uv.Add(new Vector2(fu, -fv * H / 0.1f));
                }
            for (int i = 0; i < NU; i++)
                for (int j = 0; j < NV; j++)
                {
                    int a = i * (NV + 1) + j, b = a + NV + 1;
                    tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh { name = "Curtain" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            if (Vector3.Dot(m.normals[NV / 2], tan * dir) < 0) { tri.Reverse(); m.SetTriangles(tri, 0); m.RecalculateNormals(); }
            waterM.SetFloat("_SelfLit", 0.6f);
            water = VK.MeshWith("Curtain", Root, m, waterM);
            // 坎下的小水潭：椭圆形，贴着崖脚
            poolM = VK.NewWater(VK.Hex("#6fb4ea"), VK.Hex("#3f86d6"), 0.1f);
            {
                var pv = new List<Vector3>(); var puv = new List<Vector2>(); var pt = new List<int>();
                var (c0, _) = IslandBuilder.CliffPoint(Lay, Path, at, dir, 0, foot + 0.002f);
                var cen = c0 + tan * dir * 0.03f; cen.y = foot + 0.0015f;
                var O = Path.Outward(at);
                { float cth = Mathf.Atan2(cen.x, cen.z); double cs = (cth - Path.Theta0) * Path.R; float cu = new Vector2(cen.x, cen.z).magnitude - Path.R; cen.y = IslandBuilder.TopY(Lay, Path, cs, cu, out _, out _) + 0.0012f; }
                pv.Add(cen); puv.Add(new Vector2(0.5f, 0));
                const int N = 28;
                for (int k = 0; k <= N; k++)
                {
                    float a = k / (float)N * Mathf.PI * 2;
                    float rr = 1 + 0.08f * Mathf.Sin(a * 3 + 1);
                    var q = cen + O * Mathf.Cos(a) * W * 0.55f * rr + tan * dir * Mathf.Sin(a) * 0.034f * rr;
                    float qth = Mathf.Atan2(q.x, q.z); double qs = (qth - Path.Theta0) * Path.R; float qu = new Vector2(q.x, q.z).magnitude - Path.R;
                    q.y = IslandBuilder.TopY(Lay, Path, qs, qu, out _, out _) + 0.0012f;   // 贴地
                    pv.Add(q); puv.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(a), Mathf.Sin(a) * 0.3f));
                    if (k < N) { pt.Add(0); pt.Add(k + 1); pt.Add(k + 2); }
                }
                var pm = new Mesh { name = "Pool" }; pm.SetVertices(pv); pm.SetUVs(0, puv); pm.SetTriangles(pt, 0); pm.RecalculateNormals();
                if (pm.normals[0].y < 0) { pt.Reverse(); pm.SetTriangles(pt, 0); pm.RecalculateNormals(); }
                pm.RecalculateBounds();
                pool = VK.MeshWith("Pool", Root, pm, poolM);
            }
            // 冬天的冰阶（程序化）：5 级圆角冰块，台阶面朝刺猬来的方向，台面一层薄雪、前沿挂小冰凌；每级单独一个节点，从下往上一级级冻出来
            ice = VK.Node("Ice", Root);
            {
                const int n = 5; const float run = 0.016f;
                int low = G.H > 0 ? -1 : 1;                       // 低的一侧在 s 的哪个方向
                float rise = H / n, w = Mathf.Min(W, 0.085f);
                for (int i = 0; i < n; i++)
                {
                    float d0 = run * (n - 1 - i) - (i == n - 1 ? 0.008f : 0.002f), d1 = run * (n - i);
                    double sc = at + low * (d0 + d1) * 0.5;
                    var node = VK.Node("Step" + i, ice);
                    var pp = Path.Pos(sc, 0); pp.y = foot - 0.003f; node.localPosition = pp;
                    var O = Path.Outward(sc);
                    var q = Quaternion.LookRotation(O, Vector3.up); node.localRotation = q;
                    float xs = Mathf.Sign(Vector3.Dot(q * Vector3.right, Path.Tangent(sc) * low));
                    float half = (d1 - d0) * 0.5f, h = rise * (i + 1) + 0.003f, rf = Mathf.Min(0.004f, rise * 0.4f);
                    // 侧视轮廓（a = 往低处的距离，前沿顶角圆一点）
                    var ol = new List<Vector2> { new Vector2(-half, 0), new Vector2(half, 0) };
                    for (int k = 0; k <= 4; k++) { float an = k / 4f * Mathf.PI * 0.5f; ol.Add(new Vector2(half - rf + Mathf.Sin(an) * rf * 0 + Mathf.Cos(an) * rf, h - rf + Mathf.Sin(an) * rf)); }
                    ol.Add(new Vector2(-half, h));
                    var pts = new List<Vector2>(); foreach (var o in ol) pts.Add(new Vector2(o.x * xs, o.y));
                    if (xs < 0) pts.Reverse();
                    var mc = new MeshCombiner();
                    var col = Color.Lerp(VK.Hex("#bfe3fb"), VK.Hex("#e8f6ff"), i / (float)(n - 1));
                    mc.Extrude(pts, w * (1 - 0.04f * i), Vector3.zero, Quaternion.identity, col);
                    // 台面薄雪（靠里一点，不盖住前沿的冰色）
                    var sp = new Vector3(xs * -half * 0.15f, h + 0.0004f, 0);
                    mc.Ellipsoid(sp, new Vector3(half * 0.75f, 0.0014f, w * 0.36f), Quaternion.identity, Color.white, sp, 12, 5);
                    // 前沿挂的小冰凌
                    for (int k = 0; k < 5; k++)
                    {
                        float z = (k / 4f - 0.5f) * w * 0.8f + 0.003f * Mathf.Sin(k * 2.3f + i);
                        var cp = new Vector3(xs * (half + 0.0006f), h - rf * 0.6f, z);
                        mc.Cone(cp, Vector3.down, 0.0016f, 0.006f + 0.005f * Mathf.Abs(Mathf.Sin(k * 1.9f + i)), 5, cp, VK.Hex("#dff2ff"));
                    }
                    var mt = VK.MeshObj("Block", node, mc, "Ice"); mt.localPosition = Vector3.zero; mt.localRotation = Quaternion.identity;
                    steps.Add(node);
                }
            }
            iceS = ice.localScale;
            SampleSteps(at, top);
        }

        /// <summary>沿小路中线从上往下打射线量冰阶表面（临时 MeshCollider，量完就删），刺猬踩冰阶时贴着它走。</summary>
        void SampleSteps(double at, float top)
        {
            var cols = new List<MeshCollider>();
            foreach (var mf in ice.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh) { var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; cols.Add(c); }
            Physics.SyncTransforms();
            s0 = at - 0.09; ds = 0.0015; int n = (int)(0.12 / ds);
            stepTop = new float[n];
            for (int i = 0; i < n; i++)
            {
                var p = Path.Pos(s0 + i * ds, 0); p.y = top + 0.05f;
                var w = Root.TransformPoint(p);
                float best = -9;
                foreach (var c in cols)
                    if (c.Raycast(new Ray(w, Vector3.down), out var hit, 0.4f)) best = Mathf.Max(best, Root.InverseTransformPoint(hit.point).y);
                stepTop[i] = best;
            }
            foreach (var c in cols) Object.DestroyImmediate(c);
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            // 冬天水帘慢慢冻住、冰阶从下往上一级级长出来；开春冰阶慢慢化掉、水又流下来
            k = VK.Damp(k, se == Season.Winter ? 1 : 0, 1.2f, dt);
            VK.SetVisible(ice, k > 0.01f);
            for (int i = 0; i < steps.Count; i++)
            {
                // 第 i 级在 k ∈ [i/(n+1), (i+2)/(n+1)] 时冻出来（从下往上）；冻好时轻轻鼓一下
                float q = Mathf.Clamp01((k * (steps.Count + 1) - i) / 2f), e = q * q * (3 - 2 * q) + 0.06f * Mathf.Sin(q * Mathf.PI);
                if (stepQ == null || stepQ.Length != steps.Count) stepQ = new float[steps.Count];
                stepQ[i] = q;
                VK.SetVisible(steps[i], q > 0.01f);
                steps[i].localScale = new Vector3(Mathf.Lerp(0.85f, 1, q), Mathf.Max(0.01f, e), Mathf.Lerp(0.7f, 1, q));
            }
            VK.SetVisible(water, k < 0.98f);
            waterM.SetFloat("_Alpha", 0.85f * (1 - k) * (se == Season.Autumn ? 0.6f : 1));
            waterM.SetFloat("_Ice", k);
            flowV = VK.Damp(flowV, se == Season.Spring ? 1.6f : se == Season.Winter ? 0.05f : 1.0f, 1.2f, dt);
            waterM.SetFloat("_Flow", flowV);
            poolIce = VK.Damp(poolIce, se == Season.Winter ? 1 : 0, 1.3f, dt);
            poolM.SetFloat("_Ice", poolIce);
        }
    }

    // ───────── 蘑菇弹床：秋天长出大蘑菇，按一下把刺猬弹上坎顶 ─────────
    public class MushView : GateView
    {
        Transform m, deco; float k, squash; Vector3 mS; float foot;

        public override IEnumerable<Handle> Handles() { if (m && m.gameObject.activeSelf) yield return H("press", m.position + Vector3.up * 0.05f, 0.055f, m); }

        protected override void Build()
        {
            var (at, f, top) = Ledge(); foot = f;
            m = VK.Prop("Mushroom_Big", Root);
            if (!m) m = VK.Ball("Mush", Root, Vector3.zero, new Vector3(0.036f, 0.025f, 0.036f), "RedFruit");
            else PropFit.Height(m, 0.06f);
            VK.Place(m, Path, at - 0.068, 0, 0, 20);
            m.localPosition = new Vector3(m.localPosition.x, foot, m.localPosition.z);
            mS = m.localScale;
            OutlineKit.Add(m, OutlineKit.Cream);
            // 蘑菇脚下：一圈草丛 + 两三朵小蘑菇（跟着大蘑菇一起长出来）
            var mc = new MeshCombiner(); var c0 = m.localPosition;
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2 + Mathf.Sin(i * 3.1f) * 0.2f, rr = 0.026f + 0.006f * Mathf.Sin(i * 1.7f);
                var p = c0 + new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr); p.y = foot - 0.001f;
                var od = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                mc.Blade(p, (Vector3.up + od * 0.3f).normalized, od, 0.012f + 0.006f * Mathf.Abs(Mathf.Sin(i * 2.3f)), 0.0018f, VK.Hex(i % 3 == 0 ? "#8fb85a" : "#6f9a42"), p, 3);
            }
            foreach (var (a, sz, col) in new[] { (0.6f, 0.007f, "#c8402f"), (2.1f, 0.0055f, "#d9a066"), (4.0f, 0.0045f, "#c8402f") })
            {
                var p = c0 + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.034f;
                mc.Mushroom(p, sz, VK.Hex(col));
            }
            deco = VK.MeshObj("Deco", Root, mc, "FeltWhite");
        }

        public float PlatformY => foot + 0.058f * k * (1 - 0.35f * squash);
        public override IEnumerable<Transform> Obstacles() { if (k > 0.97f) yield return m; }
        public double StandS => G.At - 0.068;
        public override void OnEvent(SimEvent e) { if (e.Type == "bounce" || e.Type == "squish") squash = 1; }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            k = VK.Damp(k, st != null && st.Mush ? 1 : 0, 1.4f, dt);   // 蘑菇从土里慢慢顶出来 / 慢慢瘪下去
            VK.SetVisible(m, k > 0.03f);
            Grower.Set(deco, k);
            squash = Mathf.Max(0, squash - dt * 3);
            float sq = Mathf.Sin(squash * Mathf.PI);
            m.localScale = Vector3.Scale(mS, new Vector3(k * (1 + 0.25f * sq), k * (1 - 0.35f * sq), k * (1 + 0.25f * sq)));
        }
    }

    // ───────── 蒲公英崖：春天扇风，刺猬抓着绒球飘过缺口 ─────────
    public class DandeView : GateView
    {
        readonly List<(Transform pl, Transform flower, Transform puff)> plants = new List<(Transform, Transform, Transform)>();
        Transform carry; float y0, y1, gust;
        readonly List<(float plant, float flower, float puff)> pk = new List<(float, float, float)>();

        // 四株绒球都是交互点（提示说“看着路边的蒲公英”，看哪株都行；以前只有第一株能点）
        public override IEnumerable<Handle> Handles() { foreach (var (pl, flower, puff) in plants) if (puff && pl.gameObject.activeInHierarchy) yield return H("wave", puff.position, 0.12f, puff); }

        protected override void Build()
        {
            y0 = BaseY(G.S0); y1 = BaseY(G.S1);
            for (int i = 0; i < 4; i++)
            {
                var pl = VK.Node("Dandelion", Root);
                // 种在崖边岸上、小路两侧（S0 是崖口：以前种在 S0 之后，一半悬在崖面外）；刺猬停在 S0 的路中间等风，不能贴着花茎：左右各两株，离中线 6~9 厘米
                double ps = G.S0 - 0.03 - (i % 2) * 0.018;
                VK.Place(pl, Path, ps, (i < 2 ? -1 : 1) * (0.062f + (i % 2) * 0.024f));
                pl.localPosition = new Vector3(pl.localPosition.x, BaseY(ps) - 0.002f, pl.localPosition.z);
                float h = 0.045f + (i % 3) * 0.01f;
                var mc = new MeshCombiner();
                mc.Tube(new List<Vector3> { Vector3.zero, new Vector3(0.002f, h * 0.5f, 0), new Vector3(0, h, 0) }, 0.0018f, 0.0014f, 6, Color.white, Vector3.zero);
                VK.MeshObj("Stem", pl, mc, "Stem");
                // 夏天的黄花：一圈细长花瓣 + 花心
                var fm = new MeshCombiner();
                for (int k = 0; k < 14; k++) { float a = k / 14f * 360; fm.LeafShape(Vector3.zero, Quaternion.Euler(-12, a, 0), 0.011f, 0.0024f, 0.0008f, k % 2 == 0 ? VK.Hex("#f5c531") : VK.Hex("#f0b524"), Vector3.zero, 6, 4); }
                fm.Ellipsoid(Vector3.up * 0.001f, new Vector3(0.0035f, 0.002f, 0.0035f), Quaternion.identity, VK.Hex("#d9952a"), Vector3.zero, 10, 6);
                var flower = VK.MeshObj("Bloom", pl, fm, "FeltWhite"); flower.localPosition = new Vector3(0, h, 0);
                // 春天的绒球：一根根种子伞
                var puff = PropKit.DandelionPuff(pl, 0.0145f); puff.localPosition = new Vector3(0, h, 0);
                // 底部一圈锯齿叶（贴地的莲座）
                var lm = new MeshCombiner();
                for (int k = 0; k < 6; k++)
                {
                    float a = k / 6f * 360 + i * 20;
                    var rot = Quaternion.Euler(-8, a, 0);
                    for (int j = 0; j < 3; j++) lm.LeafShape(rot * new Vector3(0, 0.001f, 0.006f + j * 0.005f), rot * Quaternion.Euler(0, (j % 2 == 0 ? 1 : -1) * 22, 0), 0.008f, 0.0035f, 0.0009f, VK.Hex("#5f9a3a"), Vector3.zero, 8, 4);
                }
                VK.MeshObj("Rosette", pl, lm, "Stem");
                var hull = VK.Ball("Hull", puff, Vector3.zero, Vector3.one * 0.0145f * 0.72f, "Fluff", new Color(0.97f, 0.95f, 0.9f));
                OutlineKit.Add(hull, OutlineKit.Cream);   // 只描外轮廓：给绒球里的小圆球描边（交互点，看着它时描边变亮）
                plants.Add((pl, flower, puff));
            }
            carry = PropKit.DandelionPuff(Root, 0.03f, 120);
            VK.SetVisible(carry, false);
        }

        public override void OnEvent(SimEvent e) { if (e.Type == "float" || e.Type == "puff") gust = 1; }

        public Vector3 HogPos(float k)
        {
            var p = Path.Pos(G.S0 + G.Len * k, Mathf.Sin(k * 9) * 0.01f);
            p.y = Mathf.Lerp(y0, y1, k * k) + Mathf.Sin(k * Mathf.PI) * 0.05f;
            return p;
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            gust = Mathf.Max(0, gust - dt * 1.2f);
            for (int i = 0; i < plants.Count; i++)
            {
                var (pl, flower, puff) = plants[i];
                // 冬天整棵慢慢缩进雪里；开春先结绒球、入夏绒球散掉开出黄花，都是慢慢长 / 慢慢收
                while (pk.Count <= i) pk.Add((1, 0, 0));
                var (a0, b0, c0) = pk[i];
                float ph = i * 0.18f;
                a0 = VK.Damp(a0, se != Season.Winter ? 1 : 0, 1.2f, dt);
                b0 = VK.Damp(b0, se == Season.Summer ? 1 : 0, 1.3f - ph, dt);
                c0 = VK.Damp(c0, se == Season.Spring ? 1 : 0, 1.3f - ph, dt);
                pk[i] = (a0, b0, c0);
                VK.SetVisible(pl, a0 > 0.01f);
                pl.localScale = Vector3.one * Mathf.Max(0.001f, a0 * a0 * (3 - 2 * a0));
                Grower.Set(flower, b0);
                Grower.Set(puff, c0);
                pl.localRotation = Path.Rot(G.S0) * Quaternion.Euler(0, 0, (Mathf.Sin(T * 2 + i) * 0.06f + gust * 0.4f) * Mathf.Rad2Deg);
            }
            bool flying = sim != null && sim.Hog.Mode == HogMode.Fly && sim.Hog.Next == G.Gi;
            VK.SetVisible(carry, flying);
            if (flying)
            {
                var p = HogPos((float)sim.Hog.Prog);
                carry.localPosition = p + Vector3.up * 0.06f;
                VK.SetVisible(plants[0].puff, false);   // 被扇的那朵（交互点挂在 0 号上）被栗子带走
            }
        }
    }

    // ───────── 家：小路尽头的毛毡土丘小屋 ─────────
    public class HomeView
    {
        public Transform Root;
        /// <summary>最后一关门口等栗子的家人（谢幕时一起蹦）。</summary>
        public readonly List<Transform> Family = new List<Transform>();
        // 豪华家的四季变化
        readonly List<Transform> flowers = new List<Transform>(); readonly List<float> flowerK = new List<float>();
        readonly List<Transform> apples = new List<Transform>(); readonly List<float> appleK = new List<float>();
        readonly List<Transform> smoke = new List<Transform>(); Vector3 chimTop;
        Transform shadeTree; TreeAnim shadeA;
        readonly List<float> famYs = new List<float>();
        bool grandOn, firstTick = true; float seasonT, wonT, smokeK, T;
        Season lastSe = (Season)(-1);
        /// <summary>栗子到家后这么久，三只刺猬一起转过来看玩家。</summary>
        public const float LookPlayerAt = 2.2f;
        public HomeView(LevelLayout lay, PathMap path, Transform parent, bool grand = false)
        {
            Root = VK.Prop("Home_Burrow", parent);
            if (!Root) Root = VK.Ball("Home", parent, Vector3.zero, new Vector3(0.09f, 0.07f, 0.08f), "IslandGrass");
            else PropFit.Height(Root, grand ? 0.16f : 0.12f);   // 最后一关的家比平时高一些（放大后面积和高度都明显更大）
            double s = lay.L;
            var p = IslandBuilder.HomePos(lay, path);
            Root.localPosition = new Vector3(p.x, IslandBuilder.TopY(lay, path, s + 0.07, 0, out _, out _) - 0.009f, p.z);   // 底座埋进小圆坡
            // 模型的门朝 -X（朝向 -Tangent 时门对着玩家）；转到“来路和玩家之间”的方向
            var T = path.Tangent(s); var O = path.Outward(s);
            var doorDir = (-T * 0.75f - O * 0.65f).normalized;
            Root.localRotation = Quaternion.FromToRotation(-O, doorDir) * Quaternion.LookRotation(-T, Vector3.up);
            // 门前一串踏脚石：从小路拐向门口
            var door = p + doorDir * 0.1f;
            var start = path.Pos(lay.HomeS + 0.01, 0);
            var mc = new MeshCombiner();
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                var q = Vector3.Lerp(start, door, t) + Vector3.Cross(Vector3.up, door - start).normalized * 0.01f * Mathf.Sin(t * Mathf.PI);
                double qs = path.Lay.L; float qu = 0;
                // 求 q 对应的 (s, u)：用极坐标
                float th = Mathf.Atan2(q.x, q.z); qs = (th - path.Theta0) * path.R; qu = new Vector2(q.x, q.z).magnitude - path.R;
                if (qs > lay.L) { var e = path.Pos(lay.L); qs = lay.L + Vector3.Dot(q - e, T); qu = Vector3.Dot(q - e, O); }
                q.y = IslandBuilder.TopY(lay, path, qs, qu, out _, out _) + 0.0012f;
                float r = 0.0085f + 0.0015f * Mathf.Sin(i * 2.7f);
                mc.Ellipsoid(q, new Vector3(r * 1.2f, 0.0022f, r), Quaternion.Euler(0, i * 37, 0), new Color(0.93f, 0.91f, 0.86f), q, 12, 6);
            }
            VK.MeshObj("DoorStones", parent, mc, "IslandRockSlab");
            // 门边一丛红蘑菇，房后两团灌木（灌木跟四季色）
            Vector3 G(Vector3 w) { float th = Mathf.Atan2(w.x, w.z); double ws = (th - path.Theta0) * path.R; float wu = new Vector2(w.x, w.z).magnitude - path.R; if (ws > lay.L) { var e = path.Pos(lay.L); ws = lay.L + Vector3.Dot(w - e, T); wu = Vector3.Dot(w - e, O); } w.y = IslandBuilder.TopY(lay, path, ws, wu, out _, out _); return w; }
            var side = Vector3.Cross(Vector3.up, doorDir).normalized;
            var mu = new MeshCombiner();
            var m0 = G(p + doorDir * 0.085f + side * 0.06f);
            mu.Mushroom(m0, 0.011f, SeasonDirector.Hex("#c8402f"));
            mu.Mushroom(G(m0 + side * 0.014f + doorDir * 0.006f), 0.007f, SeasonDirector.Hex("#c8402f"));
            mu.Mushroom(G(m0 - side * 0.01f + doorDir * 0.012f), 0.0055f, SeasonDirector.Hex("#d9a066"));
            VK.MeshObj("DoorMushrooms", parent, mu, "DecorWarm");
            var bu = new MeshCombiner();
            for (int i = 0; i < 2; i++)
            {
                var c = G(p - doorDir * 0.1f + side * (i == 0 ? 0.07f : -0.08f));
                for (int k = 0; k < 4; k++)
                {
                    float a = k * 1.7f + i, r = (k == 0 ? 0.017f : 0.011f);
                    var q = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (k == 0 ? 0 : 0.013f);
                    bu.Lump(G(q) - Vector3.up * 0.002f, new Vector3(r * 1.12f, r * 0.92f, r * 1.12f), a * 3 + i, new Color(0.9f + 0.05f * k, 0.9f + 0.05f * k, 0.9f + 0.05f * k), q, 14, 10);
                }
            }
            bu.Build("HomeBushes", parent, FeltLibrary.Get("Foliage"), FeltLibrary.Get("FoliageFuzz"));
            Path0 = path.Pos(lay.HomeS, 0);
            if (grand) BuildGrand(lay, path, parent, p, doorDir, side);
        }

        /// <summary>每帧（LevelView 调用）：se = 现在浮岛显示的季节，hog = 栗子（浮岛本地坐标）。</summary>
        public void Tick(float dt, Season se, Sim sim, Transform hog)
        {
            if (!grandOn) return;
            T += dt;
            if (se != lastSe) { lastSe = se; seasonT = 0; }
            seasonT += dt;
            bool snap = firstTick; firstTick = false;
            // 春：花一朵朵开出来（夏天还开着，秋天谢一半，冬天没了）
            float ft = se == Season.Spring || se == Season.Summer ? 1 : se == Season.Autumn ? 0.45f : 0;
            for (int i = 0; i < flowers.Count; i++)
            {
                bool go = snap || ft < flowerK[i] || se != Season.Spring || seasonT > 0.15f + i * 0.09f;
                if (go) flowerK[i] = snap ? ft : VK.Damp(flowerK[i], ft, 3.5f, dt);
                Grower.Set(flowers[i], flowerK[i]);
                VK.SetVisible(flowers[i], flowerK[i] > 0.02f);
            }
            // 夏：大树（树叶跟着季节着色器换装）
            if (shadeA != null) TreeKit.Season(shadeA, se, false, snap ? 99 : dt);
            // 秋：篮子里一颗颗堆满红果
            float at = se == Season.Autumn ? 1 : 0;
            for (int i = 0; i < apples.Count; i++)
            {
                bool go = snap || at < appleK[i] || seasonT > 0.2f + i * 0.12f;
                if (go) appleK[i] = snap ? at : VK.Damp(appleK[i], at, 4f, dt);
                apples[i].localScale = Vector3.one * Mathf.Max(0.001f, appleK[i]);
                VK.SetVisible(apples[i], appleK[i] > 0.02f);
            }
            // 冬：烟囱冒起炊烟
            smokeK = snap ? (se == Season.Winter ? 1 : 0) : VK.Damp(smokeK, se == Season.Winter ? 1 : 0, 1.5f, dt);
            for (int i = 0; i < smoke.Count; i++)
            {
                float f = Mathf.Repeat(T * 0.3f + i * 0.37f, 1f);   // 三团错开节奏
                smoke[i].localPosition = chimTop + Vector3.up * f * 0.055f + new Vector3(Mathf.Sin(f * 4 + i) * 0.004f, 0, 0);
                float sc = smokeK * Mathf.Sin(f * Mathf.PI) * (0.7f + f * 0.8f);
                smoke[i].localScale = Vector3.one * Mathf.Max(0.001f, sc);
                VK.SetVisible(smoke[i], sc > 0.02f);
            }
            // 家人：一直看着栗子；栗子走到 45 厘米内就开心地蹦；到家后一起蹦一会儿，然后三只一起转过来看玩家
            wonT = sim != null && sim.Won ? wonT + dt : 0;
            for (int i = 0; i < Family.Count; i++)
            {
                var fam = Family[i]; if (!fam) continue;
                var pos = fam.localPosition;
                Vector3 look;
                if (wonT > LookPlayerAt) look = -new Vector3(pos.x, 0, pos.z);
                else look = hog ? hog.localPosition - pos : -new Vector3(pos.x, 0, pos.z);
                look.y = 0;
                if (look.sqrMagnitude > 1e-6f) fam.localRotation = Quaternion.Slerp(fam.localRotation, Quaternion.LookRotation(look.normalized, Vector3.up), 1 - Mathf.Exp(-dt * 5));
                bool seeing = hog && (hog.localPosition - pos).magnitude < 0.45f;
                bool hop = (seeing || wonT > 0) && wonT < LookPlayerAt + 0.6f;
                float hy = hop ? Mathf.Abs(Mathf.Sin(T * 7f + i * 1.4f)) * 0.012f : 0;
                pos.y = Mathf.Lerp(pos.y, famYs[i] + hy, 1 - Mathf.Exp(-dt * 25)); fam.localPosition = pos;
                var hv = fam.GetComponent<HedgehogView>(); if (hv) { hv.walking = false; hv.curlTarget = 0; }
            }
        }

        /// <summary>最后一关的家：比普通关卡大一圈，门口一座挂着四季小灯笼的矮木拱门、一圈四季小花、一侧一棵大树、另一侧一只果篮，
        /// 屋顶冒烟，两位家人坐在门口的小圆坡上等栗子。所有位置都按实际模型网格量出来，不凭包围盒猜（渲染器把滚动动画的包围盒放大了一倍多）。</summary>
        Vector3 Path0;
        void BuildGrand(LevelLayout lay, PathMap path, Transform parent, Vector3 p, Vector3 doorDir, Vector3 side)
        {
            Root.localScale *= 1.45f;
            // 实测（放大后）：房子底边一圈门廊半径约 0.165、高 0.03；门面在前方 0.07 处。烟囱口 = 网格最高点。
            const float Porch = 0.165f;
            var front = doorDir;
            chimTop = p + Vector3.up * 0.2f;
            foreach (var m in Root.GetComponentsInChildren<MeshFilter>())
            {
                if (!m.name.StartsWith("LOD0") || !m.sharedMesh || !m.sharedMesh.isReadable) continue;
                float best = -9;
                foreach (var v in m.sharedMesh.vertices) { var w = parent.InverseTransformPoint(m.transform.TransformPoint(v)); if (w.y > best) { best = w.y; chimTop = w; } }
                chimTop.y += 0.003f;
            }
            // 世界点 → 小路坐标 (s, u)：取离家最近的那一圈
            (double, float) SU(Vector3 w)
            {
                float th = Mathf.Atan2(w.x, w.z);
                double sw = Mathf.DeltaAngle(path.Theta(lay.L) * Mathf.Rad2Deg, th * Mathf.Rad2Deg) * Mathf.Deg2Rad * path.R + lay.L;
                return (sw, new Vector2(w.x, w.z).magnitude - path.R);
            }
            Vector3 G(Vector3 w) { var (ws, wu) = SU(w); w.y = IslandBuilder.TopY(lay, path, ws, wu, out _, out _); return w; }
            bool OnIsland(Vector3 w, float margin) { var (ws, wu) = SU(w); return ws < lay.L + 0.16 && Mathf.Abs(wu) < IslandBuilder.WidthAt(lay, ws) * 0.5f - margin; }
            Vector3 At(float f, float sd) => G(p + front * f + side * sd);
            Vector3 SP(double ss, float uu) => G(path.Pos(ss, uu));   // 直接按小路坐标取岛面点（不会落到岛外）
            Color H(string h) => SeasonDirector.Hex(h);
            string[] four = { "#f49fbc", "#ffcc45", "#ee8038", "#8cccf7" };   // 春夏秋冬
            var wood = H("#8a5a36");
            var am = new MeshCombiner();
            var mcFlow = new MeshCombiner();   // 四季小花单独建：Tick 里春开秋谢
            // 拱门：立在门廊前沿外的草地上，家人站在拱门下
            // 门正前方偏 +side 一点：门朝岛内侧，-side 那头紧挨岛沿
            float archH = 0.085f, half = 0.05f, archS = 0.03f;   // 家人（高约 4.5 厘米）头顶和灯笼之间留足空
            var la = At(Porch + 0.02f, archS + half); var ra = At(Porch + 0.02f, archS - half);
            am.Tube(new[] { la, la + Vector3.up * archH }, 0.0032f, 0.0028f, 7, wood, la);
            am.Tube(new[] { ra, ra + Vector3.up * archH }, 0.0032f, 0.0028f, 7, wood, ra);
            am.Tube(new[] { la + Vector3.up * archH, ra + Vector3.up * archH }, 0.0026f, 0.0026f, 7, wood, la);
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                var q = Vector3.Lerp(la, ra, t) + Vector3.up * (archH - 0.009f) + side * Mathf.Sin(t * Mathf.PI * 2) * 0.002f;
                am.Ellipsoid(q, new Vector3(0.0048f, 0.0064f, 0.0048f), Quaternion.identity, H(four[i % 4]), q, 9, 7);
                am.Cylinder(q + Vector3.up * 0.005f, q + Vector3.up * 0.008f, 0.0016f, wood, q, 6);   // 灯笼小盖
            }
            // 门前一圈四季小花（门口通道空出来）：半径 0.115，按极坐标 (s,u) 摆，每朵根部贴岛面
            // 房子几乎占满岛宽，花只能种在门廊前的半圈草地上：两层弧，拱门下、小路上空出来
            // 回家小路两旁一路种过来（栗子走最后一段时两边的花一朵朵开）；避开木牌、果篮、大树、拱门
            var avoid = new[] { SP(lay.L - 0.2, 0.065f), SP(lay.L - 0.2, -0.1f), SP(lay.L - 0.1, 0.115f) };
            for (int i = 0; i < 24; i++)
            {
            double fs = lay.L - 0.34 + (i / 2) * 0.026 + (i % 2) * 0.011;
            float fu0 = IslandBuilder.PathCenter(fs) + (i % 2 == 0 ? 1 : -1) * (IslandBuilder.PathHalf(fs) + 0.016f + 0.006f * Mathf.Sin(i * 1.7f));
            var w = path.Pos(fs, fu0);
            if (Vector3.Distance(w, p) < Porch + 0.02f) continue;   // 门廊上不种
            if (Mathf.Abs(Vector3.Dot(w - p, side) - archS) < half + 0.015f && Vector3.Dot(w - p, front) > 0 && Vector3.Distance(w, p) < Porch + 0.06f) continue;   // 拱门和家人那块让出来
            bool near = false; foreach (var av in avoid) if (Vector3.Distance(new Vector3(w.x, 0, w.z), new Vector3(av.x, 0, av.z)) < 0.03f) near = true;
            if (near || !OnIsland(w, 0.012f)) continue;
            float a = i * 47f;
                // 网格建在花根本地坐标里（物体放在花根）：Tick 缩放时从根部长出来，不会往浮岛中心缩
                var root = G(w) - Vector3.up * 0.001f; var f0 = Vector3.zero; float hh = 0.02f + 0.005f * Mathf.Sin(i * 2.3f); var q = Vector3.up * hh;
                var fl = mcFlow; int fi = flowers.Count;
                fl.Tube(new[] { f0, q }, 0.0013f, 0.0011f, 6, H("#5f9c45"), f0);
                fl.LeafShape(f0 + Vector3.up * 0.006f, Quaternion.Euler(0, a + 40, 50), 0.009f, 0.0038f, 0.0011f, H("#6fae4a"), f0, 6, 4);
                for (int k = 0; k < 5; k++) { float pa = k / 5f * 360 + i * 17; fl.LeafShape(q, Quaternion.Euler(-70, pa, 0), 0.0105f, 0.0068f, 0.0014f, H(four[fi % 4]), q, 6, 4); }
                fl.Ellipsoid(q + Vector3.up * 0.0015f, Vector3.one * 0.0038f, Quaternion.identity, H("#fff4c8"), q, 7, 5);
                // 单独成对象，好让 Tick 一朵朵打开
                var one = VK.MeshObj("Flower" + fi, parent, fl, "DecorWarm", false); one.localPosition = root;
                flowers.Add(one); flowerK.Add(0);
                mcFlow = new MeshCombiner();
            }
            // 房边一棵大树（另一侧，夏长叶冬落叶——TreeKit 自带的换季换装）：放在 -side 方向、房子轮廓外
            var treeP = SP(lay.L - 0.1, 0.115f);   // 小路外侧、家的斜前方（房子后面没有岛面了）
            shadeTree = TreeKit.Make("TreeLeaf", parent, 0.13f, out shadeA);
            shadeTree.localPosition = treeP; shadeTree.localRotation = Quaternion.Euler(0, 37, 0);
            // 树下一只果篮（+side 方向、拱门外侧）：秋天一颗颗堆满
            var basketP = SP(lay.L - 0.2, -0.1f);   // 小路内侧，栗子回家路上先看到
            var bk = new MeshCombiner();
            // 编织篮：半埋的扁圆篮身 + 三道编织圈 + 一道提手
            bk.Ellipsoid(basketP + Vector3.up * 0.004f, new Vector3(0.019f, 0.012f, 0.019f), Quaternion.identity, H("#a87b44"), basketP, 16, 10);
            for (int r3 = 0; r3 < 3; r3++)
            {
                float yy = 0.006f + r3 * 0.0045f, rr = 0.019f * Mathf.Sqrt(Mathf.Max(0.05f, 1 - Mathf.Pow((yy - 0.004f) / 0.012f, 2))) + 0.0006f;
                var ring = new List<Vector3>(); for (int k = 0; k <= 20; k++) { float aa = k / 20f * Mathf.PI * 2; ring.Add(basketP + new Vector3(Mathf.Cos(aa) * rr, yy, Mathf.Sin(aa) * rr)); }
                bk.Tube(ring, 0.0013f, 0.0013f, 5, H(r3 == 2 ? "#7d5228" : "#96682f"), basketP);
            }
            var hs2 = Vector3.Cross(Vector3.up, path.Tangent(lay.L)).normalized;
            var hnd = new List<Vector3>(); for (int k = 0; k <= 10; k++) { float t = k / 10f; hnd.Add(basketP + hs2 * Mathf.Lerp(0.017f, -0.017f, t) + Vector3.up * (0.014f + 0.022f * Mathf.Sin(t * Mathf.PI))); }
            bk.Tube(hnd, 0.0016f, 0.0016f, 6, H("#7d5228"), basketP);
            VK.MeshObj("Basket", parent, bk, "FeltWhite");
            for (int i = 0; i < 6; i++)
            {
                float aa = i * 1.9f, rr = 0.008f + 0.007f * (i % 2);
                var q = basketP + new Vector3(Mathf.Cos(aa) * rr, 0.017f + 0.005f * (i / 3), Mathf.Sin(aa) * rr);
                var mcA = new MeshCombiner();
                mcA.Ellipsoid(Vector3.zero, Vector3.one * 0.0062f, Quaternion.identity, H(i % 3 == 0 ? "#e8b23a" : "#d1402f"), Vector3.zero, 9, 7);
                var ap = VK.MeshObj("Apple" + i, parent, mcA, "FeltWhite", false); ap.localPosition = q;   // 网格在果子中心：缩放时原地鼓出来
                apples.Add(ap); appleK.Add(0);
            }
            // 拱门左柱旁一块“家”的小木牌
            var signP = SP(lay.L - 0.2, 0.065f);   // 小路外沿，路标
            var signMc = new MeshCombiner();
            signMc.Tube(new[] { signP, signP + Vector3.up * 0.042f }, 0.0019f, 0.0019f, 6, H("#a87b44"), signP);
            signMc.Extrude(UIShapes.SuperEllipse(0.024f, 0.015f, 4, 32), 0.003f, signP + Vector3.up * 0.036f, Quaternion.LookRotation(-path.Tangent(lay.L), Vector3.up), H("#a87b44"));
            VK.MeshObj("Sign", parent, signMc, "FeltWhite", false);
            // 烟囱口的三团烟（初始位置；Tick 里往上飘）
            for (int i = 0; i < 3; i++)
            {
                var mcS = new MeshCombiner();
                mcS.Ellipsoid(Vector3.zero, Vector3.one * 0.012f, Quaternion.identity, new Color(0.96f, 0.96f, 0.96f), Vector3.zero, 9, 7);   // Tick 每帧摆到烟囱口上方
                var s3 = VK.MeshObj("Smoke" + i, parent, mcS, "FeltWhite", false);
                smoke.Add(s3); VK.SetVisible(s3, false);
            }
            VK.MeshObj("GrandDecor", parent, am, "FeltWhite");
            grandOn = true;
            // 两位家人：坐在门口的小圆坡上（栗子从坡脚回家，第一眼就看到它们）
            var hp = Resources.Load<GameObject>("Props/Hedgehog");
            if (hp)
                foreach (var (off, sc) in new[] { (0.028f, 0.8f), (-0.03f, 0.6f) })
                {
                    var f = Object.Instantiate(hp, parent, false).transform; f.name = "Family";
                    var fp = At(Porch + 0.025f, archS + off);
                    f.localPosition = fp;
                    f.localRotation = Quaternion.LookRotation(doorDir, Vector3.up);
                    f.localScale = hp.transform.localScale * sc;
                    Family.Add(f); famYs.Add(fp.y);
                }
        }
    }

    // ───────── 浆果：小路上 / 谜题点上的蓝紫色浆果串，慢慢转、上下浮 ─────────
    public class BerryView
    {
        public string Id; public Transform T; Vector3 basePos, baseS; float t, k, showK = 1; string state = "idle";
        /// <summary>挂在机关上的浆果：每帧问它现在该在哪（世界坐标）；返回 null = 那个东西现在不在（缩没）。</summary>
        public System.Func<Vector3?> Anchor;
        /// <summary>捡到时飞去的地方（面板上的果袋，世界坐标）；由 SijiUI 设置，没有就原地弹一下。</summary>
        public static System.Func<Vector3?> FlyTo;
        /// <summary>有浆果飞进果袋了（SijiUI 让数字鼓一下、第一次弹说明）。</summary>
        public static System.Action Arrived;
        Vector3 popFrom;
        public BerryView(string id, Transform parent, Vector3 pos)
        {
            Id = id; basePos = pos; t = Random.value * 6;
            T = PropKit.Berry(parent, 0.026f);   // 程序化毛毡蓝莓串 + 奶油色描边
            T.name = "Berry " + id; baseS = T.localScale;
            T.localPosition = pos;
        }
        /// <summary>以前已经拿过的浆果：直接不出现（不播弹出动画）。</summary>
        public void SetGone() { state = "gone"; VK.SetVisible(T, false); }
        public void Tick(float dt, bool got, bool missed)
        {
            t += dt;
            if (got && state == "idle") { state = "pop"; k = 0; popFrom = T.position; SijiAudio.I?.Play("reward", T.position); }
            if (!got && missed && state == "idle") state = "missed";
            if (state == "idle")
            {
                Vector3? at = Anchor != null ? Anchor() : (Vector3?)null;
                if (Anchor != null && at.HasValue && T.parent) basePos = T.parent.InverseTransformPoint(at.Value);
                showK = Mathf.MoveTowards(showK, Anchor == null || at.HasValue ? 1 : 0, dt * 3);   // 挂的东西不在：慢慢缩没；回来了再长出来
                VK.SetVisible(T, showK > 0.02f);
                T.localScale = baseS * Mathf.Max(0.001f, showK * showK * (3 - 2 * showK));
                T.localPosition = basePos + Vector3.up * (0.012f + Mathf.Sin(t * 2.2f) * 0.004f);
                T.localRotation = Quaternion.Euler(0, t * 45, 0);
            }
            else if (state == "pop")
            {
                // 先往上跳一下，再沿弧线飞进面板上的果袋
                k += dt;
                var to = FlyTo != null ? FlyTo() : null;
                if (to.HasValue && k > 0.25f)
                {
                    float f = Mathf.Clamp01((k - 0.25f) / 0.55f), e = f * f * (3 - 2 * f);
                    var mid = (popFrom + to.Value) * 0.5f + Vector3.up * 0.12f;
                    var a = Vector3.Lerp(popFrom + Vector3.up * 0.04f, mid, e); var b = Vector3.Lerp(mid, to.Value, e);
                    T.position = Vector3.Lerp(a, b, e);
                    T.localScale = baseS * Mathf.Lerp(1.2f, 0.45f, e);
                    if (f >= 1) { state = "gone"; VK.SetVisible(T, false); Arrived?.Invoke(); }
                }
                else
                {
                    T.position = popFrom + Vector3.up * (0.04f * Mathf.Sin(Mathf.Min(1, k / 0.25f) * Mathf.PI * 0.5f));
                    T.localScale = baseS * (1 + 0.2f * Mathf.Min(1, k / 0.25f));
                    if (!to.HasValue && k > 0.6f) { state = "gone"; VK.SetVisible(T, false); Arrived?.Invoke(); }
                }
            }
            else if (state == "missed") VK.SetVisible(T, false);
        }
    }

    // ───────── 季节玻璃罩：罩住一个谜题点，里面停在罩住时的季节 ─────────
    public class JarView
    {
        public Transform Root; float k, baseScale = 1, lift, jarR; int gi = -1; Vector3 basePos;
        readonly LevelLayout lay; readonly PathMap path;
        public JarView(LevelLayout lay, PathMap path, Transform parent)
        {
            this.lay = lay; this.path = path;
            Root = VK.Prop("Jar", parent);
            if (!Root) Root = VK.Node("Jar", parent);
            VK.SetVisible(Root, false);
        }
        public void Tick(float dt, Sim sim)
        {
            var jar = sim?.Jar;
            k = VK.Damp(k, jar.HasValue ? 1 : 0, 6, dt);
            VK.SetVisible(Root, k > 0.02f);
            if (jar.HasValue && jar.Value.Gi != gi)
            {
                gi = jar.Value.Gi;
                var g = lay.Gates[gi];
                double c = (g.S0 + g.S1) / 2;
                var p = path.Pos(c); basePos = new Vector3(p.x, path.Height(g.S0) - 0.01f, p.z);
                baseScale = Mathf.Max(0.12f, (float)g.Len * 0.75f + 0.04f) / 0.16f;
                // 刚扣下时刺猬已经在附近：罩子直接出现在抬起的高度（不然从地面长出来会把刺猬罩进去）
                var d0 = GateView.HogLocal - basePos; d0.y = 0;
                lift = GateView.HogActive && d0.magnitude < baseScale * 0.16f * 0.6f + 0.32f ? Mathf.Max(0.16f, GateView.HogLocal.y - basePos.y + 0.07f) : 0;
                Root.localPosition = basePos + Vector3.up * lift;
                var sd = SeasonDirector.Instance;
                if (sd) sd.SetJar(true, Root.position, baseScale * 0.16f * Root.lossyScale.x, jar.Value.Season);
            }
            else if (!jar.HasValue && gi >= 0) { gi = -1; if (SeasonDirector.Instance) SeasonDirector.Instance.SetJar(false); }
            Root.localScale = Vector3.one * baseScale * Mathf.Max(0.001f, k);
            // 刺猬走近时罩子轻轻抬起来，让它从下面钻过去（罩子的季节效果不变），走远了再落回去
            if (gi >= 0)
            {
                var d = GateView.HogLocal - basePos; d.y = 0;
                if (jarR <= 0 && k > 0.5f) { var rs = Root.GetComponentsInChildren<Renderer>(); if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); jarR = Mathf.Max(b.extents.x, b.extents.z) / Mathf.Max(1e-4f, Root.lossyScale.x); } }
                float rad = jarR > 0 ? jarR * Root.lossyScale.x : baseScale * 0.16f * 0.6f;
                // 提早抬、抬高一点，刺猬经过时碰不到罩沿；罩在坎上时刺猬爬到坎顶会更高——罩沿始终比刺猬背高出 7 厘米
                float need = Mathf.Max(0.16f, GateView.HogLocal.y - basePos.y + 0.07f);
                lift = VK.Damp(lift, GateView.HogActive && d.magnitude < rad + 0.32f ? need : 0, 6, dt);
                Root.localPosition = basePos + Vector3.up * (lift + Mathf.Sin(Time.time * 2.2f) * 0.002f * Mathf.Min(1, lift / 0.16f));
            }
        }
    }
}
