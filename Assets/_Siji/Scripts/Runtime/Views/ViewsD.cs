// 谜题点表现（四）：乌龟渡口、鼹鼠地道、荷叶塘、秋千藤。全部是程序化毛毡造型。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    /// <summary>水道共用：和小河一样的水面 + 岛两侧垂下的水帘；秋冬冒一点热气（温泉 / 泉水，不结冰）。</summary>
    public abstract class WaterGateView : GateView
    {
        protected Transform surf; protected Material water; protected float waterY, baseY;
        readonly List<(Transform t, Vector3 p0, float ph)> steam = new List<(Transform, Vector3, float)>();
        float steamK;

        protected void BuildWater(Color shallow, Color deep, float flow)
        {
            double a = G.S0 + 0.012, b = G.S1 - 0.012;
            baseY = BaseY(G.S0);
            water = VK.NewWater(shallow, deep, flow);
            surf = VK.MeshWith("Water", Root, VK.Strip(Lay, Path, a - 0.02, b + 0.02, 0.5f, 20, 16, (s, u) => IslandBuilder.RiverShift(Lay, s, u), -0.0015f, (s, sd) => IslandBuilder.EdgeU(Lay, s, sd)), water);
            waterY = baseY - 0.012f;
            surf.localPosition = new Vector3(0, waterY, 0);   // 水面网格的顶点在 y = 0，摆到水位上
            foreach (int side in new[] { -1, 1 })
            {
                if (!RiverView.HasFall(Lay, Path, G, baseY, side)) continue;
                var fm = VK.NewWater(VK.Hex("#8cc6f2"), VK.Hex("#4f93d8"), 1.2f); fm.SetFloat("_Alpha", 0.92f);
                var fallT = VK.MeshWith("Fall", Root, RiverView.FallMesh(Lay, Path, G, baseY, a + 0.018, b - 0.018, side), fm);
                RiverView.FallDeco(fallT, Lay, Path, G, baseY, a + 0.018, b - 0.018, side);
            }
            // 热气：几团白色毛毡雾，慢慢往上飘、散开
            var rnd = new System.Random(G.Gi * 5 + 1);
            for (int i = 0; i < 5; i++)
            {
                double s = a + (b - a) * (0.15 + 0.7 * rnd.NextDouble()); float u = ((float)rnd.NextDouble() - 0.5f) * Width(s) * 0.6f;
                var p = Path.Pos(s + IslandBuilder.RiverShift(Lay, s, u), u); p.y = waterY + 0.004f;
                var b2 = VK.Ball("Steam", Root, p, new Vector3(0.006f, 0.004f, 0.006f), "FeltWhite", new Color(0.97f, 0.98f, 1f, 1));
                steam.Add((b2, p, (float)rnd.NextDouble() * 6));
            }
        }

        protected void TickWater(float dt, Season se, bool steamy)
        {
            water.SetFloat("_Flow", se == Season.Spring ? 0.55f : 0.35f);
            steamK = VK.Damp(steamK, steamy ? 1 : 0, 1.2f, dt);
            foreach (var (t, p0, ph) in steam)
            {
                float k = Mathf.Repeat(T * 0.25f + ph / 6f, 1);
                VK.SetVisible(t, steamK > 0.02f);
                t.localPosition = p0 + Vector3.up * k * 0.05f + Vector3.right * Mathf.Sin(k * 6 + ph) * 0.006f;
                t.localScale = Vector3.one * Mathf.Max(0.001f, (0.6f + 1.2f * k) * Mathf.Sin(k * Mathf.PI) * steamK);   // 雾团半径烘在网格里，这里是倍数
            }
        }
    }

    // ───────── 乌龟渡口：春夏点一下乌龟，它游到岸边驮刺猬过去；秋冬在岸边缩着头冬眠 ─────────
    public class TurtleView : WaterGateView
    {
        Transform turtle, head; readonly List<Transform> legs = new List<Transform>();
        Vector3 home, near, far, cur; float yaw, awake, swimT; bool wasFerry; float back = -1;
        const float A = 0.3f, B = 0.42f, C = 0.9f;   // 游过来 / 爬上背 / 驮过去 / 跳下来
        public const double Ferry = 0.08;
        public Vector3 Home => home; public Vector3 Near => near; public Vector3 Far => far;   // 巡检用

        public override IEnumerable<Handle> Handles() { if (turtle) yield return H("tap", turtle.position + Vector3.up * 0.02f, 0.06f, turtle); }

        protected override void Build()
        {
            BuildWater(VK.Hex("#6cc3c9"), VK.Hex("#3a8fa6"), 0.35f);
            double sm = (G.S0 + G.S1) / 2; float uh = Width(sm) * 0.26f;
            home = Path.Pos(sm + IslandBuilder.RiverShift(Lay, sm, uh) + 0.02, uh); home.y = waterY - 0.004f;
            // 接 / 放刺猬的位置：从岸边往河中间找，找到乌龟整个龟壳（半径约 5 厘米）都在水里的第一个点——河道是弯的、两岸不一样高，
            // 固定离岸几厘米时龟壳会插进岸里
            near = FirstInWater(G.S0 + 0.04, +1); near.y = home.y;
            far = FirstInWater(G.S1 - 0.04, -1); far.y = home.y;
            if (!InWater(home)) { home = Vector3.Lerp(near, far, 0.5f); home.y = waterY - 0.004f; }
            turtle = VK.Node("Turtle", Root);
            var mc = new MeshCombiner();
            var shell = VK.Hex("#7b9a45"); var dark = VK.Hex("#4e6c2b"); var rim = VK.Hex("#d1b072"); var skin = VK.Hex("#9cc06a");
            mc.Ellipsoid(new Vector3(0, 0.01f, 0), new Vector3(0.038f, 0.008f, 0.046f), Quaternion.identity, rim, Vector3.zero, 20, 6);   // 腹甲边
            mc.Ellipsoid(new Vector3(0, 0.014f, 0), new Vector3(0.034f, 0.022f, 0.042f), Quaternion.identity, shell, Vector3.zero, 20, 10);
            // 龟背上的一块块鳞甲
            mc.Ellipsoid(new Vector3(0, 0.034f, 0), new Vector3(0.012f, 0.004f, 0.014f), Quaternion.identity, dark, Vector3.zero, 10, 5);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2; var p = new Vector3(Mathf.Cos(a) * 0.021f, 0.028f, Mathf.Sin(a) * 0.026f);
                mc.Ellipsoid(p, new Vector3(0.009f, 0.003f, 0.01f), Quaternion.LookRotation(new Vector3(p.x, 0, p.z)) * Quaternion.Euler(-30, 0, 0), dark, Vector3.zero, 10, 5);
            }
            VK.MeshObj("Shell", turtle, mc, "FeltWhite");
            head = VK.Node("Head", turtle); head.localPosition = new Vector3(0, 0.013f, 0.046f);
            var hm = new MeshCombiner();
            hm.Ellipsoid(new Vector3(0, 0.003f, 0.01f), new Vector3(0.011f, 0.01f, 0.014f), Quaternion.identity, skin, Vector3.zero, 12, 8);
            foreach (int sx in new[] { -1, 1 }) hm.Ellipsoid(new Vector3(sx * 0.006f, 0.008f, 0.017f), Vector3.one * 0.0022f, Quaternion.identity, VK.Hex("#2a211c"), Vector3.zero, 8, 5);
            hm.Ellipsoid(new Vector3(0, 0.0f, 0.023f), new Vector3(0.004f, 0.0012f, 0.002f), Quaternion.identity, VK.Hex("#7a5a4a"), Vector3.zero, 8, 4);   // 小嘴
            VK.MeshObj("Face", head, hm, "FeltWhite");
            foreach (var (x, z) in new[] { (-1, 1), (1, 1), (-1, -1), (1, -1) })
            {
                var l = VK.Node("Leg", turtle); l.localPosition = new Vector3(x * 0.03f, 0.008f, z * 0.03f);
                var lm = new MeshCombiner(); lm.Ellipsoid(new Vector3(x * 0.008f, 0, z * 0.004f), new Vector3(0.011f, 0.004f, 0.008f), Quaternion.Euler(0, x * z * 30, 0), skin, Vector3.zero, 10, 5);
                VK.MeshObj("Flipper", l, lm, "FeltWhite"); legs.Add(l);
            }
            OutlineKit.Add(turtle, OutlineKit.Cream);
            turtle.localScale = Vector3.one * 1.3f;   // 驮得下刺猬的大乌龟
            cur = home; turtle.localPosition = home;
        }

        /// <summary>c 周围一圈（龟壳大小）下面的岸都在水面以下。</summary>
        bool InWater(Vector3 c, float r = 0.052f)
        {
            for (int k = 0; k < 16; k++)
            {
                float a = k / 16f * Mathf.PI * 2; var q = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r * 1.15f);
                float th = Mathf.Atan2(q.x, q.z); double qs = (th - Path.Theta0) * Path.R; float qu = new Vector2(q.x, q.z).magnitude - Path.R;
                if (IslandBuilder.TopY(Lay, Path, qs, qu, out _, out _) > waterY - 0.002f) return false;
            }
            return true;
        }
        /// <summary>从 s0 往河中间（dir）一点点挪，返回第一个龟壳整个在水里的位置（找不到就用河中间）。</summary>
        Vector3 FirstInWater(double s0, int dir)
        {
            double mid = (G.S0 + G.S1) / 2;
            for (double s = s0; dir > 0 ? s < mid : s > mid; s += dir * 0.004)
                foreach (float u in new[] { 0f, 0.01f, -0.01f, 0.02f, -0.02f })
                {
                    var p = Path.Pos(s + IslandBuilder.RiverShift(Lay, s, u), u); p.y = waterY;
                    if (InWater(p)) return p;
                }
            var m = Path.Pos(mid, 0); m.y = waterY; return m;
        }

        public override void OnEvent(SimEvent e) { if (e.Type == "turtleSwim") swimT = 1.4f; }

        /// <summary>乌龟在第 k 段渡河里的位置（浮岛本地坐标）。</summary>
        Vector3 TurtleAt(float k)
        {
            if (k < A) return Vector3.Lerp(home, near, Mathf.SmoothStep(0, 1, k / A));
            if (k < B) return near;
            if (k < C) return Vector3.Lerp(near, far, Mathf.SmoothStep(0, 1, (k - B) / (C - B)));
            return far;
        }

        public Vector3 HogPos(float k)
        {
            var g0 = Path.Pos(G.S0); g0.y = BaseY(G.S0);
            var g1 = Path.Pos(G.S1); g1.y = BaseY(G.S1);
            var backTop = TurtleAt(k) + Vector3.up * 0.047f;
            if (k < A) return g0;
            if (k < B) { float q = (k - A) / (B - A); var p = Vector3.Lerp(g0, backTop, q); p.y += Mathf.Sin(q * Mathf.PI) * 0.025f; return p; }
            if (k < C) return backTop + Vector3.up * Mathf.Sin(T * 3) * 0.0015f;
            { float q = (k - C) / (1 - C); var p = Vector3.Lerp(backTop, g1, q); p.y += Mathf.Sin(q * Mathf.PI) * 0.025f; return p; }
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            bool warm = se == Season.Spring || se == Season.Summer;
            TickWater(dt, se, !warm);
            awake = VK.Damp(awake, warm ? 1 : 0, 1.5f, dt);
            bool ferry = sim != null && sim.Hog.Mode == HogMode.Fly && sim.Hog.Next == G.Gi;
            Vector3 target;
            if (ferry) { float k = (float)sim.Hog.Prog; target = TurtleAt(k); wasFerry = true; back = -1; }
            else
            {
                if (wasFerry) { wasFerry = false; back = 0; }
                if (back >= 0) { back += dt / 3f; target = Vector3.Lerp(far, home, Mathf.SmoothStep(0, 1, back)); if (back >= 1) back = -1; }
                else
                {
                    // 醒着：在家附近慢慢转小圈；被点了：游一个小圈；睡着：沉一点、不动
                    swimT = Mathf.Max(0, swimT - dt);
                    float r = 0.008f + (swimT > 0 ? 0.02f : 0);
                    target = home + new Vector3(Mathf.Cos(T * (swimT > 0 ? 2.4f : 0.5f)) * r, 0, Mathf.Sin(T * (swimT > 0 ? 2.4f : 0.5f)) * r) * awake;
                    target.y = home.y - (1 - awake) * 0.007f;
                }
            }
            var mv = target - cur; mv.y = 0;
            cur = target;
            if (mv.sqrMagnitude > 1e-9f) yaw = Mathf.LerpAngle(yaw, Quaternion.LookRotation(mv).eulerAngles.y, Mathf.Min(1, dt * 6));
            turtle.localPosition = cur + Vector3.up * Mathf.Sin(T * 2.2f) * 0.0012f * awake;
            turtle.localRotation = Quaternion.Euler(Mathf.Sin(T * 1.7f) * 2 * awake, yaw, Mathf.Sin(T * 1.3f) * 2 * awake);
            // 头：醒着伸出来、睡着缩回去；脚：划水
            head.localScale = Vector3.one * Mathf.Lerp(0.35f, 1, awake);
            head.localPosition = new Vector3(0, 0.013f, Mathf.Lerp(0.034f, 0.046f, awake));
            float paddle = (mv.magnitude / Mathf.Max(dt, 1e-4f) > 0.005f ? 1 : 0.3f) * awake;
            for (int i = 0; i < legs.Count; i++) legs[i].localRotation = Quaternion.Euler(0, Mathf.Sin(T * 7 + i * 1.6f) * 28 * paddle, 0);
        }
    }

    // ───────── 鼹鼠地道：大石头挡路；点一下鼹鼠丘，鼹鼠在石头底下挖出地道（永久）；冬天土冻住了 ─────────
    public class MoleView : GateView
    {
        Transform rock, hill, snowCap, mole, holeA, holeB; readonly List<(Transform t, Vector3 v, float ph)> dirt = new List<(Transform, Vector3, float)>();
        float holeK, moleK, digT = -1, snowK; Vector3 hillP, holeAP, holeBP;
        public const double HoleIn = 0.03;   // 洞口离谜题两端多远（HogMotion 钻地道也用它）

        // 鼹鼠丘的网格顶点是按浮岛坐标建的（节点原点在岛心），交互点要用鼹鼠丘的实际位置 hillP（之前用节点原点 = 玩家脚下，看着鼹鼠不亮、点不到）
        public override IEnumerable<Handle> Handles() { if (hill) yield return H("tap", Root.TransformPoint(hillP + Vector3.up * 0.02f), 0.055f, hill); }
        public override IEnumerable<Transform> Obstacles() { if (rock) yield return rock; }

        protected override void Build()
        {
            double sm = (G.S0 + G.S1) / 2; float y = BaseY(sm);
            // 大石头：横在路上，旁边两块小一点的挡住两边
            var rm = new MeshCombiner();
            var stone = VK.Hex("#9a948a"); var moss = VK.Hex("#6f9a45");
            var c = Path.Pos(sm, 0); c.y = y - 0.004f;
            var rot = Path.Rot(sm);
            rm.Lump(c, rot * new Vector3(0.064f, 0.046f, 0.04f), 1.7f, stone, c, 18, 12);
            foreach (int sd in new[] { -1, 1 })
            {
                var p = Path.Pos(sm + 0.008 * sd, sd * Width(sm) * 0.28f); p.y = y - 0.004f;
                rm.Lump(p, rot * new Vector3(0.03f, 0.034f, 0.028f), 2.3f + sd, VK.Hex(sd < 0 ? "#8c867c" : "#a49e93"), p, 14, 10);
            }
            // 石头顶上几团青苔
            for (int i = 0; i < 6; i++) { var p = c + rot * new Vector3((i - 2.5f) * 0.016f, 0.05f - Mathf.Abs(i - 2.5f) * 0.004f, (i % 2 - 0.5f) * 0.012f); rm.Ellipsoid(p, new Vector3(0.008f, 0.003f, 0.007f), rot, moss, p, 8, 5); }
            rock = VK.MeshObj("Rock", Root, rm, "FeltWhite");
            // 鼹鼠丘：路边一堆土
            float uh = Width(sm) * 0.33f; double sh = G.S0 + 0.035;
            hillP = Path.Pos(sh, uh); hillP.y = IslandBuilder.TopY(Lay, Path, sh, uh, out _, out _);
            var hm = new MeshCombiner(); hm.Lump(hillP, new Vector3(0.026f, 0.017f, 0.026f), 4.1f, VK.Hex("#7a5236"), hillP, 14, 10);
            for (int i = 0; i < 7; i++) { var p = hillP + new Vector3(Mathf.Cos(i * 0.9f) * 0.024f, 0.002f, Mathf.Sin(i * 0.9f) * 0.024f); hm.Ellipsoid(p, Vector3.one * 0.004f, Quaternion.identity, VK.Hex("#6a462e"), p, 6, 4); }
            hill = VK.MeshObj("Molehill", Root, hm, "FeltWhite");
            OutlineKit.Add(hill, OutlineKit.Cream);
            snowCap = VK.Ball("Snow", Root, hillP + Vector3.up * 0.014f, new Vector3(0.02f, 0.006f, 0.02f), "FeltWhite", Color.white);
            // 鼹鼠：深灰褐色的头 + 粉鼻子 + 两只粉爪子（从丘顶探出来）
            mole = VK.Node("Mole", Root); mole.localPosition = hillP;
            var mm = new MeshCombiner();
            mm.Ellipsoid(new Vector3(0, 0.012f, 0), new Vector3(0.011f, 0.012f, 0.012f), Quaternion.identity, VK.Hex("#4a3d38"), Vector3.zero, 12, 8);
            mm.Ellipsoid(new Vector3(0, 0.014f, 0.012f), new Vector3(0.0035f, 0.003f, 0.003f), Quaternion.identity, VK.Hex("#f2a0a8"), Vector3.zero, 8, 5);
            foreach (int sx in new[] { -1, 1 })
            {
                mm.Ellipsoid(new Vector3(sx * 0.009f, 0.006f, 0.008f), new Vector3(0.006f, 0.0025f, 0.005f), Quaternion.Euler(0, sx * 25, 0), VK.Hex("#f2b6b0"), Vector3.zero, 8, 5);
                mm.Ellipsoid(new Vector3(sx * 0.0045f, 0.017f, 0.009f), Vector3.one * 0.0012f, Quaternion.identity, VK.Hex("#1e1816"), Vector3.zero, 6, 4);
            }
            VK.MeshObj("Body", mole, mm, "FeltWhite");
            // 地道口：石头前后各一个（深色洞 + 一圈翻出来的土）
            // 两个洞口离石头各 8 厘米以上（以前贴着石头脚，看着像从石头里钻出来）
            holeAP = Path.Pos(G.S0 + HoleIn, 0); holeAP.y = BaseY(G.S0 + HoleIn);
            holeBP = Path.Pos(G.S1 - HoleIn, 0); holeBP.y = BaseY(G.S1 - HoleIn);
            holeA = Hole("HoleA", holeAP, Path.Rot(G.S0 + HoleIn)); holeB = Hole("HoleB", holeBP, Path.Rot(G.S1 - HoleIn));
            // 挖的时候飞出来的土块
            var rnd = new System.Random(G.Gi + 3);
            for (int i = 0; i < 10; i++)
            {
                var d = VK.Ball("Dirt", Root, Vector3.zero, Vector3.one * (0.003f + 0.002f * (float)rnd.NextDouble()), "FeltWhite", VK.Hex("#6a462e"));
                dirt.Add((d, new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.08f, 0.09f + 0.05f * (float)rnd.NextDouble(), ((float)rnd.NextDouble() - 0.5f) * 0.08f), (float)rnd.NextDouble()));
                VK.SetVisible(d, false);
            }
        }

        Transform Hole(string name, Vector3 p, Quaternion rot)
        {
            var n = VK.Node(name, Root); n.localPosition = p; n.localRotation = rot;
            var m = new MeshCombiner();
            m.Ellipsoid(new Vector3(0, 0.0006f, 0), new Vector3(0.026f, 0.0012f, 0.022f), Quaternion.identity, VK.Hex("#1f150f"), Vector3.zero, 18, 4);
            for (int i = 0; i < 12; i++) { float a = i / 12f * Mathf.PI * 2; var q = new Vector3(Mathf.Cos(a) * 0.029f, 0.003f, Mathf.Sin(a) * 0.025f); m.Ellipsoid(q, new Vector3(0.0075f, 0.0045f, 0.0065f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), VK.Hex(i % 2 == 0 ? "#7a5236" : "#6a462e"), q, 8, 5); }
            VK.MeshObj("Hole", n, m, "FeltWhite", false);
            n.localScale = Vector3.one * 0.001f; VK.SetVisible(n, false);
            return n;
        }

        public override void OnEvent(SimEvent e) { if (e.Type == "dig") digT = 0; }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            snowK = VK.Damp(snowK, se == Season.Winter ? 1 : 0, 1.2f, dt);
            Grower.Set(snowCap, snowK);
            bool digging = st != null && st.DigT > 0;
            if (digging && digT < 0) digT = 0;
            if (digT >= 0) { digT += dt; if (!digging && digT > 2.4f) digT = -1; }
            // 鼹鼠：挖的时候探出来、一顿一顿地刨；挖完缩回去；冬天不出来
            moleK = VK.Damp(moleK, digging ? 1 : 0, 4, dt);
            VK.SetVisible(mole, moleK > 0.02f);
            mole.localPosition = hillP + Vector3.up * (moleK * 0.012f - 0.012f + Mathf.Abs(Mathf.Sin(T * 9)) * 0.003f * moleK);
            mole.localRotation = Path.Rot(G.S0) * Quaternion.Euler(Mathf.Sin(T * 9) * 12 * moleK, -60, 0);
            // 土块：挖的时候从丘顶和两个洞口往外飞
            for (int i = 0; i < dirt.Count; i++)
            {
                var (d, v, ph) = dirt[i];
                bool on = digging;
                VK.SetVisible(d, on);
                if (!on) continue;
                float k = Mathf.Repeat(T * 1.6f + ph, 1);
                var from = i % 3 == 0 ? hillP : i % 3 == 1 ? holeAP : holeBP;
                d.localPosition = from + new Vector3(v.x * k, v.y * k - 0.5f * 1.8f * k * k * 0.1f - 0.06f * k * k, v.z * k) + Vector3.up * 0.004f;
            }
            // 地道口：挖的过程中慢慢张开，挖通后一直在
            float target = st != null && st.Tunnel ? 1 : digging ? Mathf.Clamp01(1 - (float)(st.DigT / 1.8)) : 0;
            holeK = VK.Damp(holeK, target, 3, dt);
            foreach (var h in new[] { holeA, holeB }) { VK.SetVisible(h, holeK > 0.01f); h.localScale = Vector3.one * Mathf.Max(0.001f, holeK); }
        }
    }

    // ───────── 荷叶塘：夏天荷叶长大，刺猬一片片跳过去；春天卷着、秋天枯黄、冬天没了（泉水不结冰） ─────────
    public class LilyView : WaterGateView
    {
        readonly List<Transform> pads = new List<Transform>(); Transform lotus; float k = 0, size, autumn;
        public readonly List<double> PadS = new List<double>();
        Color green = VK.Hex("#5a9e3e"), brown = VK.Hex("#b0904a");
        readonly List<Renderer> padR = new List<Renderer>(); MaterialPropertyBlock mpb;
        public override IEnumerable<Transform> Supports() { if (k > 0.97f) foreach (var p in pads) yield return p; }

        protected override void Build()
        {
            BuildWater(VK.Hex("#7ec4b8"), VK.Hex("#3f8f88"), 0.25f);
            mpb = new MaterialPropertyBlock();
            double a = G.S0 + 0.012, b = G.S1 - 0.012;
            for (int i = 0; i < 3; i++)
            {
                double s = a + 0.045 + (b - a - 0.09) * i / 2.0; float u = (i - 1) * 0.008f;
                PadS.Add(s);
                var p = Path.Pos(s + IslandBuilder.RiverShift(Lay, s, u), u); p.y = waterY + 0.002f;
                pads.Add(Pad(p, 0.034f, i * 47 + 10));
            }
            // 路边多一片小荷叶 + 一朵粉色荷花（夏天开）
            double sm = (a + b) / 2; float uf = Width(sm) * 0.26f;
            var pf = Path.Pos(sm + IslandBuilder.RiverShift(Lay, sm, uf), uf); pf.y = waterY + 0.002f;
            pads.Add(Pad(pf, 0.024f, 200));
            lotus = VK.Node("Lotus", Root); lotus.localPosition = pf + Vector3.up * 0.003f;
            var lm = new MeshCombiner();
            for (int i = 0; i < 8; i++) lm.LeafShape(Vector3.zero, Quaternion.Euler(-35 - (i % 2) * 20, i * 45 + (i % 2) * 22, 0), 0.016f, 0.008f, 0.002f, VK.Hex(i % 2 == 0 ? "#f39ab8" : "#f7bdd0"), Vector3.zero, 6, 4);
            lm.Ellipsoid(new Vector3(0, 0.004f, 0), new Vector3(0.004f, 0.003f, 0.004f), Quaternion.identity, VK.Hex("#ffd24a"), Vector3.zero, 8, 5);
            VK.MeshObj("Petals", lotus, lm, "FeltWhite");
        }

        Transform Pad(Vector3 p, float r, int seed)
        {
            var n = VK.Node("Pad", Root); n.localPosition = p; n.localRotation = Quaternion.Euler(0, seed * 37 % 360, 0);
            var o = new List<Vector2>(); int N = 40;
            for (int i = 0; i <= N; i++) { float a = Mathf.Lerp(0.18f, Mathf.PI * 2 - 0.18f, i / (float)N); o.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * (1 + 0.03f * Mathf.Sin(a * 5 + seed))); }
            o.Add(new Vector2(r * 0.12f, 0));   // 荷叶的缺口
            var mc = new MeshCombiner();
            mc.Extrude(o, 0.003f, Vector3.zero, Quaternion.Euler(90, 0, 0), Color.white);
            for (int i = 0; i < 6; i++) { float a = 0.5f + i * 0.9f; var q0 = new Vector3(Mathf.Cos(a) * r * 0.15f, 0.0018f, Mathf.Sin(a) * r * 0.15f); var q1 = new Vector3(Mathf.Cos(a) * r * 0.85f, 0.0018f, Mathf.Sin(a) * r * 0.85f); mc.Tube(new List<Vector3> { q0, q1 }, 0.0006f, 0.0004f, 4, VK.Hex("#3f7a2c"), Vector3.zero); }
            var t = VK.MeshObj("Leaf", n, mc, "FeltWhite"); t.localPosition = Vector3.zero;
            padR.Add(t.GetComponent<Renderer>());
            return n;
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            TickWater(dt, se, se == Season.Winter || se == Season.Autumn);
            // 荷叶大小：夏 1、春 0.35（卷着）、秋 0.5（枯黄缩小）、冬 0
            // 刺猬已经跳上荷叶、正在过塘：荷叶保持夏天的样子（完整、平展、不变色），等它上岸再按当前季节缩小 / 枯萎
            bool crossing = sim != null && sim.Hog.Mode == HogMode.Cross && sim.Hog.Next == G.Gi && sim.Hog.S > G.S0 + 0.01;
            bool summer = se == Season.Summer || crossing;
            float target = summer ? 1 : se == Season.Spring ? 0.35f : se == Season.Autumn ? 0.5f : 0;
            size = VK.Damp(size, target, 1.4f, dt);
            k = summer ? Mathf.Clamp01(size / 0.97f) : Mathf.Min(k, size);
            if (!summer) k = 0;
            autumn = VK.Damp(autumn, se == Season.Autumn && !crossing ? 1 : 0, 1.2f, dt);
            for (int i = 0; i < pads.Count; i++)
            {
                var p = pads[i]; VK.SetVisible(p, size > 0.02f);
                float roll = se == Season.Spring && !crossing ? 0.4f : 1;
                p.localScale = new Vector3(size, 1, size * roll);
                p.localPosition = new Vector3(p.localPosition.x, waterY + 0.002f + Mathf.Sin(T * 1.3f + i) * 0.0008f, p.localPosition.z);
                padR[i].GetPropertyBlock(mpb); mpb.SetColor("_Color", Color.Lerp(green, brown, autumn)); padR[i].SetPropertyBlock(mpb);
            }
            Grower.Set(lotus, se == Season.Summer ? Mathf.Clamp01((size - 0.7f) / 0.3f) : 0);
        }
    }

    // ───────── 秋千藤：对岸树枝伸到缺口上方；夏天藤最长，点一下荡过来，刺猬抓着荡过去 ─────────
    public class SwingView : GateView
    {
        Transform tree, pivot, rope, tip, branch; TreeAnim treeA; Vector3 anchor; float L, phi0, len, phi, phiV, swayT, y0, y1;
        public override IEnumerable<Transform> Obstacles() { if (tree) yield return tree; if (branch) yield return branch; }   // 穿模巡检要查到树干和树枝
        Material ropeMat; MaterialPropertyBlock mpb; Renderer ropeR; bool wasSwing;
        const float A = 0.3f, B = 0.4f, C = 0.92f;   // 藤荡过来 / 抓住 / 荡过去 / 松手落地

        public override IEnumerable<Handle> Handles() { if (rope && rope.gameObject.activeInHierarchy && len > 0.05f) yield return H("tap", EndWorld(), 0.06f, rope); else if (pivot) yield return H("tap", Root.TransformPoint(anchor), 0.06f, pivot); }
        Vector3 EndWorld() => Root.TransformPoint(EndLocal(phi, len));
        Vector3 EndLocal(float ph, float l) => anchor + (Path.Tangent((G.S0 + G.S1) / 2) * Mathf.Sin(ph) - Vector3.up * Mathf.Cos(ph)) * l;

        protected override void Build()
        {
            mpb = new MaterialPropertyBlock();
            y0 = BaseY(G.S0); y1 = BaseY(G.S1);
            double sm = (G.S0 + G.S1) / 2;
            float grabY = Mathf.Max(y0, y1) + 0.075f;
            anchor = Path.Pos(sm, 0); anchor.y = grabY + 0.17f;
            L = Mathf.Sqrt(Mathf.Pow((float)(G.S1 - G.S0) * 0.5f, 2) + 0.17f * 0.17f);
            phi0 = Mathf.Atan2((float)(G.S1 - G.S0) * 0.5f, 0.17f);
            // 对岸的树 + 一根伸到缺口上方的粗树枝
            //   树站在小路内侧边上（不挡刺猬的路），长得够高，树枝从树冠里面自然伸出来、一直伸过挂藤的地方，末端是圆头（不露截面）
            double ts = G.S1 + 0.07; float tu = -(Width(ts) * 0.5f - 0.018f);
            tree = TreeKit.Make("TreeLeaf", Root, 0.3f, out treeA);
            VK.Place(tree, Path, ts, tu); tree.localPosition = new Vector3(tree.localPosition.x, IslandBuilder.TopY(Lay, Path, ts, tu, out _, out _) - 0.004f, tree.localPosition.z);
            var bm = new MeshCombiner(); var bark = VK.Hex("#7a4b2c");
            var trunkIn = tree.localPosition + Vector3.up * 0.17f;                  // 从树干里面长出来（在树冠里）
            var outDir = anchor - trunkIn; outDir.y = 0; outDir.Normalize();
            var tipEnd = anchor + outDir * 0.028f;                                   // 伸过挂藤点，藤挂在树枝下面
            var p1 = trunkIn + outDir * 0.04f + Vector3.up * 0.035f;
            var p2 = Vector3.Lerp(p1, anchor, 0.5f) + Vector3.up * 0.022f;
            var p3 = Vector3.Lerp(p2, anchor, 0.7f) + Vector3.up * 0.006f;
            var path = new List<Vector3> { trunkIn, p1, p2, p3, anchor + Vector3.up * 0.002f, tipEnd };
            bm.Tube(path, 0.011f, 0.0042f, 10, bark, trunkIn);
            bm.Ellipsoid(tipEnd, Vector3.one * 0.0044f, Quaternion.identity, bark, trunkIn, 10, 8);       // 树枝末端圆头
            bm.Ellipsoid(trunkIn, Vector3.one * 0.0115f, Quaternion.identity, bark, trunkIn, 10, 8);      // 根部（埋在树干里）
            // 几根小细枝（末端也是圆头）
            for (int i = 0; i < 3; i++)
            {
                var b0 = Vector3.Lerp(p1, p3, 0.25f + i * 0.3f); var side = Vector3.Cross(Vector3.up, outDir) * (i % 2 == 0 ? 1 : -1);
                var b1 = b0 + side * 0.028f + Vector3.up * 0.02f + outDir * 0.01f;
                bm.Tube(new List<Vector3> { b0, b1 }, 0.0032f, 0.0018f, 6, bark, trunkIn);
                bm.Ellipsoid(b1, Vector3.one * 0.0019f, Quaternion.identity, bark, trunkIn, 6, 4);
                bm.Leaf(b1 + Vector3.up * 0.004f, i * 70, 0.018f, VK.Hex("#5a9a3c"), 0.3f);
            }
            for (int i = 0; i < 4; i++) { var lp = Vector3.Lerp(p2, tipEnd, i / 3f) + Vector3.up * 0.007f; bm.Leaf(lp, i * 70 + 20, 0.016f, VK.Hex("#5a9a3c"), 0.3f); }
            branch = VK.MeshObj("Branch", Root, bm, "FeltWhite");
            // 藤：一根毛毡绳 + 一串叶子，末端一个圈（刺猬抓的地方）；绳长 1，用缩放控制长度
            pivot = VK.Node("Pivot", Root); pivot.localPosition = anchor;
            var rm = new MeshCombiner(); var vineC = VK.Hex("#5f8f3a");
            var pts = new List<Vector3>(); for (int i = 0; i <= 10; i++) pts.Add(new Vector3(0.012f * Mathf.Sin(i * 1.3f) * (i / 10f), -i / 10f, 0));
            rm.Tube(pts, 0.0034f, 0.003f, 6, vineC, Vector3.zero);
            rope = VK.MeshObj("Vine", pivot, rm, "FeltWhite");
            ropeR = rope.GetComponent<Renderer>();
            // 末端：一串叶子 + 一个抓手的藤圈（单独节点跟着末端，不随藤的长度拉伸变形）
            tip = VK.Node("Tip", pivot);
            var tm = new MeshCombiner();
            var ring = new List<Vector3>(); for (int i = 0; i <= 16; i++) { float a = i / 16f * Mathf.PI * 2; ring.Add(new Vector3(Mathf.Cos(a) * 0.009f, -0.009f + Mathf.Sin(a) * 0.009f, 0)); }
            tm.Tube(ring, 0.0028f, 0.0028f, 6, vineC, Vector3.zero);
            for (int i = 0; i < 5; i++) tm.Leaf(new Vector3((i % 2 - 0.5f) * 0.008f, 0.012f + i * 0.012f, 0.002f), i * 75, 0.012f, VK.Hex(i % 2 == 0 ? "#6aa84a" : "#4f8f36"), 0.3f);
            VK.MeshObj("Tip", tip, tm, "FeltWhite");
            OutlineKit.Add(tip, OutlineKit.Leafy);
            len = L; phi = 0;
        }

        public override void OnEvent(SimEvent e) { if (e.Type == "vineSway") swayT = 1.5f; }

        float PhiAt(float k)
        {
            if (k < A) return Mathf.Lerp(0, -phi0, Mathf.SmoothStep(0, 1, k / A));
            if (k < B) return -phi0;
            if (k < C) return -phi0 * Mathf.Cos(Mathf.PI * (k - B) / (C - B));   // 钟摆：两头慢、中间快
            return phi0;
        }

        public Vector3 HogPos(float k)
        {
            var g0 = Path.Pos(G.S0); g0.y = y0; var g1 = Path.Pos(G.S1); g1.y = y1;
            var hang = EndLocal(PhiAt(k), L) - Vector3.up * 0.03f;   // 缩成团挂在藤的末端下面
            if (k < A) return g0;
            if (k < B) { float q = (k - A) / (B - A); var p = Vector3.Lerp(g0, hang, q); p.y += Mathf.Sin(q * Mathf.PI) * 0.012f; return p; }
            if (k < C) return hang;
            { float q = (k - C) / (1 - C); var p = Vector3.Lerp(hang, g1, q); p.y += Mathf.Sin(q * Mathf.PI) * 0.01f; return p; }
        }
        public bool Hanging(float k) => k >= A + (B - A) * 0.5f && k < C;

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            TreeKit.Season(treeA, se, false, dt);
            // 藤长：夏天最长、春天刚冒芽、秋天枯短、冬天没有
            float target = se == Season.Summer ? L : se == Season.Spring ? L * 0.35f : se == Season.Autumn ? L * 0.45f : 0;
            bool swinging = sim != null && sim.Hog.Mode == HogMode.Fly && sim.Hog.Next == G.Gi;
            if (swinging) { len = L; phi = PhiAt((float)sim.Hog.Prog); phiV = 0; wasSwing = true; }
            else
            {
                len = VK.Damp(len, target, 1.2f, dt);
                if (wasSwing) { wasSwing = false; phiV = -1.2f; }
                swayT = Mathf.Max(0, swayT - dt);
                // 松手后像钟摆一样慢慢荡回来；平时微微晃
                float rest = Mathf.Sin(T * 1.1f) * 0.05f + (swayT > 0 ? Mathf.Sin(T * 4) * 0.25f * swayT : 0);
                phiV += (-(phi - rest) * 9f - phiV * 1.6f) * dt;
                phi += phiV * dt;
            }
            VK.SetVisible(pivot, len > 0.004f);
            var tng = Path.Tangent((G.S0 + G.S1) / 2);
            pivot.localRotation = Quaternion.FromToRotation(Vector3.down, tng * Mathf.Sin(phi) - Vector3.up * Mathf.Cos(phi));   // 藤的方向和 EndLocal 用同一个公式
            rope.localScale = new Vector3(1, Mathf.Max(0.001f, len), 1);
            tip.localPosition = new Vector3(0, -len, 0); tip.localScale = Vector3.one * Mathf.Clamp01(len / (L * 0.4f));
            ropeR.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", se == Season.Autumn ? VK.Hex("#a08550") : Color.white);
            ropeR.SetPropertyBlock(mpb);
            foreach (var r in tip.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(mpb);
        }
    }
}
