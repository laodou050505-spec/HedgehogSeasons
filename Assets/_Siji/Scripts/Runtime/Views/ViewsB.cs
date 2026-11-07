// 谜题点表现（二）：高崖软垫、雪球坑、雷劈树 / 树苗、河狸湾急流、被淹的草地、大雁深谷。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    // ───────── 高崖：秋天落叶堆、冬天雪堆当软垫 ─────────
    public class DropView : GateView
    {
        Transform tree, leafPile, snowPile; TreeAnim treeA;
        float leafK, snowK, foot;
        Vector3 leafS, snowS;
        public double PadS => G.At + 0.05;
        /// <summary>软垫顶（落叶堆 / 雪堆，取高的那个）；没有软垫时就是坎脚。</summary>
        public float PadTop => foot + Mathf.Max(LeafH * leafK, SnowH * snowK);
        public const float PadR = 0.06f, LeafH = 0.03f, SnowH = 0.042f;
        public override IEnumerable<Transform> Supports() { if (leafK > 0.5f) yield return leafPile; if (snowK > 0.5f) yield return snowPile; }

        protected override void Build()
        {
            double at = G.At;
            float top = BaseY(at - 0.002), foot = BaseY(at + 0.002);
            this.foot = foot;
            tree = TreeKit.Make("TreeLeaf", Root, 0.12f, out treeA);
            VK.Place(tree, Path, at - 0.05, 0.055f);
            tree.localPosition = new Vector3(tree.localPosition.x, top, tree.localPosition.z);
            var pad = Path.Pos(at + 0.05, 0); pad.y = foot;
            // 落叶堆 / 雪堆：一眼看得出是“软软的垫子”（蓬松的一堆、带描边，冬天在白地上也认得出雪包）
            leafPile = PropKit.LeafPile(Root, PadR * 0.92f, LeafH); leafPile.localPosition = pad; leafPile.localRotation = Path.Rot(at);
            snowPile = PropKit.SnowPile(Root, PadR, SnowH); snowPile.localPosition = pad; snowPile.localRotation = Path.Rot(at);
            leafS = leafPile.localScale; snowS = snowPile.localScale;
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            TreeKit.Season(treeA, se, false, dt);
            // 落叶慢慢堆起来 / 烂掉，雪慢慢积起来 / 化掉
            leafK = VK.Damp(leafK, st != null && st.Leaves > 0 ? 1 : 0, 1.3f, dt);
            snowK = VK.Damp(snowK, se == Season.Winter ? 1 : 0, 1.3f, dt);
            leafPile.localScale = leafS * Mathf.Max(0.001f, leafK); VK.SetVisible(leafPile, leafK > 0.02f);
            snowPile.localScale = snowS * Mathf.Max(0.001f, snowK); VK.SetVisible(snowPile, snowK > 0.02f);
        }
    }

    // ───────── 雪球坑：冬天把坡上的雪球推进坑里填平；天暖就化 ─────────
    public class PitView : GateView
    {
        // 雪球在坡上；冬天推它，它沿着地面滚下来、滚进坑里“噗”地压扁，化成一块雪把坑填平（顶面和地面齐平、微微鼓起），刺猬踩着它走过去。
        // 天一暖，填坑的雪慢慢化掉、坑重新露出来。
        Transform ball, plug, lip; Vector3 home, hole, ballS; float k, melt = 1, plugK, meltT; Vector3 lastP; bool hasLast, meltInit, melting;
        const float R = 0.03f;

        public override IEnumerable<Handle> Handles() { if (ball && ball.gameObject.activeSelf && k < 0.05f && melt > 0.5f && !melting) yield return H("roll", ball.position, 0.05f, ball); }
        public override IEnumerable<Transform> Supports()
        {
            if (plug && plugK > 0.9f) yield return plug;
            if (!lip)
            {
                var lvRoot = Root.parent && Root.parent.parent ? Root.parent.parent : Root.parent;   // Level / Gates / 本谜题；坑沿在 Level / Island 下
                if (lvRoot) foreach (var t in lvRoot.GetComponentsInChildren<Transform>()) if (t.name == "PitLip") { lip = t; break; }
            }
            if (lip) yield return lip;
        }
        public override IEnumerable<Transform> Obstacles() { foreach (var t in Supports()) yield return t; if (ball && ball.gameObject.activeSelf) yield return ball; }

        float GroundNoDip(double s, float u)
        {
            float hw = Width(s) * 0.5f;
            return IslandBuilder.TopY(Lay, Path, s, u, out _, out _) + IslandBuilder.PitDip(Lay, s, Mathf.Clamp(u / hw, -1, 1));
        }

        protected override void Build()
        {
            double sm = (G.S0 + G.S1) / 2;
            hole = Path.Pos(sm, 0); hole.y = IslandBuilder.TopY(Lay, Path, sm, 0, out _, out _) + R * 0.8f;   // 坑底（碗最深处）上方一个半径
            float mu = Width(sm) * 0.36f;
            float gy = IslandBuilder.TopY(Lay, Path, sm - 0.02, mu, out _, out _);
            home = Path.Pos(sm - 0.02, mu); home.y = gy + R * 0.85f;
            VK.Ball("Mound", Root, new Vector3(home.x, gy - 0.004f, home.z), new Vector3(0.032f, 0.012f, 0.032f), "IslandSoil", VK.Hex("#9b7a55"));
            ball = PropKit.Snowball(Root, R);   // 球心在原点
            OutlineKit.Add(ball, OutlineKit.Cream);
            ballS = ball.localScale;
            // 填坑的雪：铺满整个碗口的一块雪，顶面 = 地面 + 中间微微鼓起
            float rs = (float)(G.S1 - G.S0) * 0.5f + 0.004f, ru = 0.55f * Width(sm) * 0.5f + 0.004f;
            var v = new List<Vector3>(); var c = new List<Color>(); var tri = new List<int>(); var uv2 = new List<Vector3>();
            const int NA = 36, NR = 10;
            for (int j = 0; j <= NR; j++)
                for (int i = 0; i < NA; i++)
                {
                    float rho = j / (float)NR, a = i / (float)NA * Mathf.PI * 2;
                    double ss = sm + Mathf.Cos(a) * rs * rho; float uu = Mathf.Sin(a) * ru * rho;
                    var q = Path.Pos(ss, uu);
                    float lump = 0.0018f * Mathf.Sin(a * 5 + rho * 7) * Mathf.Sin(rho * Mathf.PI);
                    q.y = GroundNoDip(ss, uu) + 0.007f * (1 - rho * rho) + lump + 0.0012f;
                    v.Add(q); c.Add(Color.Lerp(VK.Hex("#d8e4f4"), Color.white, 1 - rho * 0.6f)); uv2.Add(hole);
                    if (j > 0) { int a0 = (j - 1) * NA + i, a1 = (j - 1) * NA + (i + 1) % NA, b0 = j * NA + i, b1 = j * NA + (i + 1) % NA; tri.AddRange(new[] { a0, b0, a1, a1, b0, b1 }); }
                }
            var m = new Mesh { name = "PitPlug" }; m.SetVertices(v); m.SetColors(c); m.SetUVs(1, uv2); m.SetTriangles(tri, 0); m.RecalculateNormals();
            if (m.normals[NA * 3].y < 0) { tri.Reverse(); m.SetTriangles(tri, 0); m.RecalculateNormals(); }
            m.RecalculateBounds();
            plug = VK.MeshWith("Plug", Root, m, VK.Felt("FeltWhite"), true);
            // 坑沿（岛上的土沿）也算支撑面，刺猬跨过去时不会踩进去
            var lvRoot = Root.parent && Root.parent.parent ? Root.parent.parent : Root.parent;   // Level / Gates / 本谜题；坑沿在 Level / Island 下
            if (lvRoot) foreach (var t in lvRoot.GetComponentsInChildren<Transform>(true)) if (t.name == "PitLip") { lip = t; break; }
            plug.gameObject.SetActive(false);
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            bool inPit = st != null && (st.Ball || st.BallT > 0), filled = st != null && st.Ball;
            // 已填进坑的雪球遇暖开始化：留在坑里跟着雪饼一起化掉，化完、看不见了再悄悄复位到坡上（不会像滚回坡上）
            if (k > 0.97f && !inPit && se != Season.Winter && !melting) { melting = true; meltT = 0; }
            if (melting)
            {
                // 化雪过程中雪球在规则里已经没了：画面这边不管季节怎么换，都先把坑里这团化完、复位，再按当前季节长出坡上的新雪球
                // （以前化到一半换回冬天，melt 会回升、永远等不到“化完”，雪球卡在坑里不能再推——关卡卡死）
                meltT += dt;
                if ((melt <= 0.03f && plugK <= 0.01f) || meltT > 7f) { melting = false; k = 0; hasLast = false; melt = 0; plugK = 0; }
            }
            else k = Mathf.MoveTowards(k, inPit ? 1 : 0, dt * (inPit ? 1.6f : 3f));   // 0.6 秒滚进坑（比谜题判定“填好了”的 0.9 秒快，压扁在刺猬出发前完成）
            bool exists = !melting && (se == Season.Winter || filled);
            if (!meltInit) { melt = exists ? 1 : 0; meltInit = true; }   // 第一帧直接取当前季节的样子，非冬天开局不会当面化掉
            melt = VK.Damp(melt, exists ? 1 : 0, exists ? 1.6f : 0.9f, dt);
            // 滚：沿地面从坡上滚到坑边，再顺着坑壁滚到坑底（球心始终在地面上方一个半径）
            float e = k * k * (3 - 2 * k);
            var p = Vector3.Lerp(home, hole, e);
            float th = Mathf.Atan2(p.x, p.z); double ps = (th - Path.Theta0) * Path.R; float pu = new Vector2(p.x, p.z).magnitude - Path.R;
            float sc = Mathf.Max(0.001f, melt);
            p.y = IslandBuilder.TopY(Lay, Path, ps, pu, out _, out _) + R * sc * 0.9f;
            // 填坑：球滚到坑底后压扁成雪饼、同时填坑的雪从坑里鼓上来；化雪时一起慢慢消失
            plugK = VK.Damp(plugK, inPit && k > 0.97f && melt > 0.5f ? 1 : 0, inPit ? 9f : 0.8f, dt);
            float squash = Mathf.Clamp01(plugK * 1.6f);
            if (hasLast && k > 0.001f && k < 0.999f)
            {
                var d = p - lastP; d.y = 0;
                if (d.sqrMagnitude > 1e-10f) ball.localRotation = Quaternion.AngleAxis(d.magnitude / (R * sc) * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, d.normalized)) * ball.localRotation;   // 真的在滚
            }
            lastP = p; hasLast = true;
            ball.localPosition = p - Vector3.up * R * sc * 0.5f * squash;
            ball.localScale = Vector3.Scale(ballS, new Vector3(sc * (1 + 0.7f * squash), sc * (1 - 0.75f * squash), sc * (1 + 0.7f * squash)));
            VK.SetVisible(ball, !melting && melt > 0.03f && squash < 0.98f);
            VK.SetVisible(plug, plugK > 0.01f);
            plug.localPosition = new Vector3(0, -(1 - plugK) * 0.035f, 0);
        }
    }

    // ───────── 雷劈树：夏天打雷把枯树劈倒成桥；树苗要先过一个春天长高 ─────────
    public class TreeView : GateView
    {
        // 雷劈树：夏天一道雷，树在根部上方“咔”地折断——近岸留下一截矮树桩（浅色木头断口），上半截绕断点倒下、横跨缺口；
        // 带树枝的树冠在倒地那一下折断、碎掉，留下一段两头都是断口的干净树干。刺猬迈上树桩、走上树干过去。
        // 折断用毛毡着色器的两个裁切平面（_ClipPlane / _ClipPlane2），同一个模型分成树桩 / 树干 / 树冠三份。
        Transform growNode, hinge, treeNode, tree, stump, crownNode, crown, bolt, cloud, stumpCap, capLow, capHigh, trunkSup, stumpSup;
        TreeAnim treeA; float grow, fall, flash, shed, crownGone, scorch, lastScorch = 1, strikeT = -1, dustT = -1;
        Transform dust; readonly List<(Transform t, Vector3 p0, Vector3 v, float spin)> leaves = new List<(Transform, Vector3, Vector3, float)>();
        readonly List<Renderer> burnR = new List<Renderer>(); readonly List<Color> burnBase = new List<Color>(); readonly List<Transform> crownLeaves = new List<Transform>(); readonly List<Vector3> dustP = new List<Vector3>();
        float breakH, topCut, rBreak, rTop; Vector2 axis; Quaternion fallRot = Quaternion.Euler(90, 0, 0);
        const float Sink = 0.012f, U0 = 0.115f;   // 离路中线 11.5 厘米：刺猬走过、停下等雷时都不碰树根
        Transform rootT; Vector3 landNear, landFar; float segLen;
        Material boltMat; MaterialPropertyBlock mpb;
        bool sapling, clipped;
        static bool IsCrownPart(string n) => n.Contains("Leaves") || n.Contains("Canopy") || n.Contains("Blossom") || n.Contains("Fruit");

        public override IEnumerable<Transform> Supports()
        {
            if (fall > 0.97f && trunkSup) yield return trunkSup;
        }
        public override IEnumerable<Transform> Obstacles() { foreach (var t in Supports()) yield return t; if (fall > 0.02f && stumpSup) yield return stumpSup; }

        protected override void Build()
        {
            mpb = new MaterialPropertyBlock();
            // 树长在小路外侧边上（不挡路，从玩家这边看树干倒向缺口也不被树桩挡住）；树根整个站在岸上
            double s = G.S0 - (G.Sapling ? 0.01 : 0.02);
            float y = BaseY(s);
            var root = VK.Node("Root", Root); VK.Place(root, Path, s, U0); root.localPosition = new Vector3(root.localPosition.x, y - Sink, root.localPosition.z);
            rootT = root;
            growNode = VK.Node("Grow", root);
            hinge = VK.Node("Hinge", growNode);
            treeNode = VK.Node("Tree", hinge);
            float H = (float)G.Len + 0.06f;
            sapling = G.Sapling;
            if (sapling) tree = TreeKit.Make("TreeLeaf", treeNode, H, out treeA);
            else
            {
                tree = VK.Prop("Tree_Dead", treeNode);
                if (!tree) { tree = VK.Node("Dead", treeNode); var mc = new MeshCombiner(); mc.Tube(new List<Vector3> { Vector3.zero, Vector3.up * H }, 0.011f, 0.006f, 8, Color.white, Vector3.zero); VK.MeshObj("Trunk", tree, mc, "Bark"); }
                else PropFit.Height(tree, H);
            }
            // 量树干（只看树干，不看树冠）；倒下的那一截要从近岸地面一直搭到对岸地面——不够长就把整棵树等比放大，量两遍
            var pts = new List<Vector3>(); float minY = 0, maxY = H, hm = H;
            (Vector2 c, float r) Ring(float yy)
            {
                float cx = 0, cz = 0; int n = 0;
                foreach (var q in pts) if (Mathf.Abs(q.y - yy) < hm * 0.012f) { cx += q.x; cz += q.z; n++; }
                if (n == 0) return (Vector2.zero, 0.012f);
                cx /= n; cz /= n; var rs = new List<float>();
                foreach (var q in pts) if (Mathf.Abs(q.y - yy) < hm * 0.012f) rs.Add(new Vector2(q.x - cx, q.z - cz).magnitude);
                rs.Sort(); float r = rs.Count > 0 ? rs[Mathf.Min(rs.Count - 1, (int)(rs.Count * 0.9f))] : 0.012f;   // 取 90% 分位，不被个别突出的树皮顶点拉大
                return (new Vector2(cx, cz), r);
            }
            (Vector2 c, float r) rb = default, rt = default;
            for (int pass = 0; pass < 4; pass++)
            {
                pts.Clear();
                foreach (var mf in tree.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.name.StartsWith("LOD") && !mf.name.StartsWith("LOD0")) continue;
                    if (IsCrownPart(mf.name) || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                    foreach (var v in mf.sharedMesh.vertices) pts.Add(treeNode.InverseTransformPoint(mf.transform.TransformPoint(v)));
                }
                minY = 0; maxY = H; if (pts.Count > 0) { minY = float.MaxValue; maxY = float.MinValue; foreach (var q in pts) { minY = Mathf.Min(minY, q.y); maxY = Mathf.Max(maxY, q.y); } }
                hm = maxY - minY;
                breakH = minY + hm * 0.16f; topCut = minY + hm * (sapling ? 0.72f : 0.56f);   // 下断点在根部扩展（约 12%）之上；枯树的上断点在第一个树杈之下
                rb = Ring(breakH + hm * 0.02f); rt = Ring(topCut - hm * 0.02f);
                rBreak = rb.r; rTop = Mathf.Max(0.008f, rt.r);
                // 落点：近端（断头）滑落到近岸地面、刚过缺口沿 3 厘米；远端（树梢那头）砸在对岸、搭进去 3 厘米；都在小路中线上
                landNear = ToRoot(root, G.S0 - 0.055, rBreak * 0.85f); landFar = ToRoot(root, G.S1 + 0.055, rTop * 0.85f);   // 两头各搭进岸里 5.5 厘米、稍微压进草里一点（以前只搭 3 厘米，远看像悬在缺口上）
                float need = (landFar - landNear).magnitude;
                var dirT0 = new Vector3(rt.c.x - rb.c.x, (topCut - hm * 0.02f) - (breakH + hm * 0.02f), rt.c.y - rb.c.y);
                float have = dirT0.magnitude * (topCut - breakH) / Mathf.Max(1e-4f, (topCut - hm * 0.02f) - (breakH + hm * 0.02f));
                segLen = have;
                if (Mathf.Abs(have - need) < need * 0.01f || pass == 3) break;
                // 主要往高里拉（树干变长），粗细只跟着长一点点——等比放大会变成一根粗得吓人的树墩
                float kk = need / Mathf.Max(1e-4f, have);
                var ls = tree.localScale; tree.localScale = new Vector3(ls.x * Mathf.Pow(kk, 0.25f), ls.y * kk, ls.z * Mathf.Pow(kk, 0.25f));
            }
            axis = rb.c;
            // 倒下后：树干那一截从近端落点指向远端落点（两头都贴着地面）
            var dirT = new Vector3(rt.c.x - rb.c.x, (topCut - hm * 0.02f) - (breakH + hm * 0.02f), rt.c.y - rb.c.y).normalized;
            fallRot = Quaternion.FromToRotation(dirT, (landFar - landNear).normalized);
            // 绕断点倒：铰链放在断点处
            hinge.localPosition = new Vector3(axis.x, breakH, axis.y);
            treeNode.localPosition = new Vector3(-axis.x, -breakH, -axis.y);
            // 树桩 / 树冠：同一棵树复制两份，各自裁切
            stump = Object.Instantiate(tree.gameObject, growNode).transform; stump.name = "Stump";
            stump.localPosition = tree.localPosition; stump.localRotation = tree.localRotation; stump.localScale = tree.localScale;
            foreach (var r in stump.GetComponentsInChildren<Renderer>(true)) if (IsCrownPart(r.name)) r.gameObject.SetActive(false);
            crownNode = VK.Node("CrownBreak", hinge);
            var crownC = new Vector3(0, (topCut + maxY) * 0.5f - breakH, 0);
            crownNode.localPosition = crownC;
            crown = Object.Instantiate(tree.gameObject, crownNode).transform; crown.name = "Crown";
            crown.localPosition = treeNode.localPosition + tree.localPosition - crownC; crown.localRotation = tree.localRotation; crown.localScale = tree.localScale;
            // 断口：浅色木头年轮面（参差的一圈），树桩顶、树干两头各一个
            // 断口：按树干在断开高度的真实截面轮廓生成（严丝合缝盖住裁开的口子），浅色木头 + 年轮 + 一圈树皮边
            stumpCap = SectionCap("StumpCap", growNode, breakH, true, 11);
            capLow = SectionCap("CapLow", treeNode, breakH, false, 23);
            capHigh = SectionCap("CapHigh", treeNode, topCut, true, 37);
            // 支撑面：看不见的圆柱（碰撞体量的是完整模型，不知道哪里被裁掉了）
            // 支撑面就用模型本身：从树干网格里只挑出留下的那一段三角形（和看到的完全一致，弯的树干也贴得上）
            trunkSup = Slice("TrunkSupport", treeNode, breakH, topCut);
            stumpSup = Slice("StumpSupport", growNode, -1, breakH);
            SetPieces(false);
            grow = sapling ? 0.28f : 1;
            // 闪电（几段发光的折线）和乌云
            bolt = VK.Node("Bolt", Root); bolt.localPosition = root.localPosition;
            boltMat = FeltLibrary.FromBase("UnlitColor", "Universal Render Pipeline/Unlit"); boltMat.SetColor("_BaseColor", VK.Hex("#fff27a"));
            // 被雷劈时震落的叶子（只有活树有）：散在树冠里，劈中时向外炸开、打着转飘落
            if (sapling && treeA != null && treeA.canopy)
            {
                var cb = new Bounds(); bool first = true;
                foreach (var r in treeA.canopy.GetComponentsInChildren<Renderer>(true)) { if (first) { cb = r.bounds; first = false; } else cb.Encapsulate(r.bounds); }
                var rnd = new System.Random(G.Gi * 13 + 5);
                for (int i = 0; i < 16; i++)
                {
                    var lm = new MeshCombiner();
                    lm.Leaf(Vector3.zero, (float)rnd.NextDouble() * 360, 0.012f, VK.Hex(i % 3 == 0 ? "#7fb24a" : "#5e9a36"), 0.3f);
                    var lt = VK.MeshObj("FallLeaf", Root, lm, "Stem"); 
                    var wp = cb.center + Vector3.Scale(cb.extents * 0.8f, new Vector3((float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1));
                    var lp = Root.InverseTransformPoint(wp);
                    var vel = (lp - Root.InverseTransformPoint(cb.center)).normalized * (0.08f + 0.08f * (float)rnd.NextDouble()) + Vector3.up * 0.05f;
                    leaves.Add((lt, lp, vel, ((float)rnd.NextDouble() - 0.5f) * 900));
                    VK.SetVisible(lt, false);
                }
            }
            // 倒地扬起的尘土：几团浅褐色的毛毡球，先鼓起再散掉
            dust = VK.Node("Dust", growNode);
            {
                var side = Vector3.Cross(Vector3.up, (landFar - landNear).normalized);
                for (int i = 0; i < 9; i++)
                {
                    var at = i < 5 ? landFar : landNear;   // 树梢砸地那头多一点
                    var p = at + Vector3.down * rTop * 0.6f + side * (i % 2 == 0 ? 1 : -1) * (0.012f + 0.006f * (i % 3)) + (landFar - landNear).normalized * (0.01f * ((i % 3) - 1));
                    VK.Ball("Puff", dust, p, Vector3.one * (0.009f + 0.004f * (i % 3)), "FeltWhite", VK.Hex("#cdb894"));
                }
                foreach (Transform b in dust) dustP.Add(b.localPosition);
                VK.SetVisible(dust, false);
            }
            foreach (var pc in new[] { tree, stump, crown })
                foreach (var r in pc.GetComponentsInChildren<Renderer>(true))
                {
                    if (IsCrownPart(r.name)) { if (pc == crown) crownLeaves.Add(r.transform); continue; }
                    burnR.Add(r); burnBase.Add(r.sharedMaterial && r.sharedMaterial.HasProperty("_Color") ? r.sharedMaterial.GetColor("_Color") : Color.white);
                }
            var bm = new MeshCombiner(); float yy2 = 0.32f;
            for (int i = 0; i < 5; i++) { var a = new Vector3(i % 2 == 1 ? 0.012f : -0.012f, yy2, 0); var b = new Vector3(i % 2 == 1 ? -0.012f : 0.012f, yy2 - 0.065f, 0); bm.Cylinder(a, b, 0.003f, Color.white, a, 4); yy2 -= 0.06f; }
            VK.MeshWith("Bolt", bolt, bm.ToMesh("Bolt"), boltMat);
            bolt.localScale = Vector3.one * Mathf.Max(1, (maxY + 0.05f) / 0.32f);   // 闪电从树顶上方劈下来
            cloud = VK.Node("Cloud", Root); cloud.localPosition = root.localPosition + Vector3.up * Mathf.Max(0, maxY + 0.07f - 0.34f);
            for (int i = 0; i < 5; i++)
                VK.Ball("Puff", cloud, new Vector3((i - 2) * 0.03f, 0.34f + (i % 2) * 0.01f, 0), Vector3.one * (0.03f + (i % 2) * 0.01f), "FeltWhite", VK.Hex("#8f96a3"));
        }

        /// <summary>小路上 s 处（中线）、离地 lift 的点，换到树根节点 root 的本地坐标（= growNode / 树立着时铰链的父空间）。</summary>
        Vector3 ToRoot(Transform root, double s, float lift)
        {
            var p = Path.Pos(s); p.y = BaseY(s) + lift;
            return root.InverseTransformPoint(Root.TransformPoint(p));
        }

        /// <summary>树干在高度 yy（树的空间）处的真实截面：和平面相交的线段端点，按角度分格取最远半径（去掉伸出去的树枝），
        /// 做成一块贴在切口上的木头断面——浅色木心、几圈年轮、外圈一道树皮边，比截面略大一点点盖住切口。up=false 时朝下。</summary>
        Transform SectionCap(string name, Transform parent, float yy, bool up, int seed)
        {
            var hits = new List<Vector2>();
            foreach (var mf in tree.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.name.StartsWith("LOD") && !mf.name.StartsWith("LOD0")) continue;
                if (IsCrownPart(mf.name) || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                var mv = mf.sharedMesh.vertices; var mt = mf.sharedMesh.triangles;
                var m = treeNode.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var tv = new Vector3[mv.Length]; for (int i = 0; i < mv.Length; i++) tv[i] = m.MultiplyPoint3x4(mv[i]);
                for (int i = 0; i < mt.Length; i += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        var p0 = tv[mt[i + e]]; var p1 = tv[mt[i + (e + 1) % 3]];
                        if ((p0.y - yy) * (p1.y - yy) > 0 || Mathf.Abs(p1.y - p0.y) < 1e-7f) continue;
                        float k = (yy - p0.y) / (p1.y - p0.y); var q = Vector3.Lerp(p0, p1, k);
                        hits.Add(new Vector2(q.x, q.z));
                    }
            }
            var c = Vector2.zero; foreach (var h in hits) c += h; if (hits.Count > 0) c /= hits.Count;
            // 去掉离得很远的点（树枝的截面），重新求中心
            for (int it = 0; it < 2 && hits.Count > 0; it++)
            {
                var ds = new List<float>(); foreach (var h in hits) ds.Add((h - c).magnitude); ds.Sort();
                float med = ds[ds.Count / 2], lim = med * 1.8f + 1e-4f;
                var nc = Vector2.zero; int n = 0; foreach (var h in hits) if ((h - c).magnitude < lim) { nc += h; n++; }
                if (n > 0) c = nc / n;
                hits.RemoveAll(h => (h - c).magnitude > lim);
            }
            const int N = 36; var rr = new float[N];
            foreach (var h in hits) { var d = h - c; int bin = Mathf.Clamp((int)((Mathf.Atan2(d.y, d.x) + Mathf.PI) / (Mathf.PI * 2) * N), 0, N - 1); rr[bin] = Mathf.Max(rr[bin], d.magnitude); }
            for (int it = 0; it < N; it++) for (int i = 0; i < N; i++) if (rr[i] <= 0) { float a = rr[(i + N - 1) % N], b = rr[(i + 1) % N]; rr[i] = Mathf.Max(a, b); }
            float fallbackR = up && yy > breakH + 1e-4f ? rTop : rBreak;
            for (int i = 0; i < N; i++) if (rr[i] <= 0) rr[i] = fallbackR;
            var sm = new float[N]; for (int i = 0; i < N; i++) sm[i] = Mathf.Max(rr[i], (rr[(i + N - 1) % N] + rr[i] * 2 + rr[(i + 1) % N]) * 0.25f) * 1.04f + 0.0006f;
            // 网格：中心 + 一圈圈（年轮颜色交替），最外一圈是树皮色、略往下收
            float[] fr = { 0, 0.18f, 0.36f, 0.55f, 0.72f, 0.86f, 0.93f, 1.0f };
            var rnd = new System.Random(seed);
            Color wood = SeasonDirector.Hex("#e3c18c"), ring = SeasonDirector.Hex("#c99a62"), core = SeasonDirector.Hex("#b07f4c"), bark = SeasonDirector.Hex("#5e4030");
            var v = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
            float dir = up ? 1 : -1, dome = Mathf.Max(rBreak, rTop) * 0.05f;
            for (int j = 0; j < fr.Length; j++)
            {
                float f = fr[j];
                Color cc = j == 0 ? core : j >= 6 ? bark : (j % 2 == 0 ? ring : wood);
                for (int i = 0; i < N; i++)
                {
                    float a = (i + 0.5f) / N * Mathf.PI * 2 - Mathf.PI;
                    float jit = j > 0 && j < 6 ? 1 + 0.05f * ((float)rnd.NextDouble() - 0.5f) : 1;
                    float r = sm[i] * f * jit;
                    float hgt = j >= 6 ? (j == 7 ? -0.0012f : 0.0002f) : dome * (1 - f * f) + 0.0005f;
                    v.Add(new Vector3(c.x + Mathf.Cos(a) * r, yy + dir * hgt, c.y + Mathf.Sin(a) * r)); col.Add(cc);
                }
            }
            for (int j = 0; j < fr.Length - 1; j++)
                for (int i = 0; i < N; i++)
                {
                    int a0 = j * N + i, a1 = j * N + (i + 1) % N, b0 = a0 + N, b1 = a1 + N;
                    if (up) { tri.Add(a0); tri.Add(b0); tri.Add(a1); tri.Add(a1); tri.Add(b0); tri.Add(b1); }
                    else { tri.Add(a0); tri.Add(a1); tri.Add(b0); tri.Add(a1); tri.Add(b1); tri.Add(b0); }
                }
            var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetColors(col); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            // 法线朝向检查：中心那点的法线应朝 up 方向
            if (Vector3.Dot(mesh.normals[0], Vector3.up * dir) < 0) { tri.Reverse(); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); }
            var t = VK.MeshWith(name, parent, mesh, VK.Felt("FeltWhite"));
            t.localPosition = Vector3.zero;
            return t;
        }

        static Transform Cap(string name, Transform parent, Vector3 pos, float r, bool up)
        {
            var o = new List<Vector2>(); var rnd = new System.Random(name.GetHashCode());
            for (int i = 0; i < 18; i++) { float a = i / 18f * Mathf.PI * 2, rr = r * (i % 2 == 0 ? 1.0f : 0.8f + 0.12f * (float)rnd.NextDouble()); o.Add(new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr)); }
            var mc = new MeshCombiner();
            mc.Extrude(o, 0.003f, Vector3.zero, Quaternion.Euler(up ? -90 : 90, 0, 0), SeasonDirector.Hex("#d9b47e"));
            mc.Ellipsoid(Vector3.up * (up ? 0.0016f : -0.0016f), new Vector3(r * 0.35f, 0.0006f, r * 0.35f), Quaternion.identity, SeasonDirector.Hex("#b88a55"), Vector3.zero, 12, 4);
            var t = VK.MeshObj(name, parent, mc, "FeltWhite", false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>把树干网格（转到 parent 空间、即树的空间）里 y 在 [y0, y1] 之间的三角形挑出来，做成一块看不见的支撑面。</summary>
        Transform Slice(string name, Transform parent, float y0, float y1)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            foreach (var mf in tree.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.name.StartsWith("LOD") && !mf.name.StartsWith("LOD0")) continue;
                if (IsCrownPart(mf.name) || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                var mv = mf.sharedMesh.vertices; var mt = mf.sharedMesh.triangles;
                var m = treeNode.worldToLocalMatrix * mf.transform.localToWorldMatrix;   // 网格 → 树的空间
                var tv = new Vector3[mv.Length]; for (int i = 0; i < mv.Length; i++) tv[i] = m.MultiplyPoint3x4(mv[i]);
                int b = v.Count; v.AddRange(tv);
                for (int i = 0; i < mt.Length; i += 3)
                {
                    float ya = tv[mt[i]].y, yb = tv[mt[i + 1]].y, yc = tv[mt[i + 2]].y;
                    float lo = Mathf.Min(ya, Mathf.Min(yb, yc)), hi = Mathf.Max(ya, Mathf.Max(yb, yc));
                    if (lo >= y0 && hi <= y1) { t.Add(b + mt[i]); t.Add(b + mt[i + 1]); t.Add(b + mt[i + 2]); }
                }
            }
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            var o = VK.Node(name, parent);
            // 树干那段跟着铰链倒下：放在 treeNode 下（和树一起转）；树桩放在 growNode 下，树的空间与 growNode 空间在树立着时重合
            o.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            return o;
        }

        static Transform Cylinder(string name, Transform parent, Vector3 a, Vector3 b, float r)
        {
            var mc = new MeshCombiner(); mc.Cylinder(a, b, r, Color.white, a, 14);
            var t = VK.Node(name, parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mc.ToMesh(name);
            return t;
        }

        /// <summary>折断后：主树只留中段，树桩留下段，树冠留上段；断口显示。</summary>
        void SetPieces(bool broken)
        {
            clipped = broken;
            VK.SetVisible(stump, broken); VK.SetVisible(crownNode, broken); VK.SetVisible(stumpCap, broken); VK.SetVisible(capLow, broken); VK.SetVisible(capHigh, broken);
            Clip(tree, treeNode, broken, new Vector4(0, 1, 0, -breakH), new Vector4(0, -1, 0, topCut));
            Clip(stump, growNode, broken, new Vector4(0, -1, 0, breakH), new Vector4(0, 1, 0, 1000));
            Clip(crown, crownNode, broken, new Vector4(0, 1, 0, -(topCut - breakH) + crownNode.localPosition.y * 0 ), new Vector4(0, 1, 0, 1000), true);
        }

        /// <summary>裁切平面：给定在 space 坐标系里的平面（保留 dot(n,p)+w ≥ 0 一侧），换算到每个渲染器自己的物体空间。</summary>
        void Clip(Transform piece, Transform space, bool on, Vector4 a, Vector4 b, bool crownSpace = false)
        {
            if (!piece) return;
            foreach (var r in piece.GetComponentsInChildren<Renderer>(true))
            {
                // crown 的平面写在“断点（铰链）空间”：树冠保留 topCut 以上
                var sp = crownSpace ? hinge : space;
                var m = (r.worldToLocalMatrix * sp.localToWorldMatrix).inverse.transpose;
                var pa = m * (crownSpace ? new Vector4(0, 1, 0, -(topCut - breakH)) : a); var pb = m * b;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat("_ClipOn", on ? 1 : 0); mpb.SetVector("_ClipPlane", pa); mpb.SetVector("_ClipPlane2", pb);
                r.SetPropertyBlock(mpb);
            }
        }

        public override void OnEvent(SimEvent e) { if (e.Type == "strike") { flash = 1; strikeT = 0; } }

        /// <summary>雷劈后的倒下进度（按时间）：0~0.35 秒闪电、烧焦、叶子炸飞；0.35~0.75 秒咔嚓晃两下；之后按重力加速倒下，落地弹一下。</summary>
        static float FallCurve(float t)
        {
            const float t0 = 0.75f, tf = 0.8f;
            if (t < 0.35f) return 0;
            if (t < t0) return 0.025f * Mathf.Sin((t - 0.35f) * 30) * (1 - (t - 0.35f) / (t0 - 0.35f) * 0.5f);
            float q = (t - t0) / tf;
            if (q < 1) return q * q;                                    // 角加速：越倒越快
            float tb = t - t0 - tf;
            return 1 - 0.08f * Mathf.Exp(-tb * 6) * Mathf.Abs(Mathf.Sin(tb * 13));   // 砸到对岸弹两下
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            bool grown = st != null && st.Grown, struck = st != null && st.Struck;
            grow = VK.Damp(grow, !sapling || grown ? 1 : 0.28f, 1.0f, dt);   // 树苗一点点长高
            growNode.localScale = Vector3.one * grow;
            if (treeA != null) TreeKit.Season(treeA, se, false, dt);
            if (!struck) { strikeT = -1; fall = VK.Damp(fall, 0, 3, dt); }
            else
            {
                if (strikeT < 0) strikeT = 99;          // 读档 / 预览：已经倒好
                strikeT += dt;
                float nf = FallCurve(strikeT);
                if (fall < 0.99f && nf >= 0.999f && strikeT < 50) dustT = 0;   // 落地那一刻扬尘
                fall = Mathf.Max(0, nf);
            }
            // 烧焦：劈中瞬间树干变黑
            scorch = struck ? Mathf.MoveTowards(scorch, 1, dt * 5) : VK.Damp(scorch, 0, 1, dt);
            if (scorch > 0.0005f || lastScorch > 0.0005f)
            {
                var burnC = Color.Lerp(Color.white, VK.Hex("#4a3a32"), scorch * 0.75f);
                for (int i = 0; i < burnR.Count; i++) { var r = burnR[i]; if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetColor("_Color", burnBase[i] * burnC); r.SetPropertyBlock(mpb); }
                lastScorch = scorch;
            }
            foreach (var cl in crownLeaves) Grower.Set(cl, 1 - shed);
            // 叶子：劈中时向外炸开、打着转飘落，落到岛面以下就消失
            foreach (var (lt, p0, v0, spin) in leaves)
            {
                bool on = struck && strikeT < 4f && strikeT > 0.02f;
                VK.SetVisible(lt, on);
                if (!on) continue;
                float t = strikeT;
                var drift = new Vector3(Mathf.Sin(t * 5 + spin) * 0.01f, 0, Mathf.Cos(t * 4 + spin) * 0.01f);
                lt.localPosition = p0 + v0 * (1 - Mathf.Exp(-t * 3)) / 3 + Vector3.down * (0.045f * t) + drift;   // 很快减速、慢慢飘下
                lt.localRotation = Quaternion.Euler(spin * t * 0.3f, spin * t, Mathf.Sin(t * 6) * 40);
                lt.localScale = Vector3.one * Mathf.Clamp01(4 - t);
            }
            // 尘土
            if (dustT >= 0)
            {
                dustT += dt; float q = dustT / 1.1f;
                VK.SetVisible(dust, q < 1);
                if (q < 1) { int i = 0; foreach (Transform b in dust) { float e = Mathf.Sin(Mathf.Min(1, q * 1.3f) * Mathf.PI); b.localScale = Vector3.one * (0.009f + 0.004f * (i % 3)) * (0.3f + 1.4f * e); b.localPosition = dustP[i] + Vector3.up * q * 0.02f; i++; } }
                else dustT = -1;
            }
            bool broken = fall > 0.01f;
            if (broken != clipped) SetPieces(broken);
            // 绕断点倒下，倒的过程中断口往前滑开一点（不压在树桩上）
            float f = Mathf.Min(1, fall * 1.05f);
            hinge.localRotation = Quaternion.Slerp(Quaternion.identity, fallRot, f);
            float slide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 1f, f));   // 倒到一半以后：断头从树桩顶滑下来，落到近岸地面
            var top = new Vector3(axis.x, breakH, axis.y);
            hinge.localPosition = Vector3.Lerp(top, landNear, slide) + Vector3.up * (Mathf.Sin(slide * Mathf.PI) * rBreak * 0.6f);
            // 倒地那一下：树冠的树枝折断碎掉，树叶震落
            crownGone = Mathf.MoveTowards(crownGone, struck && fall > 0.93f ? 1 : 0, dt * 2.2f);
            crownNode.localScale = Vector3.one * Mathf.Max(0.001f, 1 - crownGone * crownGone);
            VK.SetVisible(crownNode, broken && crownGone < 0.99f);
            shed = struck ? Mathf.MoveTowards(shed, 1, dt * 6) : VK.Damp(shed, 0, 2.5f, dt);   // 劈中立刻掉光叶子（掉下来的叶子由上面的 leaves 演）
            if (treeA != null && treeA.canopy) Grower.Set(treeA.canopy, (treeA.canopy.name.Contains("Leaves") ? 1 : treeA.canopyK) * (1 - shed));
            if (treeA != null && treeA.fruits) Grower.Set(treeA.fruits, treeA.fruitK * (1 - shed));
            if (flash > 0) flash = Mathf.Max(0, flash - dt * 1.4f);
            bool boltOn = flash > 0.5f ? Mathf.Sin(flash * 60) > 0 : flash > 0.05f;
            VK.SetVisible(bolt, boltOn);
            VK.SetVisible(cloud, flash > 0.02f);
            cloud.localScale = Vector3.one * Mathf.Clamp01(flash * 2);
        }
    }

    // ───────── 河狸湾：急流挡路；秋天河狸筑坝把水拦住，春汛冲垮 ─────────
    public class DamView : GateView
    {
        readonly List<Transform> falls = new List<Transform>(); readonly List<Material> fallMats = new List<Material>();
        Transform water, mud, dam, beaver, lodge, stick; Material waterM; Vector3 beaverHome, beaverDam, beaverPile; float bPhase, bYaw; float damK, baseY, beaverK = 1, flowV = 1.4f, fallK = 1; Vector3 damS, beaverS;
        public float MudY => baseY - 0.024f;
        /// <summary>此刻看得见的泥面高度（坝刚筑起时泥面还在往上升）。</summary>
        public float MudNowY => MudY - (1 - damK) * 0.01f;

        protected override void Build()
        {
            double a = G.S0 + 0.012, b = G.S1 - 0.012, sm = (a + b) / 2;
            baseY = BaseY(G.S0);
            waterM = VK.NewWater(VK.Hex("#4f8fda"), VK.Hex("#2a63ad"), 1.4f);
            waterM.SetFloat("_StreakScale", 1.6f);
            System.Func<double, float, float> sh = (s, u) => IslandBuilder.RiverShift(Lay, s, u);
            System.Func<double, int, float> edge = (s, sd) => IslandBuilder.EdgeU(Lay, s, sd);
            water = VK.MeshWith("Rapids", Root, VK.Strip(Lay, Path, a - 0.02, b + 0.02, 0.5f, 20, 16, sh, -0.0015f, edge), waterM);   // 水面收在木框里侧
            water.localPosition = new Vector3(0, baseY - 0.008f, 0);
            // 急流从岛的两侧垂下去（坝修好后跟着水面一起消失）
            foreach (int side in new[] { -1, 1 })
            {
                if (!RiverView.HasFall(Lay, Path, G, baseY + 0.004f, side)) continue;
                var fm = VK.NewWater(VK.Hex("#8cc6f2"), VK.Hex("#4f93d8"), 1.8f);
                fm.SetFloat("_Alpha", 0.92f);
                var f = VK.MeshWith("Fall", Root, RiverView.FallMesh(Lay, Path, G, baseY + 0.004f, a, b, side), fm);
                RiverView.FallDeco(f, Lay, Path, G, baseY + 0.004f, a, b, side);
                falls.Add(f); fallMats.Add(fm);
            }
            mud = VK.MeshWith("Mud", Root, VK.Strip(Lay, Path, a - 0.02, b + 0.02, 0.5f, 20, 16, sh, 0, edge), VK.Felt("Root"), false);   // 坝修好后露出的湿泥河床
            mud.localPosition = new Vector3(0, baseY - 0.024f, 0);
            // 河狸窝（岛外侧）+ 河狸
            lodge = VK.Prop("Beaver_Lodge", Root);
            if (lodge)
            {
                // 河狸窝：下游岸边，半截泡在水里
                PropFit.Height(lodge, 0.08f);
                float lu = Width(sm) * 0.3f; double ls = sm + IslandBuilder.RiverShift(Lay, sm, lu) + 0.1;
                VK.Place(lodge, Path, ls, lu, 0, 30);
                lodge.localPosition = new Vector3(lodge.localPosition.x, IslandBuilder.TopY(Lay, Path, ls, lu, out _, out _) - 0.006f, lodge.localPosition.z);
            }
            beaver = VK.Prop("Beaver", Root);
            if (!beaver) beaver = VK.Ball("Beaver", Root, Vector3.zero, new Vector3(0.016f, 0.02f, 0.02f), "Bark");
            else PropFit.Height(beaver, 0.055f);
            beaverHome = Path.Pos(sm + IslandBuilder.RiverShift(Lay, sm, Width(sm) * 0.24f) - 0.125, Width(sm) * 0.24f); beaverHome.y = IslandBuilder.TopY(Lay, Path, sm + IslandBuilder.RiverShift(Lay, sm, Width(sm) * 0.24f) - 0.125, Width(sm) * 0.24f, out _, out _);
            // 秋天干活：在上游岸上的一小堆树枝（beaverPile）和坝头（beaverDam，岸沿上）之间来回叼树枝——始终在岸上，不进坝里
            {
                float du = Width(sm) * 0.34f; double sh0 = IslandBuilder.RiverShift(Lay, sm, du);
                double sDam = G.S0 + sh0 - 0.004, sPile = G.S0 + sh0 - 0.06;
                beaverDam = Path.Pos(sDam, du - 0.012f); beaverDam.y = IslandBuilder.TopY(Lay, Path, sDam, du - 0.012f, out _, out _);
                beaverPile = Path.Pos(sPile, du - 0.03f); beaverPile.y = IslandBuilder.TopY(Lay, Path, sPile, du - 0.03f, out _, out _);
                // 树枝堆
                var pm = new MeshCombiner(); var rr = new System.Random(G.Gi * 7 + 1);
                var pc = Path.Pos(sPile - 0.018, du - 0.02f); pc.y = IslandBuilder.TopY(Lay, Path, sPile - 0.018, du - 0.02f, out _, out _);
                for (int i = 0; i < 9; i++)
                {
                    float ang = (float)rr.NextDouble() * 180, l = 0.028f + 0.014f * (float)rr.NextDouble();
                    var d = Quaternion.Euler(0, ang, 0) * Vector3.forward; var o = pc + new Vector3(((float)rr.NextDouble() - 0.5f) * 0.012f, 0.0025f + (i / 3) * 0.0035f, ((float)rr.NextDouble() - 0.5f) * 0.012f);
                    pm.Tube(new List<Vector3> { o - d * l / 2, o + d * l / 2 }, 0.0022f, 0.0017f, 6, VK.Hex(i % 3 == 0 ? "#6b4428" : "#8a5a36"), o);
                }
                for (int i = 0; i < 4; i++) pm.Leaf(pc + new Vector3(0.006f * Mathf.Cos(i * 1.7f), 0.012f, 0.006f * Mathf.Sin(i * 1.7f)), i * 80, 0.008f, VK.Hex("#d9822b"), 0.3f);
                VK.MeshObj("StickPile", Root, pm, "Bark");
                // 叼在嘴里的那根树枝（带两片叶子）
                var sm2 = new MeshCombiner();
                sm2.Tube(new List<Vector3> { new Vector3(-0.022f, 0, 0), new Vector3(0, 0.001f, 0), new Vector3(0.022f, 0, 0) }, 0.0019f, 0.0015f, 6, VK.Hex("#8a5a36"), Vector3.zero);
                sm2.Leaf(new Vector3(0.016f, 0.003f, 0), 20, 0.008f, VK.Hex("#d9822b"), 0.2f);
                sm2.Leaf(new Vector3(-0.012f, 0.003f, 0.002f), 160, 0.007f, VK.Hex("#c96f22"), 0.2f);
                stick = VK.MeshObj("Stick", Root, sm2, "Bark");
                VK.SetVisible(stick, false);
            }
            beaver.localPosition = beaverHome; beaverS = beaver.localScale;
            // 坝：横在急流上游（岛外侧）
            dam = VK.Prop("BeaverDam", Root);
            if (dam)
            {
                PropFit.AlongZ(dam, (float)(b - a) * 0.95f);
                double ds = sm + IslandBuilder.RiverShift(Lay, sm, Width(sm) * 0.34f); var pp = Path.Pos(ds, Width(sm) * 0.34f); dam.localPosition = new Vector3(pp.x, baseY - 0.025f, pp.z);
                dam.localRotation = Path.Rot(sm) * dam.localRotation;
            }
            else
            {
                dam = VK.Node("Dam", Root);
                var mc = new MeshCombiner();
                for (int i = 0; i < 9; i++)
                {
                    double s = a + 0.02 + (b - a - 0.04) * i / 8;
                    var p = Path.Pos(s, Width(s) * 0.44f); p.y = baseY - 0.012f + (i % 3) * 0.004f;
                    var t = Path.Tangent(s);
                    mc.Cylinder(p - t * 0.025f, p + t * 0.025f, 0.0045f, Color.white, p, 6);
                }
                VK.MeshObj("Sticks", dam, mc, "Bark");
            }
            damS = dam.localScale;
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            T += dt;
            // 坝一根根垒起来 / 被冲散；水慢慢退下去露出湿泥河床；岛边的水帘慢慢收住
            damK = VK.Damp(damK, st != null && st.Dam ? 1 : 0, 2.5f, dt);   // 快一点：换季后刺猬约 1 秒就要踩进河床，泥面得基本到位
            dam.localScale = damS * Mathf.Max(0.001f, damK); VK.SetVisible(dam, damK > 0.01f);
            VK.SetVisible(water, damK < 0.97f);
            waterM.SetFloat("_Alpha", 0.92f * (1 - damK));
            water.localPosition = new Vector3(0, baseY - 0.008f - damK * 0.022f, 0);   // 退水时水面沉到泥面以下，刺猬脚下露出的是泥，不是半透明的急流
            flowV = VK.Damp(flowV, se == Season.Spring ? 2.2f : 1.4f, 1.2f, dt);
            waterM.SetFloat("_Flow", flowV);
            VK.SetVisible(mud, damK > 0.02f);
            mud.localPosition = new Vector3(0, MudNowY, 0);
            fallK = VK.Damp(fallK, damK < 0.6f && se != Season.Winter ? 1 : 0, 1.1f, dt);
            for (int i = 0; i < falls.Count; i++) { VK.SetVisible(falls[i], fallK > 0.02f); fallMats[i].SetFloat("_Alpha", 0.8f * fallK * (1 - damK)); fallMats[i].SetFloat("_Ice", se == Season.Winter ? 1 - fallK : 0); }
            bool busy = se == Season.Autumn && damK < 0.995f;
            Vector3 target; bool carry = false; float walk = 0;
            if (se == Season.Autumn)
            {
                // 一趟 3.2 秒：叼起树枝 → 走到坝头 → 低头放下 → 空着嘴走回树枝堆
                bPhase += dt / 3.2f; float ph = bPhase % 1f;
                if (ph < 0.12f) { target = beaverPile; carry = ph > 0.06f; }
                else if (ph < 0.5f) { float q = Mathf.SmoothStep(0, 1, (ph - 0.12f) / 0.38f); target = Vector3.Lerp(beaverPile, beaverDam, q); carry = true; walk = 1; }
                else if (ph < 0.62f) { target = beaverDam; carry = ph < 0.56f; }
                else { float q = Mathf.SmoothStep(0, 1, (ph - 0.62f) / 0.38f); target = Vector3.Lerp(beaverDam, beaverPile, q); walk = 1; }
                if (!busy) { target = beaverPile; carry = false; walk = 0; }   // 坝修好了：在岸边歇着
            }
            else target = beaverHome;
            var prev = beaver.localPosition;
            beaver.localPosition = Vector3.Lerp(beaver.localPosition, target, Mathf.Min(1, dt * 6));
            var mv = beaver.localPosition - prev; mv.y = 0;
            beaver.localPosition = new Vector3(beaver.localPosition.x, target.y + walk * Mathf.Abs(Mathf.Sin(T * 11)) * 0.003f, beaver.localPosition.z);
            if (mv.magnitude > 1e-5f) bYaw = Mathf.LerpAngle(bYaw, Quaternion.LookRotation(mv).eulerAngles.y, Mathf.Min(1, dt * 8));
            else if (se != Season.Autumn) bYaw = Mathf.LerpAngle(bYaw, (Path.Rot(G.S0) * Quaternion.Euler(0, 180, 0)).eulerAngles.y, Mathf.Min(1, dt * 3));
            // 放树枝时低头
            float bow = (se == Season.Autumn && busy && bPhase % 1f > 0.5f && bPhase % 1f < 0.62f) ? Mathf.Sin((bPhase % 1f - 0.5f) / 0.12f * Mathf.PI) * 25 : 0;
            beaver.localRotation = Quaternion.Euler(0, bYaw, 0) * Quaternion.Euler(bow, 0, 0) * Quaternion.Euler(0, 90, 0);   // 模型的脸朝本地 -X
            VK.SetVisible(stick, carry && beaverK > 0.5f);
            if (carry)
            {
                var fw = Quaternion.Euler(0, bYaw, 0) * Vector3.forward;
                stick.localPosition = beaver.localPosition + fw * 0.02f + Vector3.up * (0.03f - bow * 0.0004f);
                stick.localRotation = Quaternion.Euler(0, bYaw, 0);
            }
            // 冬天河狸慢慢缩回窝里（不是一下子消失）
            beaverK = VK.Damp(beaverK, se != Season.Winter ? 1 : 0, 1.2f, dt);
            VK.SetVisible(beaver, beaverK > 0.02f);
            beaver.localScale = beaverS * Mathf.Max(0.001f, beaverK);
        }
    }

    // ───────── 被淹的草地：上游河狸坝立着时这里被淹 ─────────
    public class PondView : GateView
    {
        Transform water; Material waterM; float level, baseY, ice;

        protected override void Build()
        {
            double a = G.S0 + 0.01, b = G.S1 - 0.01;
            baseY = BaseY((a + b) / 2);
            waterM = VK.NewWater(VK.Hex("#6fb4ea"), VK.Hex("#3f86d6"), 0.12f);
            water = VK.MeshWith("Pond", Root, VK.Strip(Lay, Path, a, b, 0.5f), waterM);
        }

        public float SurfaceY => baseY - 0.004f + level * 0.016f;
        /// <summary>水面冻住的程度（0 液态水，1 冻实）。</summary>
        public float Ice => ice;

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            bool flooded = sim != null && sim.Flooded();
            level = VK.Damp(level, flooded ? 1 : 0, 1.0f, dt);
            VK.SetVisible(water, level > 0.02f);
            water.localPosition = new Vector3(0, SurfaceY, 0);
            ice = VK.Damp(ice, se == Season.Winter ? 1 : 0, 1.4f, dt);
            waterM.SetFloat("_Ice", ice);
        }
    }

    // ───────── 大雁深谷：刺猬在栖木上等，进入秋天时大雁驮它飞过去 ─────────
    public class GeeseView : GateView
    {
        Transform flock; readonly List<(Transform g, Transform l, Transform r)> geese = new List<(Transform, Transform, Transform)>();
        float y0, y1, t = -1, flap, leave = -1; bool wasFlying; Vector3 leaveFrom;
        const float A = 0.36f, B = 0.44f;   // 飞行进度：0~A 雁群从远处飞来，A~B 抓起刺猬，B~1 驮着飞过深谷

        protected override void Build()
        {
            y0 = BaseY(G.S0); y1 = BaseY(G.S1);
            var perch = VK.Prop("Perch", Root);
            if (perch)
            {
                // 小木门架横跨小路（横梁和路垂直），够高，刺猬站在横梁下面等大雁
                PropFit.Height(perch, 0.11f);
                var pb = PropFit.LocalBounds(perch);
                bool barAlongX = pb.size.x >= pb.size.z;
                VK.Place(perch, Path, G.S0 - 0.004, 0, 0, barAlongX ? 0 : 90);
                pb = PropFit.LocalBounds(perch);
                perch.localPosition = new Vector3(perch.localPosition.x, IslandBuilder.TopY(Lay, Path, G.S0 - 0.004, 0, out _, out _) - 0.002f - (pb.min.y - perch.localPosition.y), perch.localPosition.z);
            }
            flock = VK.Node("Flock", Root);
            var slots = new[] { (0, 0), (-1, -1), (1, -1), (-2, -2), (2, -2) };
            foreach (var (x, z) in slots)
            {
                var g = GooseKit.Make(flock, out var l, out var r);
                g.localPosition = new Vector3(x * 0.1f, 0, z * 0.085f);
                geese.Add((g, l, r));
            }
            VK.SetVisible(flock, false);
        }

        public override void OnEvent(SimEvent e) { if (e.Type == "geese") t = -1; }
        public void SeasonChanged(Season se) { if (se == Season.Autumn && t < 0) t = 0; }

        Vector3 PathPoint(float k)
        {
            double s = G.S0 - 0.7 + (G.S1 + 0.7 - (G.S0 - 0.7)) * k;
            var p = Path.Pos(s);
            float b = Mathf.Lerp(y0, y1, Mathf.Clamp01((float)((s - G.S0) / G.Len)));
            float far = Mathf.Abs(k - 0.5f) * 2;                       // 两头在远处的高空
            p += Path.Outward(System.Math.Max(0, System.Math.Min(Lay.L, s))) * far * far * 0.5f;
            p.y = b + 0.08f + far * far * 0.35f;
            return p;
        }

        public Vector3 HogPos(float k)
        {
            if (k < A) { var w = Path.Pos(G.S0); w.y = y0; return w; }                       // 雁群还在飞来：刺猬在门架下等
            if (k < B) { float q = Mathf.SmoothStep(0, 1, (k - A) / (B - A)); var w = Path.Pos(G.S0); w.y = y0 + q * 0.04f; return w; }   // 被抓起来
            float kk = (k - B) / (1 - B);
            var p = Path.Pos(G.S0 + G.Len * kk);
            p.y = Mathf.Lerp(y0, y1, kk) + Mathf.Sin(kk * Mathf.PI) * 0.1f + 0.04f * (1 - Mathf.Max(0, (kk - 0.9f) * 10));
            return p;
        }

        /// <summary>雁群远处的起点：身后、岛外侧的高空。</summary>
        Vector3 FarPoint()
        {
            var p = Path.Pos(System.Math.Max(0, G.S0 - 0.55)) + Path.Outward(G.S0) * 0.45f; p.y = y0 + 0.42f; return p;
        }

        public override void Tick(float dt, Season se, GateState st, Sim sim)
        {
            flap += dt * 9;
            foreach (var (g, l, r) in geese)
            {
                float a = Mathf.Sin(flap + g.localPosition.x * 20) * 35;
                if (l) l.localRotation = Quaternion.Euler(0, 0, a);
                if (r) r.localRotation = Quaternion.Euler(0, 0, -a);
            }
            bool flying = sim != null && sim.Hog.Mode == HogMode.Fly && sim.Hog.Next == G.Gi;
            if (flying)
            {
                float k = (float)sim.Hog.Prog;
                VK.SetVisible(flock, true);
                var over = HogPos(k) + Vector3.up * 0.065f;
                if (k < A)
                {
                    // 从远处高空斜着飞过来、越来越近，最后减速悬停在刺猬头顶
                    float q = k / A, e = 1 - (1 - q) * (1 - q);
                    var from = FarPoint(); var to = HogPos(A) + Vector3.up * 0.065f;
                    var p = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(q * Mathf.PI) * 0.05f;
                    flock.localPosition = p;
                    var d = to - from; d.y = 0;
                    flock.localRotation = Quaternion.Slerp(Quaternion.LookRotation(d.normalized, Vector3.up), Path.Rot(G.S0), Mathf.SmoothStep(0, 1, (q - 0.7f) / 0.3f));
                    flock.localScale = Vector3.one * Mathf.Clamp01(q * 8);
                    flap += dt * 4;   // 赶路时扇得更快
                }
                else
                {
                    flock.localPosition = over + Vector3.up * (k < B ? Mathf.Sin((k - A) / (B - A) * Mathf.PI) * 0.01f : 0);
                    flock.localRotation = Path.Rot(G.S0 + G.Len * Mathf.Max(0, (k - B) / (1 - B)));
                    flock.localScale = Vector3.one;
                }
                leaveFrom = flock.localPosition; wasFlying = true;
                t = -1; return;
            }
            if (wasFlying) { wasFlying = false; leave = 0; }
            if (leave >= 0)
            {
                // 放下刺猬后继续往前、往高处飞走，慢慢变远
                leave += dt / 2.6f;
                VK.SetVisible(flock, leave < 1);
                var fw = Path.Tangent(G.S1); 
                flock.localPosition = leaveFrom + fw * leave * 0.55f + Path.Outward(G.S1) * leave * leave * 0.3f + Vector3.up * leave * leave * 0.35f;
                flock.localRotation = Quaternion.LookRotation((fw + Path.Outward(G.S1) * leave * 0.6f).normalized, Vector3.up);
                flock.localScale = Vector3.one * Mathf.Clamp01((1 - leave) * 5);
                if (leave >= 1) leave = -1;
                return;
            }
            if (t >= 0)
            {
                t += dt / 5f;
                VK.SetVisible(flock, true);
                flock.localPosition = PathPoint(Mathf.Min(1, t));
                flock.localScale = Vector3.one * Mathf.Clamp01(Mathf.Min(t, 1 - t) * 6);
                flock.localRotation = Path.Rot(G.S0);
                if (t >= 1) { t = -1; VK.SetVisible(flock, false); }
            }
            else VK.SetVisible(flock, false);
        }
    }

    /// <summary>大雁：P2 的毛毡大雁（翅膀切成单独部件、枢轴在肩部）；没有就用折纸替身。</summary>
    public static class GooseKit
    {
        public static Transform Make(Transform parent, out Transform wingL, out Transform wingR)
        {
            var g = VK.Prop("Goose", parent);
            wingL = wingR = null;
            if (g)
            {
                PropFit.Height(g, 0.045f);
                foreach (Transform c in g.GetComponentsInChildren<Transform>(true))
                {
                    if (c.name.EndsWith("WingL")) wingL = c;
                    if (c.name.EndsWith("WingR")) wingR = c;
                }
                return g;
            }
            g = VK.Node("Goose", parent);
            VK.Ball("Body", g, Vector3.zero, new Vector3(0.01f, 0.008f, 0.024f), "Paper");
            wingL = VK.Node("WingL", g); VK.Ball("W", wingL, new Vector3(-0.025f, 0, 0), new Vector3(0.025f, 0.002f, 0.01f), "Paper");
            wingR = VK.Node("WingR", g); VK.Ball("W", wingR, new Vector3(0.025f, 0, 0), new Vector3(0.025f, 0.002f, 0.01f), "Paper");
            return g;
        }
    }
}
