// 规则测试：移植自原型 hedgehog-seasons/test/sim.test.js（43 项）。
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Siji.Logic;

namespace Siji.Tests
{
    public class LogicTests
    {
        static LevelDef Lv(string id) => Levels.ById(id);

        // 一直模拟到刺猬停下（等待 / 站在花上 / 到家）
        static Sim Settle(Sim sim) { while (true) { var r = Solver.Advance(sim); if (r != "passed") return sim; } }

        static Sim Run(Sim sim, params object[] steps)
        {
            Settle(sim);
            foreach (var s in steps)
            {
                if (s is Season se) sim.SetSeason(se);
                else if (s is System.ValueTuple<int, string> t) sim.Act(t.Item1, t.Item2);
                Settle(sim);
            }
            return sim;
        }

        static (int, string) A(int gi, string kind) => (gi, kind);

        [Test]
        public void 布局_总长顺序与浆果稀缺()
        {
            foreach (var l in Levels.All)
            {
                var lay = Levels.Layout(l);
                Assert.That(System.Math.Abs(lay.L - (l.TotalLen > 0 ? l.TotalLen : 4.3)), Is.LessThan(1e-6), l.Id);
                for (int i = 1; i < lay.Gates.Count; i++) Assert.That(lay.Gates[i].S0, Is.GreaterThan(lay.Gates[i - 1].S1), l.Id);
                Assert.That(lay.Berries.Count, Is.LessThanOrEqualTo(2), $"{l.Id} 浆果太多了（浆果是换提示用的稀缺品）");
            }
        }

        [Test]
        public void 浆果总数适中()
        {
            int total = Levels.All.Sum(l => Levels.Layout(l).Berries.Count);
            Assert.That(total, Is.InRange(8, Levels.All.Length), $"浆果一共 {total} 颗");
        }

        [Test]
        public void 开局季节不能是第一道谜题点的解法季节()
        {
            foreach (var l in Levels.All)
            {
                var g0 = Levels.Layout(l).Gates[0];
                Assert.That(Levels.SolveSeasons(g0), Has.No.Member(l.Start), $"{l.Id} 开局 {l.Start} 就能过第一道");
            }
        }

        [Test]
        public void 每关过法都不一样()
        {
            string Sig(LevelDef l) => string.Join(",", Levels.Layout(l).Gates.Select(g => $"{g.Type}{g.N}{(g.Tall ? "T" : "")}{(g.Stones ? "S" : "")}{(g.Log ? "L" : "")}{(g.Sapling ? "P" : "")}").OrderBy(x => x));
            var seen = new Dictionary<string, string>();
            foreach (var l in Levels.All)
            {
                var k = Sig(l);
                Assert.That(seen.ContainsKey(k), Is.False, $"{l.Id} 和 {(seen.ContainsKey(k) ? seen[k] : "")} 机关一模一样");
                seen[k] = l.Id;
            }
        }

        [Test]
        public void 坎高和需要的东西一致()
        {
            var ap = Levels.Layout(Lv("2-5")).Gates.First(g => g.Type == GateType.Apples);
            Assert.That(ap.H, Is.EqualTo(2 * Levels.PileH).Within(1e-9));
            Assert.That(ap.At - ap.S0, Is.GreaterThanOrEqualTo(2 * 0.06));
            Assert.That(Levels.Layout(Lv("1-4")).Gates.First(g => g.Type == GateType.Vine && g.Tall).H, Is.EqualTo(Levels.VineTall));
            Assert.That(Levels.Layout(Lv("1-1")).Gates.First(g => g.Type == GateType.Vine).H, Is.EqualTo(Levels.VineShort));
            Assert.That(Levels.Layout(Lv("2-4")).Gates.First(g => g.Type == GateType.Flower).H, Is.EqualTo(Levels.FlowerH));
        }

        static IEnumerable<string> LevelIds() => Levels.All.Select(l => l.Id);

        [TestCaseSource(nameof(LevelIds))]
        public void 求解器最少换季等于目标步数且回放三星(string id)
        {
            var l = Lv(id);
            var r = Solver.Solve(l);
            Assert.That(r, Is.Not.Null, $"{id} 无解");
            Assert.That(r.Turns, Is.EqualTo(l.Par), $"{id} 最少 {r.Turns} 步：{string.Join(" ", r.Plan.Where(p => !p.Wait))}");
            var sim = Solver.Replay(l, r.Plan);
            Assert.That(sim.Won, Is.True, $"{id} 回放没到家");
            Assert.That(sim.GetStars().Count, Is.EqualTo(3));
        }

