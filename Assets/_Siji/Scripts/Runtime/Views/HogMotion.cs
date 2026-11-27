// 刺猬的姿态：把逻辑位置（Sim.Hog）变成画面上的位置和朝向，保证任何时候都贴着真实的接触面、不穿模。
//   · 接触面：平时是岛面（IslandBuilder.TopY，坎是一面圆角陡崖）；过谜题时换成冰面 / 踏脚石 / 木头 / 红果坡 / 冰阶 / 倒下的树干 / 吊桥 / 河床……
//   · 朝向：身体前后两点（各半个身长）都落在接触面上，身体沿两点连线——爬崖时自然立起来、翻过坎沿时圆滑转过去、凹角处鼻子不戳进墙
//   · 爬藤 / 冰阶 / 红果坡：按“沿接触面的路程”匀速前进（爬竖直那段稍慢），不会在平地磨蹭、到了崖面一下子窜上去
//   · 跳崖落软垫、蘑菇弹射、被吓得跳回去：缩成团走抛物线；站花 / 蘑菇、被大雁 / 蒲公英带飞：跟着道具走
using System;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class HogMotion
    {
        const float Half = 0.05f;           // 定朝向用的半身长（米）
        const float Reach = 0.066f;         // 防穿模检查的半身长（含鼻尖和屁股上的刺）
        readonly LevelView lv;
        LevelLayout Lay => lv.Lay;
        PathMap Path => lv.Path;
        Quaternion rot; bool hasRot;
        // 沿接触面的路程表（爬坎用）
        int arcGate = -1; string arcMethod; double[] arcS; float[] arcA;
        // 被吓得跳回去：起跳那一帧记住刺猬画面上真实的位置和高度（冰阶上 / 花台上 / 蘑菇伞上），整段跳都从这里出发
        bool inHop; float hopFromY; double hopFromS, lastS = double.NaN;

        public HogMotion(LevelView lv) { this.lv = lv; }
        public void Reset() { hasRot = false; arcGate = -1; inHop = false; lastS = double.NaN; }

        // 刺猬身体有 7 厘米宽，坎面在横向上是波浪形的（离小路中线越远越往低处鼓）：接触面取整个身宽上最高的那处，身体两侧才不会嵌进崖里
        static readonly float[] BodyU = { -0.03f, -0.015f, 0, 0.015f, 0.03f };
        float Ground(double s)
        {
            float y = -9;
            // 缺口里（吊桥 / 树桥 / 大雁 / 蒲公英那段断开的地方）没有地面，只有道具支撑面；浮岛在断口两头各留 4.5 厘米
            bool inGap = false;
            foreach (var g in Lay.Gates) if (IslandBuilder.IsGap(g.Type) && s > g.S0 + 0.046 && s < g.S1 - 0.046) { inGap = true; break; }
            if (!inGap) foreach (var u in BodyU) y = Mathf.Max(y, IslandBuilder.TopY(Lay, Path, s, u, out _, out _));
            // 道具支撑面（木头、踏脚石、填坑的雪、树干、吊桥、软垫……）：从道具模型上实测
            if (field != null && s >= field.s0 && s <= field.s0 + field.ds * (field.y.Length - 1))
            {
                double f = (s - field.s0) / field.ds; int i = Math.Min(field.y.Length - 2, (int)f);
                float a = field.y[i], b = field.y[i + 1];
                if (a > -8 || b > -8) y = Mathf.Max(y, Mathf.Lerp(Mathf.Max(a, b - 0.05f), Mathf.Max(b, a - 0.05f), (float)(f - i)));
            }
            return y;
        }

        /// <summary>只算浮岛表面（不含道具支撑面），用来定坡脚 / 坎脚这类基准高度。</summary>
        float IslandGround(double s)
        {
            float y = -9;
            foreach (var u in BodyU) y = Mathf.Max(y, IslandBuilder.TopY(Lay, Path, s, u, out _, out _));
            return y;
        }

        // ───────── 道具支撑面 ─────────
        //   刺猬附近的谜题点声明哪些道具能踩（GateView.Supports），这里沿小路每 2 毫米、在整个身宽上往下打射线量道具顶面；
        //   再做一次“最大坡度 45°”的包络：竖直的端面（木头两头、树根、坑沿）变成能迈上去的小坡，刺猬永远在道具表面之上。
        //   道具不动时沿用上次的结果，动了（推木头、雪球滚进坑、吊桥放下、树倒下）才重新量。
        class Field { public double s0; public float ds; public float[] y; public int sig; }
        Field field;
        readonly System.Collections.Generic.Dictionary<Transform, MeshCollider[]> cols = new System.Collections.Generic.Dictionary<Transform, MeshCollider[]>();
        readonly System.Collections.Generic.List<MeshCollider> active = new System.Collections.Generic.List<MeshCollider>();
        const float MaxSlope = 2.5f;   // 包络坡度上限约 68°：竖直端面变成很短的小坡，台阶靠身体姿态迈上去（坡太缓刺猬会踩在“虚拟坡”上悬空）

        /// <summary>道具上用来量支撑面 / 巡检的碰撞体（只取 LOD0，跳过木头上的小装饰）。</summary>
        public static MeshCollider[] CollidersOf(Transform t, System.Collections.Generic.Dictionary<Transform, MeshCollider[]> cache)
        {
            if (cache.TryGetValue(t, out var c) && c != null && c.Length > 0 && c[0]) return c;
            var list = new System.Collections.Generic.List<MeshCollider>();
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name;
                if (n.StartsWith("LOD") && !n.StartsWith("LOD0")) continue;
                if (n == "Deco" || n == "Dew" || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                var mc = mf.GetComponent<MeshCollider>(); if (!mc) mc = mf.gameObject.AddComponent<MeshCollider>();   // 注意 Unity 的“假 null”不能用 ??
                mc.sharedMesh = mf.sharedMesh;
                list.Add(mc);
            }
            return cache[t] = list.ToArray();
        }

        void UpdateField(Sim sim)
        {
            active.Clear();
            double s = sim.Hog.S, lo = double.MaxValue, hi = double.MinValue;
            foreach (var v in lv.Gates)
            {
                if (v == null || v.G == null || s < v.G.S0 - 0.2 || s > v.G.S1 + 0.2) continue;
                bool any = false;
                foreach (var t in v.Supports()) if (t && t.gameObject.activeInHierarchy) { foreach (var c in CollidersOf(t, cols)) if (c && c.gameObject.activeInHierarchy) { active.Add(c); any = true; } }
                if (any) { lo = Math.Min(lo, v.G.S0 - 0.12); hi = Math.Max(hi, v.G.S1 + 0.14); }
            }
            if (active.Count == 0) { field = null; return; }
            int sig = 17;
            // 用相对浮岛的局部矩阵做缓存签名，彻底消除转岛时每帧数百次物理 Raycast 重建高度场
            var invLv = lv.transform.worldToLocalMatrix;
            for (int ci = 0; ci < active.Count; ci++)
            {
                var c = active[ci];
                var m = invLv * c.transform.localToWorldMatrix;
                sig = sig * 31 + c.GetHashCode();
                sig = sig * 31 + (m.GetColumn(3) * 2000 + m.GetColumn(1) * 500 + m.GetColumn(0) * 300).GetHashCode();
            }
            if (field != null && field.sig == sig && Math.Abs(field.s0 - lo) < 1e-6) return;
            Physics.SyncTransforms();
            const float ds = 0.002f;
            int n = (int)((hi - lo) / ds) + 1;
            var y = new float[n];
            for (int i = 0; i < n; i++)
            {
                double x = lo + i * ds; float best = -9;
                foreach (var u in BodyU)
                {
                    var p = Path.Pos(x, u); p.y = 3;
                    var ray = new Ray(lv.transform.TransformPoint(p), -lv.transform.up);
                    foreach (var c in active)
                        if (c.Raycast(ray, out var hit, 6)) best = Mathf.Max(best, lv.transform.InverseTransformPoint(hit.point).y);
                }
                y[i] = best;
            }
            // 45° 包络：前后各扫一遍
            float k = MaxSlope * ds;
            for (int i = 1; i < n; i++) if (y[i - 1] > -8) y[i] = Mathf.Max(y[i], y[i - 1] - k);
            for (int i = n - 2; i >= 0; i--) if (y[i + 1] > -8) y[i] = Mathf.Max(y[i], y[i + 1] - k);
            field = new Field { s0 = lo, ds = ds, y = y, sig = sig };

        }
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        GateView View(int gi) { foreach (var v in lv.Gates) if (v != null && v.G != null && v.G.Gi == gi) return v; return null; }

        public void Place(HedgehogView hog, Sim sim, float dt)
        {
            var h = sim.Hog;
            var g = sim.GateAt(h.Next);
            var v = g != null ? View(g.Gi) : null;
            double s = h.S;
            UpdateField(sim);
            Func<double, float> prof = Ground;     // 接触面（null = 用 fixedY，身体保持水平）
            float fixedY = 0;
            bool curl = h.Curl > 0, walking = h.Mode == HogMode.Walk;
            float walkRate = 1;
            float face = 0;                        // 0 = 朝前进方向，1 = 转身面向玩家（站在花台 / 蘑菇上时）

            switch (h.Mode)
            {
                case HogMode.Cross when g != null:
                    walking = g.Type != GateType.Drop;
                    Cross(g, v, h, ref s, ref prof, ref fixedY, ref curl, ref walking, ref walkRate);
                    if (g.Type == GateType.Flower || g.Type == GateType.Mush) face = 1 - Smooth((float)h.Prog / 0.3f);
                    break;
                case HogMode.Board when g != null:
                    {
                        // 走上花朵 / 蘑菇伞盖：一步步迈上去
                        double stand = v is FlowerView fv ? fv.StandS : v is MushView mv ? mv.StandS : g.S0;
                        float py = v is FlowerView fv2 ? fv2.PlatformY : v is MushView mv2 ? mv2.PlatformY : Ground(g.S0);
                        float k = Smooth((float)h.Prog);
                        s = g.S0 + (stand - g.S0) * k;
                        if (v is MushView)
                        {
                            // 蘑菇伞盖比刺猬还高：缩成团跳上去
                            fixedY = Mathf.Lerp(Ground(g.S0), py, k) + Mathf.Sin(k * Mathf.PI) * 0.055f;
                            curl = k > 0.08f && k < 0.9f; walking = !curl;
                        }
                        else
                        {
                            // 花台当作一块高出地面的圆台：前脚先踩上花瓣、身体前高后低，重心越过花台边后才整只站平（不再整只平抬、后半身悬在空地上方）
                            const double R = 0.052;    // 花台半径 0.0475（FlowerView 花台宽 0.095）再放宽半个脚掌：站定时前后两脚都算在花瓣上，接 Ride 时身体不会突然一抖
                            double cs = stand; float pyB = py + 0.002f;
                            prof = x => Math.Abs(x - cs) <= R ? pyB : Ground(x);
                            walking = true; face = k;
                            break;
                        }
                        prof = null; face = k;
                        break;
                    }
                case HogMode.Ride when g != null:
                    s = v is FlowerView fr ? fr.HeadS : v is MushView mr ? mr.StandS : s;
                    fixedY = v is FlowerView fr2 ? fr2.PlatformY : v is MushView mr2 ? mr2.PlatformY : Ground(s);
                    prof = null; face = 1;
                    break;
                case HogMode.Lift when g != null:
                    {
                        float top = Ground(g.At + 0.03);
                        if (v is MushView mv)
                        {
                            // 蘑菇弹射：缩成团飞一道弧落到坎顶
                            float k = (float)h.Prog;
                            s = mv.StandS + (g.At + 0.012 - mv.StandS) * k;
                            fixedY = Mathf.Lerp(mv.PlatformY, top, Smooth(k)) + Mathf.Sin(k * Mathf.PI) * 0.07f;
                            fixedY += 0.012f * hog.Curl;   // 缩成球时身体下沿比站着低几毫米：按缩球程度抬起，不陷进伞面
                            fixedY += 0.007f * (1 - k);   // 弹起那一下伞面正被压扁、刺猬还没缩好：开头多留几毫米，落到坎顶时归零
                            curl = true; face = 1 - k;
                        }
                        else if (v is FlowerView fv) { s = fv.HeadS; fixedY = fv.PlatformY; face = 1; }
                        prof = null;
                        break;
                    }
                case HogMode.Fly when g != null:
                    {
                        float k = (float)h.Prog;
                        Vector3 p = v is GeeseView gv ? gv.HogPos(k) : v is DandeView dv ? dv.HogPos(k) : v is TurtleView tv ? tv.HogPos(k) : v is SwingView sv ? sv.HogPos(k) : Path.Pos(s);
                        // 大雁 / 乌龟 / 秋千藤：前一段刺猬还在原地等（雁群飞来、乌龟游过来、藤荡过来）
                        double wait = v is GeeseView ? 0.44 : v is TurtleView ? 0.42 : v is SwingView ? 0.4 : 0;
                        s = g.S0 + g.Len * Math.Max(0, (h.Prog - wait) / (1 - wait));
                        Place(hog, p, Path.Rot(s), dt, false);
                        hog.walking = false; hog.curlTarget = v is SwingView sv2 && sv2.Hanging(k) ? 1 : 0;   // 抓着藤荡的时候缩成团
                        return;
                    }
                case HogMode.Hop:
                    {
                        // 被吓到跳回去：缩成团、小小一跳
                        float k = (float)h.Prog;
                        // 起跳点用上一帧画面上的真实位置 / 高度：支撑面（冰阶、荷叶、吊桥……）在换季那一帧就撤掉了，不能再按 Ground(HopFrom) 重算，否则会先掉到崖脚 / 塘底再往回跳；
                        // 花台 / 蘑菇上画面站位（StandS / HeadS）和逻辑位置（坎面 At）不同，也要从画面站位退回去，不会瞬移贴到坎壁上
                        if (!inHop) { hopFromY = hog.transform.localPosition.y; hopFromS = double.IsNaN(lastS) ? h.HopFrom : lastS; inHop = true; }
                        bool plat = g != null && (v is FlowerView || v is MushView);
                        float from = hopFromY;
                        if (plat) face = 1 - k;
                        s = hopFromS + (h.HopTo - hopFromS) * (plat ? Smooth(k) : k);
                        if (plat)
                            fixedY = Mathf.Lerp(from, Ground(h.HopTo), Smooth(k)) + Mathf.Sin(k * Mathf.PI) * 0.025f;
                        else fixedY = Mathf.Max(Ground(s), Mathf.Lerp(from, Ground(h.HopTo), k)) + Mathf.Sin(k * Mathf.PI) * 0.03f;
                        if (v is IcefallView ivH) fixedY = Mathf.Max(fixedY, ivH.StepTop(s) + 0.003f);   // 冰阶还没化完：跳回去时从冰阶上面过，不穿进冰块
                        if (v is RiverView rvH) fixedY = Mathf.Max(fixedY, rvH.IceTopAt(s) + 0.004f);   // 河上正在结冰：跳回去不嵌进冰层
                        prof = null; curl = true;
                        break;
                    }
                case HogMode.Home:
                    {
                        var p = Path.Pos(s); p.y = Ground(s);
                        homeT += dt; p.y += Mathf.Abs(Mathf.Sin(homeT * 7)) * 0.016f * Mathf.Clamp01(1 - homeT / (HomeView.LookPlayerAt + 0.6f));
                        var look = -new Vector3(p.x, 0, p.z);
                        var fam = lv.Home != null ? lv.Home.Family : null;
                        if (fam != null && fam.Count > 0 && homeT < HomeView.LookPlayerAt)
                        {
                            var mid = Vector3.zero; int n = 0; foreach (var f in fam) if (f) { mid += f.localPosition; n++; }
                            if (n > 0) { look = mid / n - p; look.y = 0; }
                        }
                        Place(hog, p, Quaternion.LookRotation(look.sqrMagnitude > 1e-6f ? look.normalized : Path.Tangent(s), Vector3.up), dt, false);
                        hog.walking = false; hog.curlTarget = 0;
                        return;
                    }
            }

            if (h.Mode != HogMode.Hop) inHop = false;
            lastS = s;
            if (h.Mode != HogMode.Home) homeT = 0;
            // 卡住超过 1.5 秒：转过身来看看玩家（最多转约 36°，免得在坎边转身蹭到崖壁）
            if (h.Mode == HogMode.Wait && lv.Sim.Block().HasValue) waitT += dt; else waitT = 0;
            float lookK = Smooth((waitT - 1.5f) / 0.8f) * 0.4f;
            if (prof == null)
            {
                var p = Path.Pos(s); p.y = fixedY;
                Place(hog, p, LookAtPlayer(Face(Path.Rot(s), p, face), p, lookK), dt, false);
                arch = 0;
            }
            else
            {
                var (p, r) = Pose(prof, s);
                Place(hog, p, LookAtPlayer(Face(r, p, face), p, lookK), dt, true);
            }
            // 翻坎沿：身体跨在凸角上时顺势拱起、脚收拢（最多半团），过了坎沿再舒展开——不再是刚体一只脚悬空
            float bend = curl ? 1 : Mathf.Clamp01((arch - 0.004f) / 0.014f) * 0.5f;
            hog.walking = walking && bend < 0.3f;
            hog.walkSpeed = walkRate;
            hog.curlTarget = bend;
        }

        void Place(HedgehogView hog, Vector3 p, Quaternion target, float dt, bool onSurface)
        {
            hog.transform.localPosition = p;
            if (!hasRot || dt <= 0) { rot = target; hasRot = true; }
            else rot = Quaternion.Slerp(rot, target, 1 - Mathf.Exp(-dt * (onSurface ? 18 : 10)));
            hog.transform.localRotation = rot;
        }

        /// <summary>转身面向玩家（玩家在浮岛原点）。</summary>
        float waitT, homeT;
        Camera _cachedCam;
        readonly System.Collections.Generic.List<Vector2> _hullTmp = new System.Collections.Generic.List<Vector2>(32);

        /// <summary>朝玩家转一点（k = 转过去的比例）。玩家位置按摄像机实际位置算（小岛模式下玩家不在岛心）。</summary>
        Quaternion LookAtPlayer(Quaternion along, Vector3 p, float k)
        {
            if (k <= 0.001f) return along;
            if (!_cachedCam) _cachedCam = Camera.main;
            if (!_cachedCam) return along;
            var look = lv.transform.InverseTransformPoint(_cachedCam.transform.position) - p; look.y = 0;
            if (look.sqrMagnitude < 1e-6f) return along;
            return Quaternion.Slerp(along, Quaternion.LookRotation(look.normalized, Vector3.up), k);
        }

        static Quaternion Face(Quaternion along, Vector3 p, float k)
        {
            return along;   // 刺猬站在花台 / 蘑菇上也一直朝着路的前方（不再转身看玩家）
#pragma warning disable CS0162
            if (k <= 0.001f) return along;
            var look = -new Vector3(p.x, 0, p.z);
            if (look.sqrMagnitude < 1e-6f) return along;
            return Quaternion.Slerp(along, Quaternion.LookRotation(look.normalized, Vector3.up), Smooth(k));
#pragma warning restore CS0162
        }

        /// <summary>
        /// 身体姿态：取前后各半个身长、都落在接触面上的两点，身体中心放在两点连线的中点、沿连线方向；
        /// 再检查整个身长范围内接触面有没有高出这条连线（坎沿那种凸角），有就把身体往外抬，保证肚皮不嵌进去。
        /// 凹角（墙根）处连线在空中，身体自然斜靠着，鼻子不会戳进墙。
        /// </summary>
        float arch;   // 上一次 Pose 算出的“跨坎沿高度”
        (Vector3 pos, Quaternion rot) Pose(Func<double, float> prof, double s)
        {
            var b = Walk(prof, s, -1, out double sb); var f = Walk(prof, s, 1, out double sf);
            var fwd = f - b; if (fwd.sqrMagnitude < 1e-8f) fwd = Path.Tangent(s);
            fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, Path.Tangent(s)).normalized;
            var up = Vector3.Cross(fwd, right).normalized;
            var mid = (b + f) * 0.5f;
            float halfChord = Vector3.Distance(b, f) * 0.5f;
            // 肚皮底下那一段地面的“上凸包”（在连线坐标系里）：凹角处凸包就是这条连线；坎沿那种凸角，凸包是“后脚—坎沿—前脚”两段。
            // 身体落在刺猬当前位置正上方的那一段凸包上、沿那一段的方向——翻坎沿时身体搭在坎沿和一只脚之间转过去，既不嵌进去也不整体悬空。
            var hull = _hullTmp; hull.Clear();
            double lo = Math.Min(sb, sf), hi = Math.Max(sb, sf);
            for (int i = 0; i <= 40; i++)
            {
                double x = lo + (hi - lo) * i / 40;
                var q = Path.Pos(x); q.y = prof(x);
                var d = q - mid;
                var pt = new Vector2(Mathf.Clamp(Vector3.Dot(d, fwd), -halfChord, halfChord), Mathf.Max(0, Vector3.Dot(d, up)));
                if (i == 0 || i == 40) pt.y = 0;
                while (hull.Count >= 2)
                {
                    var o = hull[hull.Count - 2]; var a = hull[hull.Count - 1];
                    if ((a.x - o.x) * (pt.y - o.y) - (a.y - o.y) * (pt.x - o.x) >= 0) hull.RemoveAt(hull.Count - 1); else break;   // 保留上凸包
                }
                hull.Add(pt);
            }
            arch = 0; foreach (var hp in hull) arch = Mathf.Max(arch, hp.y);   // 身体跨在凸起的坎沿上有多高
            var p0 = Path.Pos(s); p0.y = prof(s);
            float a0 = Mathf.Clamp(Vector3.Dot(p0 - mid, fwd), hull[0].x, hull[hull.Count - 1].x);
            int k = 0; while (k < hull.Count - 2 && hull[k + 1].x < a0) k++;
            var h0 = hull[k]; var h1 = hull[Mathf.Min(k + 1, hull.Count - 1)];
            float tt = h1.x - h0.x > 1e-6f ? (a0 - h0.x) / (h1.x - h0.x) : 0;
            var c2 = Vector2.Lerp(h0, h1, tt);
            var dir2 = h1 - h0; if (dir2.sqrMagnitude < 1e-10f) dir2 = Vector2.right;
            var nf = (fwd * dir2.x + up * dir2.y).normalized;
            var nup = Vector3.Cross(nf, right).normalized;
            return (mid + fwd * c2.x + up * c2.y, Quaternion.LookRotation(nf, nup));
        }

        /// <summary>从 s 沿接触面往前（dir=1）/ 往后走半个身长，返回那一点。</summary>
        Vector3 Walk(Func<double, float> prof, double s, int dir, out double xs)
        {
            const double step = 0.0012;
            double x = s; float y = prof(s), acc = 0;
            for (int i = 0; i < 160 && acc < Half; i++)
            {
                double nx = x + dir * step; float ny = prof(nx);
                if (ny < -8) break;   // 前面是缺口（没有地面也没有道具）：身体停在崖边，不往下栽
                float d = Mathf.Sqrt((float)(step * step) + (ny - y) * (ny - y));
                if (acc + d >= Half) { float t = (Half - acc) / d; x = x + dir * step * t; y = Mathf.Lerp(y, ny, t); acc = Half; break; }
                acc += d; x = nx; y = ny;
            }
            xs = x;
            var p = Path.Pos(x); p.y = y; return p;
        }

        // ───────── 过谜题点 ─────────
        void Cross(Gate g, GateView v, HogState h, ref double s, ref Func<double, float> prof, ref float fixedY, ref bool curl, ref bool walking, ref float walkRate)
        {
            float t = (float)h.Prog;
            switch (g.Type)
            {
                case GateType.Vine:
                    prof = Ground; walkRate = 1.3f;
                    s = ArcS(g, h.Method, prof, t);
                    break;
                case GateType.Icefall:
                    {
                        var iv = v as IcefallView;
                        prof = x => Mathf.Max(Ground(x), iv != null ? iv.StepTop(x) : -9);
                        walkRate = 1.2f;
                        s = ArcS(g, h.Method, prof, t);
                        break;
                    }
                case GateType.Apples:
                    {
                        // 顺着红果堆成的斜坡走上去
                        float foot = IslandGround(g.At - 0.03); int n = g.N; double at = g.At;   // 坡脚只看岛面（Ground 含果堆支撑面，会把整条坡抬高一截）
                        prof = x => x < at ? Mathf.Max(Ground(x), foot + Mathf.Max(0, n * (float)Levels.PileH - (float)(at - x) * (float)(Levels.PileH / Levels.PileRun)) - 0.002f) : Ground(x);
                        s = ArcS(g, h.Method, prof, t);
                        break;
                    }
                case GateType.River:
                    {
                        var rv = v as RiverView;
                        if (h.Method == "stones" && rv != null && rv.StoneS.Count > 0)
                        {
                            // 踏脚石：一块一块跳过去（岸 → 石 → 石 → 石 → 岸），每一跳一道小弧
                            var nodes = new System.Collections.Generic.List<double> { g.S0 }; nodes.AddRange(rv.StoneS); nodes.Add(g.S1);
                            int i = 0; while (i < nodes.Count - 2 && s > nodes[i + 1]) i++;
                            float f = Mathf.Clamp01((float)((s - nodes[i]) / Math.Max(1e-4, nodes[i + 1] - nodes[i])));
                            float ya = Ground(nodes[i]), yb = Ground(nodes[i + 1]);
                            fixedY = Mathf.Lerp(ya, yb, Smooth(f)) + Mathf.Sin(f * Mathf.PI) * 0.02f;
                            float under = float.MinValue; for (int q = -4; q <= 4; q++) under = Mathf.Max(under, Ground(s + q * 0.011));
                            fixedY = Mathf.Max(fixedY, under + 0.004f);   // 跳的弧线始终高过身下的岸边
                            prof = null; walking = f < 0.15f || f > 0.85f;
                        }
                        else if (h.Method == "log") prof = Ground;                       // 木头：支撑面直接量木头
                        else if (rv != null) { prof = x => x > g.S0 && x < g.S1 ? Mathf.Max(Ground(x), rv.IceTopAt(x)) : Ground(x); }   // 冰面：只踩真正冻上的冰（IceTopAt：冰没冻到的地方返回 MinValue）——以前无条件按“冰面高度”走，冰还没冻到时就是踏在水面上
                        break;
                    }
                case GateType.Lily:
                    {
                        // 荷叶：一片一片跳过去（岸 → 叶 → 叶 → 叶 → 岸），荷叶顶面由支撑面量出来
                        var lv = v as LilyView;
                        if (lv != null && lv.PadS.Count > 0)
                        {
                            var nodes = new System.Collections.Generic.List<double> { g.S0 }; nodes.AddRange(lv.PadS); nodes.Add(g.S1);
                            int i = 0; while (i < nodes.Count - 2 && s > nodes[i + 1]) i++;
                            float f = Mathf.Clamp01((float)((s - nodes[i]) / Math.Max(1e-4, nodes[i + 1] - nodes[i])));
                            float ya = Ground(nodes[i]), yb = Ground(nodes[i + 1]);
                            fixedY = Mathf.Lerp(ya, yb, Smooth(f)) + Mathf.Sin(f * Mathf.PI) * 0.022f;
                            float under = float.MinValue; for (int q = -4; q <= 4; q++) under = Mathf.Max(under, Ground(s + q * 0.011));
                            fixedY = Mathf.Max(fixedY, under + 0.004f);
                            prof = null; walking = f < 0.15f || f > 0.85f;
                        }
                        break;
                    }
                case GateType.Mole:
                    {
                        // 地道：走到洞口缩成团钻下去，从石头底下穿过去，再从另一个洞口钻出来
                        double sa = g.S0 + MoleView.HoleIn, sb = g.S1 - MoleView.HoleIn;
                        float dIn = Smooth(Mathf.Clamp01((float)((s - (sa - 0.012)) / 0.03))), dOut = Smooth(Mathf.Clamp01((float)(((sb + 0.012) - s) / 0.03)));
                        float dive = Mathf.Min(dIn, dOut);
                        if (dive > 0.001f) { fixedY = Ground(s) - 0.09f * dive; prof = null; curl = dive > 0.15f; walking = !curl; }
                        break;
                    }
                case GateType.Pond:
                    // 按冰冻程度在草地和冰面之间插值：冰化了刺猬就顺势沉回草地涉水而过，不会继续踩在化开的水面上，也不会突然掉下去
                    if (h.Method == "ice" && v is PondView pv) { float surf = pv.SurfaceY + 0.002f, ik = Mathf.Clamp01(pv.Ice); prof = x => x > g.S0 && x < g.S1 ? Mathf.Max(Ground(x), Mathf.Lerp(Ground(x), surf, ik)) : Ground(x); }
                    break;
                case GateType.Pit:      // 踩着填平坑的雪（支撑面量雪和坑沿）
                case GateType.Tree:     // 踩着倒下的树干（支撑面量树干，从树根那头爬上去）
                case GateType.Bridge:   // 踩着放下的吊桥
                    prof = Ground;
                    break;
                case GateType.Dam:
                    if (v is DamView damV) prof = x => Mathf.Max(Ground(x), damV.MudNowY + 0.002f);   // 跟着此刻看得见的泥面走（泥面还在升时不悬在上方）
                    break;
                case GateType.Drop:
                    {
                        // 走到崖边 → 缩成团跳下去落在软垫上 → 从软垫上走下来
                        var dv = v as DropView;
                        double padS = dv != null ? dv.PadS : g.At + 0.035;
                        float padY = dv != null ? dv.PadTop : Ground(g.S1);
                        float top = Ground(g.At - 0.03), foot = Ground(g.At + 0.03);
                        double edge = g.At - 0.016;
                        if (t < 0.3f) { s = g.S0 + (edge - g.S0) * (t / 0.3f); prof = Ground; walking = true; }
                        else if (t < 0.62f)
                        {
                            float k = (t - 0.3f) / 0.32f;
                            s = edge + (padS - edge) * (1 - (1 - k) * (1 - k));            // 先往前冲出崖沿
                            fixedY = Mathf.Lerp(top, padY, Mathf.Pow(k, 2.2f)) + Mathf.Sin(k * Mathf.PI) * 0.035f;   // 再往下落
                            prof = null; curl = true; walking = false;
                        }
                        else
                        {
                            // 落在软垫上，缩着团往前滚一段，离崖够远了再展开
                            float k = (t - 0.62f) / 0.38f;
                            s = padS + (g.S1 - padS) * Smooth(k);
                            prof = Ground;
                            curl = k < 0.75f; walking = !curl;
                        }
                        break;
                    }
                case GateType.Flower:
                case GateType.Mush:
                    {
                        // 从花上 / 蘑菇上下来之后：已经在坎顶，往前走完这一段
                        float top = Ground(g.At + 0.03);
                        double from = g.Type == GateType.Flower && v is FlowerView fv ? fv.HeadS : g.At + 0.012;
                        s = from + (g.S1 - from) * t;
                        double at = g.At;
                        if (g.Type == GateType.Flower && v is FlowerView fb)
                        {
                            // 花台（支撑面量花瓣）→ 坎顶：花台边离崖约 2 厘米，中间搭一段平滑的“桥面”，脚不会悬在缝上、身体也不会压进花台边
                            float py = fb.PlatformY; double e0 = fb.HeadS + 0.03, e1 = g.At + 0.008;
                            prof = x => Mathf.Max(Ground(x), x <= e0 ? py : x >= e1 ? -9f : Mathf.Lerp(py, top, Smooth((float)((x - e0) / (e1 - e0)))));
                        }
                        else if (g.Type == GateType.Flower) prof = Ground;
                        else prof = x => x < at ? top : Ground(x);
                        break;
                    }
            }
        }

        /// <summary>两岸是岛面、中间是另一层表面（冰 / 石 / 木头 / 树干），在岸边 edge 米内平滑接上。</summary>
        Func<double, float> Banked(Gate g, float surf, float edge = 0.03f, bool overGap = false)
        {
            return x =>
            {
                float e = Smooth((float)Math.Min(x - g.S0, g.S1 - x) / edge);
                float gr = Ground(x);
                return Mathf.Lerp(gr, overGap ? surf : Mathf.Max(surf, gr - 0.05f), e);
            };
        }

        /// <summary>爬坎：按沿接触面的路程匀速前进（竖直的那段按 1.4 倍算，爬得稍慢），t = 0~1 → s。</summary>
        double ArcS(Gate g, string method, Func<double, float> prof, float t)
        {
            if (arcGate != g.Gi || arcMethod != method || arcS == null)
            {
                const int N = 240;
                arcS = new double[N + 1]; arcA = new float[N + 1];
                float py = prof(g.S0), acc = 0;
                for (int i = 0; i <= N; i++)
                {
                    double x = g.S0 + (g.S1 - g.S0) * i / N; float y = prof(x);
                    if (i > 0) { float dx = (float)((g.S1 - g.S0) / N), dy = (y - py) * 1.4f; acc += Mathf.Sqrt(dx * dx + dy * dy); }
                    arcS[i] = x; arcA[i] = acc; py = y;
                }
                arcGate = g.Gi; arcMethod = method;
            }
            float target = Mathf.Clamp01(t) * arcA[arcA.Length - 1];
            int lo = 0, hi = arcA.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (arcA[mid] < target) lo = mid; else hi = mid; }
            float span = arcA[hi] - arcA[lo];
            return arcS[lo] + (arcS[hi] - arcS[lo]) * (span > 1e-6f ? (target - arcA[lo]) / span : 0);
        }
    }
}
