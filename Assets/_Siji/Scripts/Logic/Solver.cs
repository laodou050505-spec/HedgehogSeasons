// 关卡求解器：在“决策点”上枚举换季 / 手部操作，用 0-1 BFS 求最少换季次数。
// 一比一移植自原型 hedgehog-seasons/src/logic/solver.js。
// 决策点 = 刺猬停下（等待 / 站在花上 / 到家），或者刚走过一个谜题点（玩家可以趁它还在路上就出手）。
// 换季计 1 步，手部操作和“继续等”不计步。
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Siji.Logic
{
    public static class Solver
    {
        const double DT = 1.0 / 30;

        public class Step
        {
            public Season? Season;
            public int ActGi = -1;
            public string ActKind;
            public bool Wait;
            public int After = -1;   // 刚走过第几个谜题点时就出手（-1 = 刺猬停下时）
            public override string ToString() => Wait ? "wait" : Season.HasValue ? (After >= 0 ? "路上→" : "") + Season.Value : $"{ActKind}#{ActGi}";
        }

        public class Result { public int Turns; public List<Step> Plan; public int Nodes; }

        public static bool Stable(Sim sim)
        {
            var h = sim.Hog;
            bool busy = h.Curl > 0 || h.Paused || sim.Gs.Any(g => g.AppleT.Count > 0 || g.LogT > 0 || g.BallT > 0 || g.DigT > 0);
            return !busy && (h.Mode == HogMode.Wait || h.Mode == HogMode.Ride || h.Mode == HogMode.Home);
        }

        /// <summary>模拟到下一个决策点。返回 won / passed / stable / timeout。</summary>
        public static string Advance(Sim sim, double maxT = 90)
        {
            int startNext = sim.Hog.Next;
            double still = 0;
            for (double t = 0; t < maxT; t += DT)
            {
                sim.Update(DT);
                if (sim.Won) return "won";
                if (sim.Hog.Next > startNext && sim.Hog.Mode == HogMode.Walk) return "passed";
                if (Stable(sim)) { still += DT; if (still > 0.4) return "stable"; } else still = 0;
            }
            return "timeout";
        }

        static string Key(Sim sim)
        {
            var h = sim.Hog;
            var sb = new StringBuilder();
            sb.Append(sim.Season).Append('|').Append(h.Next).Append('|').Append(h.Mode).Append('|').Append((int)System.Math.Round(h.S * 1000)).Append('|');
            foreach (var g in sim.Gs)
            {
                sb.Append(g.Apples).Append(g.Ripe ? 1 : 0).Append(g.BerryOn ? 1 : 0).Append(g.BerryTaken ? 1 : 0).Append(g.Log ? 1 : 0)
                  .Append(g.Open ? 1 : 0).Append(g.Tall ? 1 : 0).Append(g.FanT > 0 ? 1 : 0).Append(g.Leaves).Append(g.Ball ? 1 : 0)
                  .Append(g.Grown ? 1 : 0).Append(g.Struck ? 1 : 0).Append(g.Dam ? 1 : 0).Append(g.Mush ? 1 : 0).Append(g.Bounce ? 1 : 0).Append(g.Tunnel ? 1 : 0).Append('.');
            }
            sb.Append('|').Append(sim.Jar.HasValue ? $"{sim.Jar.Value.Gi}{sim.Jar.Value.Season}" : "-");
            sb.Append('|').Append(string.Join(",", sim.Got.OrderBy(x => x)));
            return sb.ToString();
        }

        /// <summary>当前决策点上有意义的手部操作。</summary>
        static IEnumerable<(int gi, string kind)> HandActions(Sim sim)
        {
            var h = sim.Hog;
            for (int i = 0; i < sim.Lay.Gates.Count; i++)
            {
                var g = sim.Lay.Gates[i]; var st = sim.Gs[i]; var sa = sim.SeasonAt(i);
                if (g.Type == GateType.Apples && ((sa == Season.Autumn && st.Ripe) || (sa == Season.Summer && st.BerryOn))) yield return (i, "shake");
                if (g.Type == GateType.River && g.Log && !st.Log && st.LogT == 0 && (sa == Season.Summer || sa == Season.Autumn)) yield return (i, "push");
                if (g.Type == GateType.Bridge && sa != Season.Autumn && st.FanT == 0 && h.Next == i && h.Mode == HogMode.Wait) yield return (i, "fan");
                if (g.Type == GateType.Flower && sa == Season.Spring && !st.Open) yield return (i, "pull");
                if (g.Type == GateType.Pit && sa == Season.Winter && !st.Ball && st.BallT == 0) yield return (i, "roll");
                if (g.Type == GateType.Mush && h.Next == i && h.Mode == HogMode.Ride && st.Mush && !st.Bounce) yield return (i, "press");
                if (g.Type == GateType.Dande && h.Next == i && h.Mode == HogMode.Wait && sa == Season.Spring) yield return (i, "wave");
                if (g.Type == GateType.Turtle && h.Next == i && h.Mode == HogMode.Wait && (sa == Season.Spring || sa == Season.Summer)) yield return (i, "tap");
                if (g.Type == GateType.Swing && h.Next == i && h.Mode == HogMode.Wait && sa == Season.Summer) yield return (i, "tap");
                if (g.Type == GateType.Mole && !st.Tunnel && st.DigT == 0 && sa != Season.Winter) yield return (i, "tap");
                // 玻璃罩：只扣在刺猬还没走过的谜题点上
                if (sim.Level.Jars > 0 && i >= h.Next) yield return (i, "jar");
            }
        }

        class Node { public Sim Sim; public List<Step> Plan; public string Status; }

        public static Result Solve(LevelDef level, bool needBerries = false, int maxTurns = 12, int maxNodes = 60000)
        {
            var start = new Sim(level);
            int total = start.Lay.Berries.Count;
            Advance(start);
            bool Goal(Sim s) => s.Won && (!needBerries || s.Got.Count == total);
            var dq = new LinkedList<Node>();
            dq.AddLast(new Node { Sim = start, Plan = new List<Step>(), Status = "stable" });
            var best = new Dictionary<string, int> { [Key(start)] = 0 };
            int nodes = 0;
            while (dq.Count > 0 && nodes < maxNodes)
            {
                var n = dq.First.Value; dq.RemoveFirst();
                nodes++;
                if (Goal(n.Sim)) return new Result { Turns = n.Sim.Turns, Plan = n.Plan, Nodes = nodes };
                if (n.Sim.Won) continue;
                int after = n.Status == "passed" ? n.Sim.Hog.Next - 1 : -1;
                void Push(Sim sim, Step step, string status, int cost)
                {
                    var k = Key(sim);
                    int t = sim.Turns;
                    if (t > maxTurns) return;
                    if (best.TryGetValue(k, out var bt) && bt <= t) return;
                    best[k] = t;
                    var node = new Node { Sim = sim, Plan = new List<Step>(n.Plan) { step }, Status = status };
                    if (cost == 0) dq.AddFirst(node); else dq.AddLast(node);
                }
                // 不计步：继续走 / 手部操作
                if (n.Status == "passed") { var c = n.Sim.Clone(); var st = Advance(c); Push(c, new Step { Wait = true }, st, 0); }
                foreach (var (gi, kind) in HandActions(n.Sim).ToList())
                {
                    var c = n.Sim.Clone();
                    c.Act(gi, kind);
                    var st = Advance(c);
                    Push(c, new Step { ActGi = gi, ActKind = kind, After = after }, st, 0);
                }
                // 计步：换季——一次只能换到相邻的季节（下一季 / 上一季），跳两季要换两次（中间那一季真的会经过）
                foreach (var se in new[] { (Season)(((int)n.Sim.Season + 1) % 4), (Season)(((int)n.Sim.Season + 3) % 4) })
                {
                    if (se == n.Sim.Season) continue;
                    var c = n.Sim.Clone();
                    c.SetSeason(se);
                    var st = Advance(c);
                    Push(c, new Step { Season = se, After = after }, st, 1);
                }
            }
            return null;
        }

        /// <summary>按计划回放（测试用）。</summary>
        public static Sim Replay(LevelDef level, List<Step> plan)
        {
            var sim = new Sim(level);
            Advance(sim);
            foreach (var p in plan)
            {
                if (p.Season.HasValue) sim.SetSeason(p.Season.Value);
                if (p.ActKind != null) sim.Act(p.ActGi, p.ActKind);
                Advance(sim);
            }
            for (int i = 0; i < 20 && !sim.Won; i++) Advance(sim);
            return sim;
        }
    }
}