        [Test]
        public void 不动转盘就过不去()
        {
            var sim = Run(new Sim(Lv("1-1")));
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Wait));
            Assert.That(sim.Hog.Next, Is.EqualTo(0));
        }

        [Test]
        public void 踏脚石上切到夏天会跳回岸边()
        {
            var sim = new Sim(Lv("1-1"));
            Settle(sim);
            sim.SetSeason(Season.Autumn);
            for (int i = 0; i < 200 && sim.Hog.Mode != HogMode.Cross; i++) sim.Update(1.0 / 30);
            for (int i = 0; i < 15; i++) sim.Update(1.0 / 30);
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Cross));
            sim.SetSeason(Season.Summer);
            Settle(sim);
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Wait));
            Assert.That(sim.Hog.Next, Is.EqualTo(0));
        }

        [Test]
        public void 红果_一个秋天只结一次_春天烂_堆满滚走()
        {
            var sim = Run(new Sim(Lv("2-5")), Season.Autumn, A(0, "shake"), A(0, "shake"));
            Assert.That(sim.Gs[0].Apples, Is.EqualTo(1));
            Run(sim, Season.Spring);
            Assert.That(sim.Gs[0].Apples, Is.EqualTo(0));
            var s2 = Run(new Sim(Lv("1-3")), Season.Autumn, A(1, "shake"), Season.Winter, Season.Autumn, A(1, "shake"));
            Assert.That(s2.Gs[1].Apples, Is.EqualTo(1), "一堆高的坎最多堆一堆");
        }

        [Test]
        public void 高坎只有夏天能爬()
        {
            var sim = new Sim(Lv("1-4"));
            int vi = sim.Lay.Gates.FindIndex(g => g.Type == GateType.Vine && g.Tall);
            sim.Season = Season.Spring;
            Assert.That(sim.Passable(vi), Is.Null);
            sim.Season = Season.Summer;
            Assert.That(sim.Passable(vi), Is.EqualTo("summer"));
        }

        [Test]
        public void 蜂巢夏天过不去()
        {
            var sim = Run(new Sim(Lv("1-4")));
            Assert.That(sim.Hog.Next, Is.EqualTo(0));
            Run(sim, Season.Autumn);
            Assert.That(sim.Hog.Next, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void 吊桥_不扇风在桥头等_扇风就过()
        {
            var sim = Run(new Sim(Lv("2-1")), Season.Winter);
            Assert.That(sim.Hog.Next, Is.EqualTo(0));
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Wait));
            Run(sim, A(0, "fan"));
            Assert.That(sim.Hog.Next, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void 花朵_站在花上切秋天跳回_没拉花苞夏天不长()
        {
            var sim = Run(new Sim(Lv("2-4")), Season.Spring, A(0, "pull"));
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Ride));
            Run(sim, Season.Autumn);
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Wait));
            var s2 = Run(new Sim(Lv("2-4")), Season.Summer);
            Assert.That(s2.Gs[0].Tall, Is.False);
        }

        [Test]
        public void 木头_冬天推不动_春汛冲走()
        {
            var sim = Run(new Sim(Lv("1-3")), Season.Winter, A(0, "push"));
            Assert.That(sim.Gs[0].Log, Is.False);
            var s2 = Run(new Sim(Lv("1-3")), Season.Summer, A(0, "push"));
            Assert.That(s2.Gs[0].Log, Is.True);
            s2.SetSeason(Season.Spring);
            Assert.That(s2.Gs[0].Log, Is.False);
        }

        [Test]
        public void 落叶软垫_春天才烂_冬雪也行()
        {
            var sim = Run(new Sim(Lv("1-2")), Season.Autumn);
            Assert.That(sim.Gs[0].Leaves, Is.EqualTo(1));
            Assert.That(sim.Hog.Next, Is.GreaterThanOrEqualTo(1));
            var s3 = new Sim(Lv("1-2"));
            s3.SetSeason(Season.Autumn); s3.SetSeason(Season.Summer);
            Assert.That(s3.Gs[0].Leaves, Is.EqualTo(1));
            s3.SetSeason(Season.Winter);
            Assert.That(s3.Gs[0].Leaves, Is.EqualTo(1));
            s3.SetSeason(Season.Spring);
            Assert.That(s3.Gs[0].Leaves, Is.EqualTo(0));
            var s2 = Run(new Sim(Lv("1-2")), Season.Winter);
            Assert.That(s2.Hog.Next, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void 雪球_冬天推得动_秋天还在_春夏化()
        {
            var sim = Run(new Sim(Lv("2-2")), A(0, "roll"));
            Assert.That(sim.Gs[0].Ball, Is.False);
            Run(sim, Season.Winter, A(0, "roll"));
            Assert.That(sim.Gs[0].Ball, Is.True);
            var s2 = new Sim(Lv("2-2"));
            s2.Season = Season.Winter; s2.Act(0, "roll"); for (int i = 0; i < 60; i++) s2.Update(1.0 / 30);
            s2.SetSeason(Season.Autumn); Assert.That(s2.Gs[0].Ball, Is.True);
            s2.SetSeason(Season.Summer); Assert.That(s2.Gs[0].Ball, Is.False);
        }

        [Test]
        public void 雷劈树_永久的桥_树苗先过春天()
        {
            var sim = Run(new Sim(Lv("2-3")), Season.Summer);
            Assert.That(sim.Gs[0].Struck, Is.True);
            Run(sim, Season.Winter);
            Assert.That(sim.Gs[0].Struck, Is.True);
            var s2 = Run(new Sim(Lv("3-3")), Season.Summer);
            Assert.That(s2.Gs[0].Struck, Is.False);
            Run(s2, Season.Spring, Season.Summer);
            Assert.That(s2.Gs[0].Struck, Is.True);
        }

        [Test]
        public void 河狸坝_一坝两面()
        {
            var sim = Run(new Sim(Lv("3-1")), Season.Winter);
            Assert.That(sim.Hog.Next, Is.EqualTo(0), "急流冬天也冻不住");
            Run(sim, Season.Autumn);
            Assert.That(sim.Gs[0].Dam, Is.True);
            Assert.That(sim.Hog.Next, Is.EqualTo(1), "过了坝，卡在被淹的草地前");
            Run(sim, Season.Winter);
            Assert.That(sim.Hog.Next, Is.GreaterThanOrEqualTo(2));
            Run(sim, Season.Spring);
            Assert.That(sim.Gs[0].Dam, Is.False);
        }

        [Test]
        public void 大雁_先上栖木再迎秋()
        {
            var sim = Run(new Sim(Lv("3-2")), Season.Winter);
            Assert.That(sim.Hog.Next, Is.EqualTo(1));
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Wait));
            Run(sim, Season.Autumn);
            Assert.That(sim.Hog.Next, Is.GreaterThanOrEqualTo(2));
            var s2 = Run(new Sim(Lv("3-2")), Season.Autumn);
            Assert.That(s2.Hog.Next, Is.EqualTo(1));
            Assert.That(s2.Hog.Mode, Is.EqualTo(HogMode.Wait));
        }

        [Test]
        public void 大雁_错过时有事件()
        {
            var sim = new Sim(Lv("3-2"));
            sim.SetSeason(Season.Autumn);
            Assert.That(sim.Drain().Any(e => e.Type == "geeseMissed"), Is.True);
        }

        [Test]
        public void 冰瀑_只有冬天能爬_爬到一半天暖跳回()
        {
            var sim = Run(new Sim(Lv("4-1")));
            Assert.That(sim.Hog.Next, Is.EqualTo(0));
            sim.SetSeason(Season.Winter);
            for (int i = 0; i < 400 && sim.Hog.Mode != HogMode.Cross; i++) sim.Update(1.0 / 30);
            for (int i = 0; i < 10; i++) sim.Update(1.0 / 30);
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Cross));
            sim.SetSeason(Season.Spring);
            Settle(sim);
            Assert.That(sim.Hog.Next, Is.EqualTo(0));
        }

        [Test]
        public void 蘑菇_站上去按才弹_冬天跳回()
        {
            var sim = Run(new Sim(Lv("4-2")), Season.Autumn);
            Assert.That(sim.Hog.Mode, Is.EqualTo(HogMode.Ride));
            Run(sim, A(0, "press"));
            Assert.That(sim.Hog.Next, Is.GreaterThanOrEqualTo(1));
            var s2 = Run(new Sim(Lv("4-2")), Season.Autumn, Season.Winter);
            Assert.That(s2.Hog.Mode, Is.EqualTo(HogMode.Wait));
            Assert.That(s2.Hog.Next, Is.EqualTo(0));
        }

        [Test]
        public void 蒲公英_春天在崖边扇风才飘()
        {
            var sim = Run(new Sim(Lv("4-3")), A(0, "wave"));
            Assert.That(sim.Hog.Next, Is.EqualTo(0));
            Run(sim, Season.Spring, A(0, "wave"));
            Assert.That(sim.Hog.Next, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void 玻璃罩_罩住停在扣罩季节_拿开追上()
        {
            var sim = new Sim(Lv("4-4"));
            int pit = sim.Lay.Gates.FindIndex(g => g.Type == GateType.Pit);
            sim.Act(pit, "jar");
            sim.SetSeason(Season.Summer);
            Assert.That(sim.SeasonAt(pit), Is.EqualTo(Season.Winter));
            sim.Act(pit, "roll");
            for (int i = 0; i < 60; i++) sim.Update(1.0 / 30);
            Assert.That(sim.Gs[pit].Ball, Is.True);
            sim.Act(pit, "jar");
            Assert.That(sim.Gs[pit].Ball, Is.False);
            Assert.That(sim.SeasonAt(pit), Is.EqualTo(Season.Summer));
        }
    }
}
