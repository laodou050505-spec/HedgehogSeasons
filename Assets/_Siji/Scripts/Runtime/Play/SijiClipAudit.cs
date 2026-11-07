// 开发用：刺猬穿模巡检。每帧在刺猬身体里取一圈点，换算到岛面坐标 (s, u)，和岛面高度比——
//   身体点低于岛面超过容差就记一笔（按关卡汇总最深的一次、当时的模式和谜题点）。缺口（吊桥 / 树桥 / 大雁 / 蒲公英）上方没有地面，不算。
//   结果写到 /tmp/siji_clip.txt。平时不在场景里，由自动测试时挂上。
using System.Collections.Generic;
using System.IO;
using System.Text;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiClipAudit : MonoBehaviour
    {
        public LevelView level;
        public float tolerance = 0.004f;
        public string outFile = "/tmp/siji_clip.txt";
        readonly Dictionary<string, (float depth, string where)> worst = new Dictionary<string, (float, string)>();
        readonly Dictionary<string, (float depth, string where)> worstProp = new Dictionary<string, (float, string)>();
        readonly Dictionary<string, (float gap, string where)> worstFloat = new Dictionary<string, (float, string)>();
        // 踏空：刺猬在缺口 / 水面上方走或站，但脚下 2 厘米内没有任何看得见的东西（支撑面是隐形的、或者桥 / 冰 / 木头 / 雪还没到位）
        readonly Dictionary<string, (float frames, string where)> unseen = new Dictionary<string, (float, string)>();
        static readonly RaycastHit[] rayHits = new RaycastHit[16];
        /// <summary>从 p 往下 4 厘米内有没有看得见的东西：先找挂着网格的渲染器（不管有没有碰撞体），只认正在显示的、不透明度够的。</summary>
        bool VisibleBelow(Vector3 p, out string what)
        {
            what = null;
            var lp = level.transform.InverseTransformPoint(p);
            float th = Mathf.Atan2(lp.x, lp.z); double s = (th - level.Path.Theta0) * level.Path.R; float u = new Vector2(lp.x, lp.z).magnitude - level.Path.R;
            // 岛面（缺口外）
            bool gap = false; foreach (var g in level.Lay.Gates) if (IslandBuilder.IsGap(g.Type) && s > g.S0 + 0.004 && s < g.S1 - 0.004) gap = true;
            float ground = IslandBuilder.TopY(level.Lay, level.Path, s, u, out _, out _);
            if (!gap && lp.y - ground < 0.03f) { what = "岛面"; return true; }
            // 道具：所有正在显示的渲染器，网格包围盒覆盖到这个点正下方 4 厘米内
            foreach (var v in level.Gates)
                foreach (var r in v.Root.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || !r.isVisible && Application.isPlaying && false) continue;
                    var n = r.name; if (n.Contains("Shadow") || n.Contains("Outline")) continue;
                    var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
                    var m = r.sharedMaterial; float alpha = m && m.HasProperty("_Alpha") ? m.GetFloat("_Alpha") : 1;
                    if (n.Contains("Water") || n.Contains("Strip") || n.Contains("Pool"))
                    {
                        float ice = m && m.HasProperty("_Ice") ? m.GetFloat("_Ice") : 0;
                        if (ice < 0.6f) continue;   // 没冻住的水面不能踩
                    }
                    else if (alpha < 0.5f) continue;
                    if (r.transform.lossyScale.y < 0.05f) continue;   // 缩没了的（还在长 / 已经缩回去）
                    var b = r.bounds;
                    if (p.x < b.min.x - 0.005f || p.x > b.max.x + 0.005f || p.z < b.min.z - 0.005f || p.z > b.max.z + 0.005f) continue;
                    if (b.max.y < p.y - 0.04f || b.min.y > p.y + 0.02f) continue;
                    what = v.G.Type + "/" + n; return true;
                }
            return false;
        }
        readonly Dictionary<Transform, MeshCollider[]> cache = new Dictionary<Transform, MeshCollider[]>();
        readonly List<(MeshCollider c, string name)> obs = new List<(MeshCollider, string)>();
        readonly List<Vector3> pts = new List<Vector3>();
        int frames;
        // 等待间距：刺猬停下等机关时，身体离这个机关的道具最近多远（贴得太近不好看）
        readonly Dictionary<string, (float gap, string where)> waitGap = new Dictionary<string, (float, string)>();
        public static float MinGapTo(GateView v, Transform hog, List<Vector3> body)
        {
            float best = 9;
            var wb = new List<Vector3>(); foreach (var lp in body) wb.Add(hog.TransformPoint(lp));
            float baseY = hog.position.y;
            foreach (var mf in v.Root.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>(); var m = mf.sharedMesh;
                if (!r || !r.enabled || !m || !m.isReadable) continue;
                string n = mf.name;
                if (n.Contains("Strip") || n.Contains("Water") || n.Contains("Pool") || n.Contains("Curtain") || n.Contains("Mud") || n.Contains("Rapids") || n.Contains("Shadow") || n.Contains("Outline")) continue;
                if (r.bounds.SqrDistance(hog.position) > 0.04f) continue;   // 20cm 外的不管
                var vs = m.vertices; int step = Mathf.Max(1, vs.Length / 3000); var tr = mf.transform;
                for (int i = 0; i < vs.Length; i += step)
                {
                    var w = tr.TransformPoint(vs[i]);
                    if (w.y < baseY + 0.012f) continue;   // 贴地的草皮 / 河岸不算
                    foreach (var b in wb) { float d = (w - b).magnitude; if (d < best) best = d; }
                }
            }
            return best;
        }

        void Start()
        {
            // 身体：略小于外形的椭球内的点（脚掌允许踩进地面一点点，所以最低一层抬高 8 毫米）
            foreach (float z in new[] { -0.042f, -0.021f, 0, 0.021f, 0.042f })
                foreach (float y in new[] { 0.008f, 0.03f, 0.055f })
                    foreach (float x in new[] { -0.022f, 0, 0.022f })
                    {
                        float e = (z / 0.05f) * (z / 0.05f) + ((y - 0.032f) / 0.04f) * ((y - 0.032f) / 0.04f) + (x / 0.035f) * (x / 0.035f);
                        if (e <= 1.05f) pts.Add(new Vector3(x, y, z));
                    }
        }

        [Tooltip("调试：悬空超过这个值（米）就暂停编辑器，0 = 不暂停")] public float breakOnFloat;
        public string lastBreak;

        void LateUpdate()
        {
            if (!level || level.Sim == null || !level.Hog) return;
            var sim = level.Sim; var lay = level.Lay; var path = level.Path;
            if (sim.Hog.Mode == HogMode.Fly || sim.Won) return;
            if (sim.Hog.Mode == HogMode.Cross && sim.GateAt(sim.Hog.Next)?.Type == GateType.Mole) return;   // 钻地道：故意在地下
            frames++;
            var hog = level.Hog.transform;
            if (sim.Hog.Mode == HogMode.Wait && sim.Hog.Curl <= 0)
            {
                var gw = sim.GateAt(sim.Hog.Next);
                string key = sim.Level.Id + " " + (gw != null ? gw.Type.ToString() : "-") + "#" + sim.Hog.Next;
                if (gw != null && !waitGap.ContainsKey(key))
                    foreach (var v in level.Gates) if (v != null && v.G != null && v.G.Gi == gw.Gi) { waitGap[key] = (MinGapTo(v, hog, pts), $"s={sim.Hog.S:F3} S0={gw.S0:F3}"); break; }
            }
            float deepest = 0; Vector3 at = Vector3.zero;
            // 缩成团时身体是个球：把检查点按卷曲程度收拢到球面上
            float curl = level.Hog.Curl;
            var ballC = new Vector3(0, 0.03f, 0);
            foreach (var lp0 in pts)
            {
                var lp = Vector3.Lerp(lp0, ballC + (lp0 - ballC).normalized * Mathf.Min((lp0 - ballC).magnitude, 0.026f), curl);
                var w = level.transform.InverseTransformPoint(hog.TransformPoint(lp));
                float th = Mathf.Atan2(w.x, w.z); double s = (th - path.Theta0) * path.R; float u = new Vector2(w.x, w.z).magnitude - path.R;
                if (s < 0 || s > lay.L) continue;
                if (Mathf.Abs(u) > IslandBuilder.WidthAt(lay, s) * 0.45f) continue;
                bool gap = false; foreach (var g in lay.Gates) if (IslandBuilder.IsGap(g.Type) && s > g.S0 - 0.005 && s < g.S1 + 0.005) gap = true;
                if (gap) continue;
                float ground = IslandBuilder.TopY(lay, path, s, u, out _, out _);
                float d = ground - w.y;
                if (d > deepest) { deepest = d; at = new Vector3((float)s, u, w.y); }
            }
            // 道具：身体点在道具里面（上方有顶面、下方有底面，且离顶面超过容差）
            obs.Clear();
            foreach (var v in level.Gates)
            {
                if (v == null || v.G == null || System.Math.Abs((v.G.S0 + v.G.S1) * 0.5 - sim.Hog.S) > 0.4) continue;
                foreach (var t in v.Obstacles()) if (t && t.gameObject.activeInHierarchy) foreach (var c in HogMotion.CollidersOf(t, cache)) if (c && c.gameObject.activeInHierarchy) obs.Add((c, v.G.Type + "/" + t.name));
            }
            var jar = level.transform.Find("Jar");
            if (jar && jar.gameObject.activeInHierarchy) foreach (var c in HogMotion.CollidersOf(jar, cache)) obs.Add((c, "Jar"));
            float propDeep = 0; string propName = "";
            if (obs.Count > 0)
            {
                Physics.SyncTransforms();
                foreach (var lp0 in pts)
                {
                    var lp = Vector3.Lerp(lp0, ballC + (lp0 - ballC).normalized * Mathf.Min((lp0 - ballC).magnitude, 0.026f), curl);
                    var w = hog.TransformPoint(lp);
                    foreach (var (c, nm) in obs)
                    {
                        var b = c.bounds; if (!b.Contains(w)) continue;
                        if (!c.Raycast(new Ray(w + Vector3.up * 0.5f, Vector3.down), out var top, 0.5f)) continue;
                        if (!c.Raycast(new Ray(w - Vector3.up * 0.5f, Vector3.up), out var bot, 0.5f)) continue;
                        if (bot.point.y < w.y && top.point.y > w.y) { float d = Mathf.Min(top.point.y - w.y, w.y - bot.point.y); if (d > propDeep) { propDeep = d; propName = nm; } }
                    }
                }
            }
            if (propDeep > tolerance)
            {
                var gate = sim.GateAt(sim.Hog.Next);
                string where = $"{propName}  {sim.Hog.Mode} {(gate != null ? gate.Type.ToString() : "-")} {sim.Hog.Method} prog={sim.Hog.Prog:F2}";
                if (!worstProp.TryGetValue(sim.Level.Id, out var old) || propDeep > old.depth) worstProp[sim.Level.Id] = (propDeep, where);
            }
            // 悬空：走路 / 过谜题时脚下离支撑面太远（跳、飞、缩团时不算）
            // 踏空检测：走 / 站 / 过机关（不算飞、跳、被托举、缩团）时，前后脚下都要有看得见的东西
            if ((sim.Hog.Mode == HogMode.Walk || sim.Hog.Mode == HogMode.Cross || sim.Hog.Mode == HogMode.Wait) && curl < 0.3f)
            {
                var gNow = sim.GateAt(sim.Hog.Next);
                bool ok1 = VisibleBelow(hog.TransformPoint(new Vector3(0, 0.004f, 0.03f)), out var w1), ok2 = VisibleBelow(hog.TransformPoint(new Vector3(0, 0.004f, -0.03f)), out var w2);
                if (!ok1 && !ok2)
                {
                    string key = sim.Level.Id + " " + (gNow != null ? gNow.Type + "#" + gNow.Gi : "-") + " " + sim.Hog.Mode + " " + sim.Hog.Method;
                    unseen.TryGetValue(key, out var u0);
                    unseen[key] = (u0.frames + 1, $"s={sim.Hog.S:F3} prog={sim.Hog.Prog:F2} 季节={sim.Season}");
                }
            }
            bool airborne = sim.Hog.Mode == HogMode.Hop || sim.Hog.Mode == HogMode.Lift || curl > 0.3f || (sim.Hog.Mode == HogMode.Cross && ((sim.GateAt(sim.Hog.Next)?.Type == GateType.River && sim.Hog.Method == "stones") || sim.GateAt(sim.Hog.Next)?.Type == GateType.Lily));
            if (!airborne && (sim.Hog.Mode == HogMode.Walk || sim.Hog.Mode == HogMode.Cross))
            {
                // 前脚 / 后脚各自到最近接触面的距离（岛面按 s-y 平面里到地面曲线的最近距离，能正确处理爬竖直崖壁；道具沿身体“下方”打射线）
                float FootGap(Vector3 localFoot)
                {
                    var wf = hog.TransformPoint(localFoot);
                    var lf = level.transform.InverseTransformPoint(wf);
                    float th3 = Mathf.Atan2(lf.x, lf.z); double sf = (th3 - path.Theta0) * path.R;
                    float best = 9;
                    for (int q = -30; q <= 30; q++)
                    {
                        double x = sf + q * 0.002;
                        float gy = -9; foreach (var u in new[] { -0.03f, -0.015f, 0f, 0.015f, 0.03f }) gy = Mathf.Max(gy, IslandBuilder.TopY(lay, path, x, u, out _, out _));
                        float dx = (float)(x - sf), dy = gy - lf.y;
                        best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dy * dy));
                    }
                    // 走冰：冰面就是接触面（冰不在道具碰撞体里）
                    var gIce = sim.GateAt(sim.Hog.Next);
                    if (sim.Hog.Mode == HogMode.Cross && gIce != null && gIce.Type == GateType.River && sim.Hog.Method == "ice" && sf > gIce.S0 && sf < gIce.S1)
                        foreach (var v in level.Gates) if (v is RiverView rv && v.G.Gi == gIce.Gi) best = Mathf.Min(best, Mathf.Abs(lf.y - rv.CrossY("ice")));
                    // 河狸坝放干后：河床上那层湿泥面就是接触面
                    if (sim.Hog.Mode == HogMode.Cross && gIce != null && gIce.Type == GateType.Dam && sf > gIce.S0 && sf < gIce.S1)
                        foreach (var v in level.Gates) if (v is DamView dv && v.G.Gi == gIce.Gi) best = Mathf.Min(best, Mathf.Abs(lf.y - dv.MudY));
                    var ray = new Ray(wf + hog.up * 0.02f, -hog.up);
                    foreach (var (c, _) in obs) if (c.Raycast(ray, out var hit, 0.3f)) best = Mathf.Min(best, Mathf.Max(0, hit.distance - 0.02f));
                    return best;
                }
                var fp = level.transform.InverseTransformPoint(hog.position);
                float th2 = Mathf.Atan2(fp.x, fp.z); double s2 = (th2 - path.Theta0) * path.R;
                bool gapHere = false; foreach (var g in lay.Gates) if (IslandBuilder.IsGap(g.Type) && s2 > g.S0 && s2 < g.S1) gapHere = true;
                float gap = Mathf.Min(FootGap(new Vector3(0, 0, 0.035f)), FootGap(new Vector3(0, 0, -0.035f)));
                if (!gapHere && gap > 0.008f)
                {
                    var gate = sim.GateAt(sim.Hog.Next);
                    string where = $"{sim.Hog.Mode} {(gate != null ? gate.Type.ToString() : "-")} {sim.Hog.Method} prog={sim.Hog.Prog:F2} s={s2:F3}";
                    if (!worstFloat.TryGetValue(sim.Level.Id, out var old) || gap > old.gap) worstFloat[sim.Level.Id] = (gap, where);
                    if (breakOnFloat > 0 && gap > breakOnFloat) { breakOnFloat = 0; lastBreak = where; Debug.Log("[巡检] 悬空定格 " + sim.Level.Id + " " + gap * 1000 + "mm " + where); Debug.Break(); }
                }
            }
            if (deepest > tolerance)
            {
                var gate = sim.GateAt(sim.Hog.Next);
                string key = sim.Level.Id;
                string where = $"{sim.Hog.Mode} {(gate != null ? gate.Type.ToString() : "-")} {sim.Hog.Method} prog={sim.Hog.Prog:F2} s={at.x:F3} u={at.y:F3}";
                if (!worst.TryGetValue(key, out var old) || deepest > old.depth) worst[key] = (deepest, where);
            }
        }

        void OnDestroy() => Write();
        void OnApplicationQuit() => Write();

        public void Write()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"巡检帧数 {frames}，容差 {tolerance * 1000:F0} 毫米");
            sb.AppendLine("── 岛面 ──");
            if (worst.Count == 0) sb.AppendLine("没有穿模");
            foreach (var kv in worst) sb.AppendLine($"{kv.Key}  最深 {kv.Value.depth * 1000:F1} 毫米  {kv.Value.where}");
            sb.AppendLine("── 道具 ──");
            if (worstProp.Count == 0) sb.AppendLine("没有穿进道具");
            foreach (var kv in worstProp) sb.AppendLine($"{kv.Key}  最深 {kv.Value.depth * 1000:F1} 毫米  {kv.Value.where}");
            sb.AppendLine("── 等待间距（停下等机关时离道具最近，从小到大）──");
            var gl = new List<KeyValuePair<string, (float gap, string where)>>(waitGap); gl.Sort((a, b) => a.Value.gap.CompareTo(b.Value.gap));
            foreach (var kv in gl) sb.AppendLine($"{kv.Key}  {kv.Value.gap * 100:F1} 厘米  {kv.Value.where}");
            sb.AppendLine("── 踏空（前后脚下 4 厘米内都没有看得见的东西，按帧数）──");
            if (unseen.Count == 0) sb.AppendLine("没有踏空");
            var ul = new List<KeyValuePair<string, (float frames, string where)>>(unseen); ul.Sort((a, b) => b.Value.frames.CompareTo(a.Value.frames));
            foreach (var kv in ul) sb.AppendLine($"{kv.Key}  {kv.Value.frames} 帧  {kv.Value.where}");
            sb.AppendLine("── 悬空（>8 毫米）──");
            if (worstFloat.Count == 0) sb.AppendLine("没有悬空");
            foreach (var kv in worstFloat) sb.AppendLine($"{kv.Key}  离地 {kv.Value.gap * 1000:F1} 毫米  {kv.Value.where}");
            File.WriteAllText(outFile, sb.ToString());
        }
    }
}
