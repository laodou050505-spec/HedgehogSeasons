// 规则模拟（纯逻辑）：季节、各谜题点状态、刺猬行走。表现层只读这里的状态并消费 Events。
// 一比一移植自原型 hedgehog-seasons/src/logic/sim.js。
//
// 三条基本规则：
//   1. 刺猬沿小路往前走，遇到过不去的谜题点就停下等着（头上冒图标）。
//   2. SetSeason 直接切到目标季节（中间季节不算），每次切换计 1 步。
//   3. Act(gi, kind) 是手部操作：shake / push / fan / pull / roll / press / wave / jar。
// 不惩罚：刺猬脚下变得不安全时，它会跳回谜题点前面等着。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Siji.Logic
{
    public class Tune
    {
        public double WalkSpeed = 0.095;   // 米/秒（0.14 太快，真机反馈放慢）
        public double ClimbTime = 1.5;    // 爬一道坎（过机关时慢一点，让玩家看清）
        public double CurlTime = 0.7;     // 换季时缩成团（短一点：玩家要马上看到刺猬对换季有反应），等这一季慢慢变过来（冰冻上、藤长出来……）再走
        public double HopTime = 0.6;      // 被吓到跳回去
        public double FanTime = 5.0;      // 扇风后吊桥保持放下（刺猬要先停一下、走过缓冲距离再过桥）
        public double AppleFall = 1.6;    // 一堆红果从树冠里一颗颗掉下、弹两下滚到坎前
        public double LogPush = 0.8;      // 推木头到位
        public double BallRoll = 0.9;     // 雪球滚进坑
        public double FlyTime = 5.4;      // 大雁从远处飞来（约 2 秒）、抓起刺猬、驮着飞过深谷
        public double FloatTime = 2.6;    // 抓着蒲公英飘过缺口
        public double FerryTime = 5.0;    // 乌龟游过来、刺猬爬上背、驮过去
        public double SwingTime = 3.0;    // 藤荡过来、刺猬抓住、荡过缺口
        public double DigTime = 1.8;      // 鼹鼠挖通地道
        public double BounceTime = 0.7;   // 蘑菇弹上坎顶
        public double BoardTime = 0.8;    // 走上花朵 / 蘑菇
        public double LiftTime = 1.3;     // 花朵长高托举
        public double CrossSlow = 1.4;    // 横穿类谜题点（河、桥、坑……）比平路慢的倍数
        public double SlowZone = 0.14;    // 离下一个谜题点这么近时开始放慢
        public double NearSpeed = 0.55;   // 放慢到平路速度的这个比例
        public double Buffer = 0.075;     // 被挡住时停在谜题点前这么远（让玩家看清挡路的是什么）
        public double PauseTime = 0.8;    // 点完交互点、机关变好后，刺猬先停下看一眼再走
        public double PauseAfterSeason = 0.3;   // 换季解开的：前面已经缩团等过了，只再停一小下（换季后反应要快）
        public static readonly Tune Default = new Tune();
    }

    public enum HogMode { Walk, Wait, Cross, Board, Ride, Lift, Fly, Hop, Home }

    public class GateState
    {
        public int Apples; public bool Ripe, BerryOn, BerryTaken; public List<double> AppleT = new List<double>();
        public bool Log; public double LogT;
        public double FanT;
        public bool Open, Tall;
        public int Leaves;                 // drop：秋天落叶堆（留到春天才烂）
        public bool Ball; public double BallT; // pit：雪球填坑（天暖就化）
        public bool Grown, Struck;         // tree：树苗长大 / 被雷劈倒成桥
        public bool Dam;                   // dam：河狸坝（秋天筑、春汛冲垮）
        public bool Mush, Bounce;          // mush：秋天的大蘑菇 / 已经按下去弹
        public bool Tunnel; public double DigT;   // mole：地道挖通（永久）/ 正在挖

        public GateState Clone()
        {
            var c = (GateState)MemberwiseClone();
            c.AppleT = new List<double>(AppleT);
            return c;
        }
    }

    public class HogState
    {
        public double S, Prog, Curl, HopFrom, HopTo, LiftK;
        public bool SeasonOpened;   // 最近一次是换季（不是点交互点）让前面的机关变好的
        public HogMode Mode = HogMode.Walk;
        public int Next;
        public string Method;
        public double PauseT; public bool Paused;   // 机关变好后先停一下
        public HogState Clone() => (HogState)MemberwiseClone();
    }

    public struct JarState { public int Gi; public Season Season; }

    public struct SimEvent
    {
        public string Type;    // season / rot / washed / leaves / melt / grow / strike / dam / damBreak / mushUp / mushDown / geese / geeseMissed
                               // jarOn / jarOff / bounce / squish / nope / float / puff / appleDrop / treeBerry / shake / ballRoll / logPush / fan / bloom
                               // berry / hop / fanEnd / appleLand / appleAway / ballIn / logPlaced / win / passed
        public int Gi;
        public Season Season;
        public string Id, Why;
        public int N;
        public override string ToString() => $"{Type}#{Gi}";
    }

    public struct BlockInfo { public int Gi; public GateType Type; public bool Riding; }

    public struct Stars
    {
        public bool Home, UnderPar, AllBerries;
        public int Berries, BerriesTotal, Two, Count;
    }

    public class Sim
    {
        public readonly LevelDef Level;
        public readonly Tune T;
        public readonly LevelLayout Lay;
        public int Par;
        public Season Season;
        public int Turns;
        public double Time;
        public bool Won;
        public HashSet<string> Got = new HashSet<string>();
        public List<GateState> Gs;
        public HogState Hog;
        public JarState? Jar;
        public List<SimEvent> Events = new List<SimEvent>();

        /// <summary>二星的宽限：目标步数的一半，至少 2 步。</summary>
        public static int StarSlack(int par) => Math.Max(2, (int)Math.Ceiling(par / 2.0));

        public Sim(LevelDef level, Tune tune = null)
        {
            Level = level;
            T = tune ?? Tune.Default;
            Lay = Levels.Layout(level);
            Par = level.Par;
            Reset();
        }

        Sim(Sim o)
        {
            Level = o.Level; T = o.T; Lay = o.Lay; Par = o.Par;
            Season = o.Season; Turns = o.Turns; Time = o.Time; Won = o.Won;
            Got = new HashSet<string>(o.Got);
            Gs = o.Gs.Select(g => g.Clone()).ToList();
            Hog = o.Hog.Clone();
            Jar = o.Jar;
        }

        public Sim Clone() => new Sim(this);

        public void Reset()
        {
            Season = Level.Start;
            Turns = 0; Time = 0; Won = false;
            Events.Clear();
            Got.Clear();
            Gs = Lay.Gates.Select(_ => new GateState()).ToList();
            Jar = null;
            Hog = new HogState { S = Lay.StartS };
            Enter(Season, true);
        }

        public Gate GateAt(int i) => i >= 0 && i < Lay.Gates.Count ? Lay.Gates[i] : null;

        void Ev(string type, int gi, Season se = default, string id = null, string why = null, int n = 0) =>
            Events.Add(new SimEvent { Type = type, Gi = gi, Season = se, Id = id, Why = why, N = n });

        // ───────── 季节 ─────────
        public bool SetSeason(Season se)
        {
            if (se == Season || Won) return false;
            Season = se;
            Turns++;
            Enter(se, false);
            // 正在荷叶上一片片跳着过塘：不缩团（缩团会停在两片荷叶之间的半空里等 0.7 秒）
            bool onLily = Hog.Mode == HogMode.Cross && GateAt(Hog.Next) != null && GateAt(Hog.Next).Type == GateType.Lily;
            Hog.Curl = onLily ? 0 : T.CurlTime; Hog.SeasonOpened = true;
            Ev("season", -1, se);
            CheckSafety();
            return true;
        }

        /// <summary>某个谜题点此刻的季节：扣着玻璃罩的地方停在扣罩那一刻的季节。</summary>
        public Season SeasonAt(int i) => Jar.HasValue && Jar.Value.Gi == i ? Jar.Value.Season : Season;

        void Enter(Season se, bool initial)
        {
            for (int i = 0; i < Lay.Gates.Count; i++)
            {
                if (Jar.HasValue && Jar.Value.Gi == i) continue; // 玻璃罩里的季节不变
                EnterGate(i, se, initial);
            }
            // 大雁：秋天一到，正站在栖木上等着的刺猬会被驮过深谷；还没走到栖木就错过了
            if (!initial && se == Season.Autumn)
            {
                for (int i = 0; i < Lay.Gates.Count; i++)
                {
                    if (Lay.Gates[i].Type != GateType.Geese || i < Hog.Next) continue;
                    if (Jar.HasValue && Jar.Value.Gi == i) continue; // 玻璃罩里停着别的季节，秋天没有到来，大雁不会飞过
                    if (i == Hog.Next && Hog.Mode == HogMode.Wait)
                    {
                        Hog.Mode = HogMode.Fly; Hog.Prog = 0; Hog.Curl = 0;
                        Ev("geese", i);
                    }
                    else if (i == Hog.Next) Ev("geeseMissed", i);   // 只提醒刺猬正走向的那道深谷；更远的大雁之后还会再来
                }
            }
        }

        void EnterGate(int i, Season se, bool initial)
        {
            var g = Lay.Gates[i];
            var st = Gs[i];
            switch (g.Type)
            {
                case GateType.Apples:
                    if (se == Season.Spring && (st.Apples > 0 || st.AppleT.Count > 0))
                    {
                        st.Apples = 0; st.AppleT.Clear();
                        if (!initial) Ev("rot", i);
                    }
                    st.Ripe = se == Season.Autumn;
                    st.BerryOn = se == Season.Summer && g.TreeBerry && !st.BerryTaken;
                    break;
                case GateType.River:
                    if (se == Season.Spring && (st.Log || st.LogT > 0))
                    {
                        st.Log = false; st.LogT = 0;
                        if (!initial) Ev("washed", i);
                    }
                    break;
                case GateType.Flower:
                    if (se == Season.Summer && st.Open) st.Tall = true;
                    else { st.Open = false; st.Tall = false; }
                    break;
                case GateType.Drop:
                    if (se == Season.Autumn && st.Leaves == 0) { st.Leaves = 1; if (!initial) Ev("leaves", i); }
                    if (se == Season.Spring && st.Leaves > 0) { st.Leaves = 0; if (!initial) Ev("rot", i); }
                    break;
                case GateType.Pit:
                    if ((se == Season.Spring || se == Season.Summer) && (st.Ball || st.BallT > 0))
                    {
                        st.Ball = false; st.BallT = 0;
                        if (!initial) Ev("melt", i);
                    }
                    break;
                case GateType.Tree:
                    if (!initial)
                    {
                        if (se == Season.Spring && g.Sapling && !st.Grown) { st.Grown = true; Ev("grow", i); }
                        if (se == Season.Summer && !st.Struck && (st.Grown || !g.Sapling)) { st.Struck = true; Ev("strike", i); }
                    }
                    break;
                case GateType.Dam:
                    if (se == Season.Autumn && !st.Dam) { st.Dam = true; if (!initial) Ev("dam", i); }
                    if (se == Season.Spring && st.Dam) { st.Dam = false; if (!initial) Ev("damBreak", i); }
                    break;
                case GateType.Mush:
                    bool was = st.Mush;
                    st.Mush = se == Season.Autumn;
                    st.Bounce = false;
                    if (!initial && was != st.Mush) Ev(st.Mush ? "mushUp" : "mushDown", i);
                    break;
            }
        }

        /// <summary>有没有河狸坝正拦着水（上游草地会被淹）。</summary>
        public bool Flooded()
        {
            for (int i = 0; i < Lay.Gates.Count; i++) if (Lay.Gates[i].Type == GateType.Dam && Gs[i].Dam) return true;
            return false;
        }

        // ───────── 通行判定：返回通过方式或 null ─────────
        public string Passable(int i)
        {
            var g = Lay.Gates[i]; var st = Gs[i]; var se = SeasonAt(i);
            switch (g.Type)
            {
                case GateType.River:
                    if (se == Season.Winter) return "ice";
                    if (st.Log && (se == Season.Summer || se == Season.Autumn)) return "log";
                    if (se == Season.Autumn && g.Stones) return "stones";
                    return null;
                case GateType.Vine:
                    if (g.Tall) return se == Season.Summer ? "summer" : null;
                    return se == Season.Spring ? "spring" : se == Season.Summer ? "summer" : null;
                case GateType.Bees: return se == Season.Summer ? null : "calm";
                case GateType.Apples: return st.Apples >= g.N ? "apples" : null;
                case GateType.Bridge:
                    if (se == Season.Autumn) return "wind";
                    return st.FanT > 0 ? "fan" : null;
                case GateType.Drop:
                    if (se == Season.Winter) return "snow";
                    return st.Leaves > 0 ? "leaves" : null;
                case GateType.Pit: return st.Ball ? "ball" : null;
                case GateType.Tree: return st.Struck ? "log" : null;
                case GateType.Dam: return st.Dam ? "dry" : null; // 急流冬天也不结冰，只能靠河狸坝
                case GateType.Pond:
                    if (!Flooded()) return "meadow";
                    return se == Season.Winter ? "ice" : null;
                case GateType.Icefall: return se == Season.Winter ? "ice" : null;
                case GateType.Mole: return st.Tunnel ? "tunnel" : null;
                case GateType.Lily: return se == Season.Summer ? "lily" : null;
                default: return null;
            }
        }

        /// <summary>刺猬当前卡在哪个谜题点（给表现层冒图标用）。</summary>
        public BlockInfo? Block()
        {
            if (Hog.Mode != HogMode.Wait && Hog.Mode != HogMode.Ride) return null;
            var g = GateAt(Hog.Next);
            if (g == null) return null;
            return new BlockInfo { Gi = Hog.Next, Type = g.Type, Riding = Hog.Mode == HogMode.Ride && g.Type == GateType.Flower };
        }

        // ───────── 手部操作 ─────────
        public string Act(int i, string kind)
        {
            var g = GateAt(i);
            if (g == null || Won) return "none";
            Hog.SeasonOpened = false;   // 是点交互点让机关变好的：变好后停久一点
            var st = Gs[i]; var se = SeasonAt(i); var h = Hog;
            string E(string type, Season s = default, string why = null) { Ev(type, i, s, why: why); return type; }

            // 玻璃罩：扣在某个谜题点上，那里停在当前季节；再点一次拿开；扣到别处会自动挪过去
            if (kind == "jar")
            {
                if (Level.Jars <= 0) return "none";
                if (Jar.HasValue && Jar.Value.Gi == i) { Jar = null; EnterGate(i, Season, false); CheckSafety(); return E("jarOff"); }
                if (Jar.HasValue) { int old = Jar.Value.Gi; Jar = null; EnterGate(old, Season, false); Ev("jarOff", old); }
                Jar = new JarState { Gi = i, Season = Season };
                CheckSafety();
                return E("jarOn", Season);
            }
            if (kind == "press" && g.Type == GateType.Mush)
            {
                if (h.Next == i && h.Mode == HogMode.Ride && st.Mush) { st.Bounce = true; return E("bounce"); }
                return st.Mush ? E("squish") : E("nope", why: "noMush");
            }
            if (kind == "wave" && g.Type == GateType.Dande)
            {
                if (se != Season.Spring) return E("nope", why: "notSpring");
                if (h.Next == i && h.Mode == HogMode.Wait) { h.Mode = HogMode.Fly; h.Prog = 0; h.Curl = 0; return E("float"); }
                return E("puff");
            }
            if (kind == "tap" && (g.Type == GateType.Turtle || g.Type == GateType.Swing))
            {
                bool ok = g.Type == GateType.Turtle ? se == Season.Spring || se == Season.Summer : se == Season.Summer;
                if (!ok) return E("nope", why: g.Type == GateType.Turtle ? "asleep" : "noVine");
                if (h.Next == i && h.Mode == HogMode.Wait) { h.Mode = HogMode.Fly; h.Prog = 0; h.Curl = 0; return E(g.Type == GateType.Turtle ? "ferry" : "swing"); }
                return E(g.Type == GateType.Turtle ? "turtleSwim" : "vineSway");
            }
            if (kind == "tap" && g.Type == GateType.Mole)
            {
                if (st.Tunnel || st.DigT > 0) return "none";
                if (se == Season.Winter) return E("nope", why: "frozen");
                st.DigT = T.DigTime; return E("dig");
            }
            if (kind == "shake" && g.Type == GateType.Apples)
            {
                if (se == Season.Autumn && st.Ripe) { st.Ripe = false; st.AppleT.Add(T.AppleFall); Events.Add(new SimEvent { Type = "appleDrop", Gi = i, N = st.Apples + st.AppleT.Count }); return "appleDrop"; }
                if (se == Season.Summer && st.BerryOn) { st.BerryOn = false; st.BerryTaken = true; Collect($"g{i}"); return E("treeBerry"); }
                return E("shake", se);
            }
            if (kind == "roll" && g.Type == GateType.Pit)
            {
                if (st.Ball || st.BallT > 0) return "none";
                if (se == Season.Winter) { st.BallT = T.BallRoll; return E("ballRoll"); }
                return E("nope", why: "noSnow");
            }
            if (kind == "push" && g.Type == GateType.River && g.Log)
            {
                if (st.Log || st.LogT > 0) return "none";
                if (se == Season.Summer || se == Season.Autumn) { st.LogT = T.LogPush; return E("logPush"); }
                return E("nope", why: se == Season.Winter ? "riverIce" : "flood");
            }
            if (kind == "fan" && g.Type == GateType.Bridge)
            {
                if (se == Season.Autumn) return "none";
                bool was = st.FanT > 0;
                st.FanT = T.FanTime;
                return was ? "fanHold" : E("fan");
            }
            if (kind == "pull" && g.Type == GateType.Flower)
            {
                if (se == Season.Spring && !st.Open) { st.Open = true; return E("bloom"); }
                return se == Season.Spring ? "none" : E("nope", why: "budClosed");   // 花苞：和蒲公英分开说（以前共用 notSpring，点花苞弹出“蒲公英要春天才有绒球”）
            }
            return "none";
        }

        void Collect(string id)
        {
            if (!Got.Add(id)) return;
            Events.Add(new SimEvent { Type = "berry", Gi = -1, Id = id });
        }

        // ───────── 安全检查：脚下变了就跳回去 ─────────
        void CheckSafety()
        {
            var h = Hog;
            if (h.Mode == HogMode.Cross)
            {
                var g = Lay.Gates[h.Next];
                if (g.Type == GateType.Flower || g.Type == GateType.Mush) return; // 从花上 / 蘑菇上下来的最后一段已经在坎顶
                if (g.Type == GateType.Bridge) return;   // 已经踏上吊桥就走完，桥在这期间保持放下（不会在脚下翻起来）
                if (g.Type == GateType.Lily && h.S > g.S0 + 0.01) return;   // 已经跳上荷叶：跳完这一趟，荷叶等它上岸再枯
                // 河：脚下正踩着的东西（冰 / 踏脚石 / 木头）不再成立——冰在化、石头被冰盖住、木头那一季用不了——先跳回岸边，再按新方式重新进河
                //   （只看当前方式还成不成立：秋天踩着石头过河时木头刚架好，不用跳回去）
                if (Passable(h.Next) == null || (g.Type == GateType.River && !RiverMethodOk(h.Next, h.Method))) StartHop(g);
            }
            else if (h.Mode == HogMode.Board || h.Mode == HogMode.Ride || h.Mode == HogMode.Lift)
            {
                var g = Lay.Gates[h.Next]; var st = Gs[h.Next]; var se = SeasonAt(h.Next);
                if (h.Mode == HogMode.Lift && g.Type == GateType.Mush) return;   // 已经被蘑菇弹在半空：照常落到坎顶，不在空中被拽回去
                bool ok = g.Type == GateType.Mush ? se == Season.Autumn && st.Mush : (se == Season.Spring && st.Open) || (se == Season.Summer && st.Tall);
                if (!ok) StartHop(g);
            }
        }

        /// <summary>过河时正在用的通行方式此刻还成不成立。</summary>
        bool RiverMethodOk(int i, string m)
        {
            var g = Lay.Gates[i]; var st = Gs[i]; var se = SeasonAt(i);
            return m == "ice" ? se == Season.Winter
                : m == "stones" ? se == Season.Autumn && g.Stones
                : m == "log" ? st.Log && (se == Season.Summer || se == Season.Autumn)
                : true;
        }

        void StartHop(Gate g)
        {
            var h = Hog;
            h.Mode = HogMode.Hop;
            h.Prog = 0;
            h.HopFrom = h.S;
            h.HopTo = g.S0 - Math.Max(0.015, BufferFor(g));   // 吓得跳回缓冲距离外
            Ev("hop", g.Gi);
        }

        // ───────── 每帧 ─────────
        public void Update(double dt)
        {
            if (Won) return;
            Time += dt;
            for (int i = 0; i < Gs.Count; i++)
            {
                var st = Gs[i];
                if (st.FanT > 0 && !(Hog.Mode == HogMode.Cross && Hog.Next == i))   // 刺猬正在这座吊桥上：扇风计时先停，过完桥再接着算
                {
                    st.FanT = Math.Max(0, st.FanT - dt);
                    if (st.FanT == 0) Ev("fanEnd", i);
                }
                if (st.AppleT.Count > 0)
                {
                    for (int k = 0; k < st.AppleT.Count; k++) st.AppleT[k] -= dt;
                    while (st.AppleT.Count > 0 && st.AppleT[0] <= 0)
                    {
                        st.AppleT.RemoveAt(0);
                        if (st.Apples < Lay.Gates[i].N) { st.Apples++; Events.Add(new SimEvent { Type = "appleLand", Gi = i, N = st.Apples }); }
                        else Ev("appleAway", i);
                    }
                }
                if (st.BallT > 0)
                {
                    st.BallT = Math.Max(0, st.BallT - dt);
                    if (st.BallT == 0) { st.Ball = true; Ev("ballIn", i); }
                }
                if (st.DigT > 0)
                {
                    st.DigT = Math.Max(0, st.DigT - dt);
                    if (st.DigT == 0) { st.Tunnel = true; Ev("tunnel", i); }
                }
                if (st.LogT > 0)
                {
                    st.LogT = Math.Max(0, st.LogT - dt);
                    if (st.LogT == 0) { st.Log = true; Ev("logPlaced", i); }
                }
            }
            CheckSafety();

            var h = Hog;
            if (h.Curl > 0) { h.Curl = Math.Max(0, h.Curl - dt); if (h.Mode != HogMode.Hop && h.Mode != HogMode.Fly) return; }
            switch (h.Mode)
            {
                case HogMode.Walk:
                    {
                        var g = GateAt(h.Next);
                        bool enter = g == null || CanEnter(h.Next);
                        // 能进就走到谜题点口；进不去就停在它前面一段（让玩家看清挡路的是什么）
                        double target = g == null ? Lay.HomeS : enter ? g.S0 : Math.Max(h.S, g.S0 - BufferFor(g));
                        double near = g != null ? g.S0 - h.S : Lay.HomeS - h.S;
                        double v = T.WalkSpeed * (near < T.SlowZone ? T.NearSpeed + (1 - T.NearSpeed) * Math.Max(0, near) / T.SlowZone * 0.5 : 1);
                        double ns = Math.Min(target, h.S + v * dt);
                        foreach (var b in Lay.Berries) if (b.Kind == "path" && b.S > h.S - 1e-6 && b.S <= ns) Collect(b.Id);
                        h.S = ns;
                        if (ns >= target - 1e-6)
                        {
                            if (g == null) { h.Mode = HogMode.Home; Won = true; Ev("win", -1); }
                            else if (enter) TryEnter();
                            else { h.Mode = HogMode.Wait; h.Paused = false; }
                        }
                        break;
                    }
                case HogMode.Wait:
                    {
                        var g = GateAt(h.Next);
                        if (g != null && CanEnter(h.Next))
                        {
                            // 机关刚变好：先停一下（看一眼），再走过去
                            if (!h.Paused) { h.Paused = true; h.PauseT = h.SeasonOpened ? T.PauseAfterSeason : T.PauseTime; h.SeasonOpened = false; }
                            h.PauseT -= dt;
                            if (h.PauseT <= 0)
                            {
                                h.Paused = false;
                                if (h.S < g.S0 - 1e-6) h.Mode = HogMode.Walk; else TryEnter();
                            }
                        }
                        else { h.Paused = false; if (g != null && g.Type == GateType.Geese) TryEnter(); }
                        break;
                    }
                case HogMode.Cross:
                    {
                        var g = Lay.Gates[h.Next];
                        double dur = g.Type == GateType.Apples ? g.Len / T.WalkSpeed * 1.5 * T.CrossSlow
                            : g.Type == GateType.Icefall ? T.ClimbTime * 1.5
                            : g.H != 0 && g.Type != GateType.Flower ? T.ClimbTime
                            : g.Len / T.WalkSpeed * T.CrossSlow;
                        if (g.Type == GateType.Flower || g.Type == GateType.Mush)
                        {
                            h.Prog = Math.Min(1, h.Prog + dt / T.BoardTime);
                            h.S = g.S0 + g.Len * (0.5 + 0.5 * h.Prog);
                        }
                        else
                        {
                            h.Prog = Math.Min(1, h.Prog + dt / dur);
                            h.S = g.S0 + g.Len * h.Prog;
                        }
                        if (h.Prog >= 1) FinishGate(g);
                        break;
                    }
                case HogMode.Board:
                    {
                        var g = Lay.Gates[h.Next];
                        h.Prog = Math.Min(1, h.Prog + dt / T.BoardTime);
                        h.S = g.S0 + g.Len * 0.5 * h.Prog;
                        if (h.Prog >= 1) { h.Mode = HogMode.Ride; h.Prog = 0; }
                        break;
                    }
                case HogMode.Ride:
                    {
                        var st = Gs[h.Next]; var g = Lay.Gates[h.Next];
                        bool go = g.Type == GateType.Mush ? st.Bounce : SeasonAt(h.Next) == Season.Summer && st.Tall;
                        if (go) { h.Mode = HogMode.Lift; h.Prog = 0; }
                        break;
                    }
                case HogMode.Lift:
                    {
                        double d = Lay.Gates[h.Next].Type == GateType.Mush ? T.BounceTime : T.LiftTime;
                        h.Prog = Math.Min(1, h.Prog + dt / d);
                        h.LiftK = h.Prog;
                        if (h.Prog >= 1) { h.Mode = HogMode.Cross; h.Prog = 0; h.Method = "flower"; }
                        break;
                    }
                case HogMode.Fly:
                    {
                        var g = Lay.Gates[h.Next];
                        h.Prog = Math.Min(1, h.Prog + dt / (g.Type == GateType.Dande ? T.FloatTime : g.Type == GateType.Turtle ? T.FerryTime : g.Type == GateType.Swing ? T.SwingTime : T.FlyTime));
                        h.S = g.S0 + g.Len * h.Prog;
                        if (h.Prog >= 1) { h.Method = g.Type == GateType.Dande ? "dande" : g.Type == GateType.Turtle ? "turtle" : g.Type == GateType.Swing ? "swing" : "geese"; FinishGate(g); }
                        break;
                    }
                case HogMode.Hop:
                    h.Prog = Math.Min(1, h.Prog + dt / T.HopTime);
                    h.S = h.HopFrom + (h.HopTo - h.HopFrom) * h.Prog;
                    h.LiftK *= 1 - h.Prog;
                    if (h.Prog >= 1) { h.Mode = HogMode.Wait; h.Prog = 0; h.LiftK = 0; }
                    break;
            }
        }

        /// <summary>刺猬现在能不能进下一个谜题点（大雁 / 蒲公英要等事件，不算能进）。</summary>
        bool CanEnter(int i)
        {
            var g = GateAt(i); if (g == null) return true;
            if (g.Type == GateType.Geese || g.Type == GateType.Dande || g.Type == GateType.Turtle || g.Type == GateType.Swing) return false;
            if (g.Type == GateType.Flower || g.Type == GateType.Mush)
            {
                var st = Gs[i]; var se = SeasonAt(i);
                return g.Type == GateType.Mush ? se == Season.Autumn && st.Mush : se == Season.Spring && st.Open;
            }
            return Passable(i) != null;
        }

        /// <summary>被挡住时停在谜题点口前多远：要走到口上才能操作的（大雁栖木、蒲公英崖边、花、蘑菇）不留距离。</summary>
        double BufferFor(Gate g) => g.Type == GateType.Geese || g.Type == GateType.Dande || g.Type == GateType.Turtle || g.Type == GateType.Swing || g.Type == GateType.Flower || g.Type == GateType.Mush ? 0 : T.Buffer;

        void TryEnter()
        {
            var h = Hog;
            var g = Lay.Gates[h.Next];
            if (g.Type == GateType.Geese || g.Type == GateType.Dande || g.Type == GateType.Turtle || g.Type == GateType.Swing) { h.Mode = HogMode.Wait; return; }
            if (g.Type == GateType.Flower || g.Type == GateType.Mush)
            {
                var st = Gs[h.Next]; var se = SeasonAt(h.Next);
                bool ok = g.Type == GateType.Mush ? se == Season.Autumn && st.Mush : se == Season.Spring && st.Open;
                if (ok) { h.Mode = HogMode.Board; h.Prog = 0; h.Method = g.Type == GateType.Mush ? "mush" : "flower"; }
                else h.Mode = HogMode.Wait;
                return;
            }
            var m = Passable(h.Next);
            if (m != null) { h.Mode = HogMode.Cross; h.Prog = 0; h.Method = m; h.S = g.S0; }
            else h.Mode = HogMode.Wait;
        }

        void FinishGate(Gate g)
        {
            var h = Hog;
            var m = h.Method;
            // 路上的浆果：刺猬走过这个谜题点时顺路吃掉（不管用哪种办法过去的）
            if ((g.Type == GateType.River && (g.StonesBerry || g.LogBerry)) || (g.Type == GateType.Vine && g.VineBerry) || (g.Type == GateType.Bridge && g.FanBerry)) Collect($"g{g.Gi}");
            h.S = g.S1;
            h.Mode = HogMode.Walk;
            h.Prog = 0;
            h.LiftK = 0;
            h.Method = null;
            h.Next++;
            Ev("passed", g.Gi);
        }

        public Stars GetStars()
        {
            int slack = StarSlack(Par);
            return new Stars
            {
                Home = Won,
                Berries = Got.Count,
                BerriesTotal = Lay.Berries.Count,
                AllBerries = Got.Count == Lay.Berries.Count,
                UnderPar = Turns <= Par,
                Two = Par + slack,
                Count = !Won ? 0 : Turns <= Par ? 3 : Turns <= Par + slack ? 2 : 1,
            };
        }

        public List<SimEvent> Drain()
        {
            var e = Events;
            Events = new List<SimEvent>();
            return e;
        }
    }
}
