// 关卡定义与路径布局（纯逻辑，不依赖 UnityEngine）。一比一移植自原型 hedgehog-seasons/src/logic/levels.js。
//
// 一关 = 一条环绕玩家的浮岛小路，由若干段组成：
//   Walk    普通小路；Len 是相对权重，布局时按总长缩放；Berry 为 0~1 的位置（可选）
//   River   小河：冬天结冰可走；Stones 时秋天露出踏脚石；Log 时夏秋可推木头搭桥，春汛会冲走
//   Vine    藤蔓坎：矮坎春夏都能爬；Tall 的高坎只有夏天的长藤够得着
//   Apples  红果坡：坎高 = N 堆红果的高度；坎顶的红果树每进入一次秋天结一次果，摇下来在坎前堆成斜坡
//   Bridge  风车吊桥：秋天起风自动放下；其他季节捏一下风车或张手扇风，放下 FanTime（5）秒
//   Flower  花朵电梯：春天拉开花苞，刺猬站上花朵；夏天花长到正好坎顶的高度
//   Bees    蜂巢：夏天蜜蜂最忙，刺猬不敢过去
//   Drop    高崖往下跳：要有软垫——秋天的落叶（留到春天才烂）或冬天的积雪
//   Pit     土坑：冬天伸手把坡上的雪球推进坑里填平；天一暖（春、夏）雪球就化
//   Tree    枯树缺口：夏天打雷把枯树劈倒，成为永久的桥；Sapling 的是树苗，要先过一个春天长高
//   Dam     河狸湾（急流，冬天也不结冰）：秋天河狸筑坝，河床干涸，一直能走，直到春汛冲垮
//   Pond    上游草地：平时能走；只要河狸坝拦着水就被淹（冬天结冰能走）
//   Geese   深谷：刺猬先走到栖木上等着，再进入秋天，大雁会驮它飞过去；秋天已经开始就错过了
//   Icefall 冰瀑：只有冬天瀑布冻成冰阶才能爬上去
//   Mush    蘑菇弹床：秋天长出大蘑菇，刺猬站上去后伸手按一下，把它弹上坎顶；冬天蘑菇就没了
//   Dande   蒲公英崖：春天刺猬站在崖边，捏一下（或扇一扇）蒲公英，它就抓着绒球飘过缺口落到低处
//   Turtle  乌龟渡口（温泉水，冬天也不结冰）：春夏刺猬在岸边等着时点一下乌龟，它游过来把刺猬驮过去；秋冬乌龟冬眠
//   Mole    大石头挡路：除了冬天（土冻住了），点一下鼹鼠丘，鼹鼠就在石头底下挖出地道，以后一直能走
//   Lily    荷叶塘（泉水，不结冰）：只有夏天荷叶长得够大，刺猬能一片片跳过去
//   Swing   秋千藤缺口：夏天树上的长藤垂下来，刺猬在崖边等着时点一下藤，抓着藤荡过缺口
// 关卡的 Jars = 1 表示这关有一个季节玻璃罩。Par = 三星要求的换季次数（求解器校验；一次只能换到相邻季节，跳两季算两次）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Siji.Logic
{
    public enum Season { Spring, Summer, Autumn, Winter }

    public enum GateType { Walk, River, Vine, Apples, Bridge, Flower, Bees, Drop, Pit, Tree, Dam, Pond, Geese, Icefall, Mush, Dande, Turtle, Mole, Lily, Swing }

    public static class Seasons
    {
        public static readonly Season[] All = { Season.Spring, Season.Summer, Season.Autumn, Season.Winter };
        public static string Cn(Season s) => s switch { Season.Spring => "春", Season.Summer => "夏", Season.Autumn => "秋", _ => "冬" };
    }

    /// <summary>关卡里的一段（小路或谜题点）。</summary>
    public class Seg
    {
        public GateType Type;
        public double Len = 0.8;
        public double? Berry;        // Walk：路上的浆果位置（0~1）
        public bool Stones, StonesBerry, Log, LogBerry, Tall, VineBerry, TreeBerry, FanBerry, Sapling;
        public int N;                // Apples：要几堆红果
    }

    public class LevelDef
    {
        public string Id, Name, Tip;
        public int Chapter, Par = 99, Jars;
        public Season Start;
        public double TotalLen;      // 0 = 用默认总长
        public Seg[] Segs;
    }

    /// <summary>布局后的一段：带绝对位置 S0/S1、坎高 H、坎面位置 At、谜题点序号 Gi。</summary>
    public class Gate : Seg
    {
        public int Idx, Gi = -1;
        public double S0, S1, H, At;
    }

    public class BerryDef
    {
        public string Id, Kind;      // Kind: path / stones / log / vine / tree / fan
        public int Gate = -1;
        public double S;
    }

    public class LevelLayout
    {
        public double L, HomeS, StartS, BaseRise;
        public List<Gate> Items = new List<Gate>();
        public List<Gate> Gates = new List<Gate>();
        public List<BerryDef> Berries = new List<BerryDef>();
        public List<(double at, double h)> Ledges = new List<(double, double)>();

        public double HeightAt(double x)
        {
            double y = BaseRise * Math.Min(1, Math.Max(0, x / L));
            foreach (var l in Ledges) if (x >= l.at) y += l.h;
            return y;
        }
    }

    public static class Levels
    {
        public const double PileH = 0.03, PileRun = 0.065;
        public const double VineShort = 0.05, VineTall = 0.1;
        public const double FlowerH = 0.13, DropH = 0.1, IcefallH = 0.11, MushH = 0.12, DandeH = 0.07;
        public const double DefaultTotalLen = 4.3, StartS = 0.06, HomeGap = 0.12, BaseRise = 0.16;

        // ───── 小工具：让关卡表短一点 ─────
        static Seg W(double len = 0.8, double? berry = null) => new Seg { Type = GateType.Walk, Len = len, Berry = berry };
        static Seg R(bool stones = false, bool stonesBerry = false, bool log = false, bool logBerry = false) => new Seg { Type = GateType.River, Len = 0.24, Stones = stones, StonesBerry = stonesBerry, Log = log, LogBerry = logBerry };
        static Seg F(int n, bool treeBerry = false) => new Seg { Type = GateType.Apples, N = n, TreeBerry = treeBerry };
        static Seg VN(bool tall = false, bool berry = false) => new Seg { Type = GateType.Vine, Len = 0.1, Tall = tall, VineBerry = berry };
        static Seg BR(bool berry = false) => new Seg { Type = GateType.Bridge, Len = 0.16, FanBerry = berry };
        static Seg FL() => new Seg { Type = GateType.Flower, Len = 0.32 };   // 花长在刺猬等待位置前方（不会长进刺猬身体里），离坎也够远
        static Seg BE() => new Seg { Type = GateType.Bees, Len = 0.2 };
        static Seg DR() => new Seg { Type = GateType.Drop, Len = 0.16 };   // 崖下留够地方：软垫离崖 5 厘米，刺猬落地后还能滚一段再展开
        static Seg PIT() => new Seg { Type = GateType.Pit, Len = 0.14 };
        static Seg TR(bool sapling = false) => new Seg { Type = GateType.Tree, Len = 0.16, Sapling = sapling };
        static Seg DAM() => new Seg { Type = GateType.Dam, Len = 0.24 };
        static Seg POND() => new Seg { Type = GateType.Pond, Len = 0.3 };
        static Seg GE() => new Seg { Type = GateType.Geese, Len = 0.5 };
        static Seg IF() => new Seg { Type = GateType.Icefall, Len = 0.1 };
        static Seg MU() => new Seg { Type = GateType.Mush, Len = 0.34 };     // 同上：蘑菇从刺猬面前的土里顶出来
        static Seg DA() => new Seg { Type = GateType.Dande, Len = 0.3 };
        static Seg TU() => new Seg { Type = GateType.Turtle, Len = 0.26 };
        static Seg MO() => new Seg { Type = GateType.Mole, Len = 0.32 };   // 地道口离石头够远，钻出来时身体后半截不擦到石头
        static Seg LI() => new Seg { Type = GateType.Lily, Len = 0.28 };
        static Seg SW() => new Seg { Type = GateType.Swing, Len = 0.2 };

        static LevelDef L(string id, int ch, string name, Season start, int par, string tip, Seg[] segs, int jars = 0, double total = 0) =>
            new LevelDef { Id = id, Chapter = ch, Name = name, Start = start, Par = par, Tip = tip, Segs = segs, Jars = jars, TotalLen = total };

        // 每关都有自己的过法（任意两关的机关组合不同）；开局季节不能是第一道谜题点的解法季节；浆果是稀缺品。
        public static readonly LevelDef[] All =
        {
            // ───── 第 1 章 小溪边：认识四季 ─────
            L("1-1", 1, "结冰的小溪", Season.Summer, 2, "竖起大拇指，手腕往右转：下一季；往左转：上一季。",
                new[] { W(1.2), R(stones: true, stonesBerry: true), W(1.3), VN(), W(0.9), MO(), W(0.8) }),   // 鼹鼠丘：新手引导教“看着交互点捏一下”
            L("1-2", 1, "跳下去", Season.Summer, 2, "前面是一道高崖，后面还有一片水塘。",
                new[] { W(1, 0.4), DR(), W(1), LI(), W(1) }),
            L("1-3", 1, "红果坡", Season.Spring, 2, "坎上的果树好像能帮上忙。伸手试试。",
                new[] { W(1), R(log: true), W(1), F(1, treeBerry: true), W(1), MO(), W(0.8) }),
            L("1-4", 1, "嗡嗡嗡", Season.Summer, 2, "路边有个蜂巢。",
                new[] { W(1), BE(), W(0.9), VN(tall: true), W(0.9, 0.5), TU(), W(0.9) }),
            // ───── 第 2 章 山坡与风车：动手 ─────
            L("2-1", 2, "风车吊桥", Season.Summer, 4, "风车不转，吊桥就收着。",
                new[] { W(1), BR(berry: true), W(0.5), BE(), W(0.7), R(), W(0.9), SW(), W(0.7) }),
            L("2-2", 2, "雪球坑", Season.Summer, 4, "路上有个坑，坡上有个小土包，冬天会积出一团雪球。",
                new[] { W(0.9), PIT(), W(0.9), VN(berry: true), W(0.9), DR(), W(0.9) }),
            L("2-3", 2, "雷劈树", Season.Spring, 2, "缺口边上立着一棵枯树，路上还有块大石头和一道高崖。",
                new[] { W(0.9), TR(), W(0.8), MO(), W(0.8), DR(), W(0.9) }),
            L("2-4", 2, "花朵与崖", Season.Winter, 4, "雪地里埋着一个花苞。",
                new[] { W(1), FL(), W(0.9), DR(), W(0.9), LI(), W(0.9) }),
            L("2-5", 2, "两堆红果", Season.Summer, 4, "这道坎更高了。",
                new[] { W(0.9), F(2, treeBerry: true), W(0.9), PIT(), W(0.9), TU(), W(0.9) }),
            // ───── 第 3 章 河谷与候鸟：看清因果 ─────
            L("3-1", 3, "河狸湾", Season.Summer, 3, "水太急了。",
                new[] { W(1), DAM(), W(0.9), POND(), W(0.9), VN(berry: true), W(0.9) }),
            L("3-2", 3, "大雁", Season.Summer, 3, "深谷太宽了，对面好远。",
                new[] { W(0.9), R(stones: true, stonesBerry: true), W(0.8), GE(), W(0.8), MO(), W(0.8) }),
            L("3-3", 3, "树苗", Season.Winter, 4, "缺口边上只有一棵小树苗。",
                new[] { W(0.9), TR(sapling: true), W(0.8), DAM(), W(0.8), PIT(), W(0.8) }),
            L("3-4", 3, "春汛", Season.Winter, 4, "河狸、花苞、木头，还有一只乌龟。",
                new[] { W(0.8), DAM(), W(0.6), FL(), W(0.6), POND(), W(0.6), R(log: true, logBerry: true), W(0.6), TU(), W(0.6) }),
            L("3-5", 3, "候鸟归途", Season.Summer, 7, "跟着候鸟的方向走。",
                new[] { W(0.6), R(stones: true), W(0.5), GE(), W(0.5), DAM(), W(0.5), FL(), W(0.5), POND(), W(0.5), TR(sapling: true), W(0.5), SW(), W(0.5), DR(), W(0.5) }, total: 5.4),
            // ───── 第 4 章 高山：新的办法 ─────
            L("4-1", 4, "冰瀑", Season.Autumn, 3, "一道瀑布挡在前面。",
                new[] { W(1), IF(), W(0.9), R(stones: true, stonesBerry: true), W(0.9), LI(), W(0.9) }),
            L("4-2", 4, "蘑菇", Season.Winter, 2, "大石头、高坎，还有一片冒热气的水。",
                new[] { W(0.9), MO(), W(0.8), MU(), W(0.8), TU(), W(0.9) }),
            L("4-3", 4, "蒲公英", Season.Winter, 3, "对面低一些，可是太远了。",
                new[] { W(0.9), DA(), W(0.8), FL(), W(0.8), MU(), W(0.9) }),
            L("4-4", 4, "一环扣一环", Season.Winter, 8, "水坝、花、雪坑和秋千藤，一个接一个。",
                new[] { W(0.9), DAM(), W(0.8), FL(), W(0.8), PIT(), W(0.8), SW(), W(0.9) }),   // 玻璃罩已去掉（用户：玩不明白）；去掉池塘，步数别太长
            L("4-5", 4, "高高的藤", Season.Autumn, 7, "花、冰、蘑菇和高高的藤。",
                new[] { W(0.9), FL(), W(0.8), IF(), W(0.8), MU(), W(0.8), VN(tall: true, berry: true), W(0.9) }),
            L("4-6", 4, "回家", Season.Summer, 6, "最后一段路，家就在前面。",
                new[] { W(0.8), DA(), W(0.7), GE(), W(0.7), FL(), W(0.7), TU(), W(0.8) }),   // 收尾关：四个机关，不要太绕
        };

        public static LevelDef ById(string id) => All.First(l => l.Id == id);

        /// <summary>每种谜题点的坎高（负数 = 往下）。保证“看高度就知道要什么”。</summary>
        public static double GateHeight(Seg s) => s.Type switch
        {
            GateType.Apples => s.N * PileH,
            GateType.Vine => s.Tall ? VineTall : VineShort,
            GateType.Flower => FlowerH,
            GateType.Drop => -DropH,
            GateType.Icefall => IcefallH,
            GateType.Mush => MushH,
            GateType.Dande => -DandeH,
            _ => 0,
        };

        static double SegLen(Seg s) => s.Type == GateType.Apples ? s.N * PileRun + 0.04 : s.Len;

        /// <summary>把关卡段落展开成带 S0/S1 的绝对位置，并给出高度函数。</summary>
        public static LevelLayout Layout(LevelDef level)
        {
            double total = level.TotalLen > 0 ? level.TotalLen : DefaultTotalLen;
            double gateLen = level.Segs.Where(g => g.Type != GateType.Walk).Sum(SegLen);
            double walkW = level.Segs.Where(g => g.Type == GateType.Walk).Sum(g => g.Len);
            double k = (total - gateLen) / walkW;
            var lay = new LevelLayout { BaseRise = BaseRise, StartS = StartS };
            double s = 0;
            for (int i = 0; i < level.Segs.Length; i++)
            {
                var seg = level.Segs[i];
                double len = seg.Type == GateType.Walk ? seg.Len * k : SegLen(seg);
                var it = new Gate
                {
                    Type = seg.Type, Len = len, Berry = seg.Berry, Stones = seg.Stones, StonesBerry = seg.StonesBerry, Log = seg.Log, LogBerry = seg.LogBerry,
                    Tall = seg.Tall, VineBerry = seg.VineBerry, TreeBerry = seg.TreeBerry, FanBerry = seg.FanBerry, Sapling = seg.Sapling, N = seg.N,
                    Idx = i, S0 = s, S1 = s + len, H = GateHeight(seg),
                };
                // 红果坡：坎面在坡脚往前 N 个坡长处
                it.At = seg.Type == GateType.Apples ? s + seg.N * PileRun + 0.005 : s + len / 2;
                lay.Items.Add(it);
                if (seg.Type == GateType.Walk)
                {
                    if (seg.Berry.HasValue) lay.Berries.Add(new BerryDef { Id = $"p{i}", Kind = "path", S = s + len * seg.Berry.Value });
                }
                else
                {
                    it.Gi = lay.Gates.Count;
                    lay.Gates.Add(it);
                    string bk = seg.Type switch
                    {
                        GateType.River => seg.StonesBerry ? "stones" : seg.LogBerry ? "log" : null,
                        GateType.Vine => seg.VineBerry ? "vine" : null,
                        GateType.Apples => seg.TreeBerry ? "tree" : null,
                        GateType.Bridge => seg.FanBerry ? "fan" : null,
                        _ => null,
                    };
                    if (bk != null) lay.Berries.Add(new BerryDef { Id = $"g{it.Gi}", Kind = bk, Gate = it.Gi, S = (it.S0 + it.S1) / 2 });
                }
                s += len;
            }
            lay.L = s;
            lay.HomeS = s - HomeGap;
            foreach (var g in lay.Gates) if (g.H != 0) lay.Ledges.Add((g.At, g.H));
            return lay;
        }

        /// <summary>能直接通过这个谜题点的季节（不算手部操作）。开局季节不能落在第一道谜题点的这些季节里。</summary>
        public static Season[] SolveSeasons(Seg g)
        {
            var r = new List<Season>();
            switch (g.Type)
            {
                case GateType.River: r.Add(Season.Winter); if (g.Stones) r.Add(Season.Autumn); if (g.Log) { r.Add(Season.Summer); r.Add(Season.Autumn); } break;
                case GateType.Vine: if (g.Tall) r.Add(Season.Summer); else { r.Add(Season.Spring); r.Add(Season.Summer); } break;
                case GateType.Apples: case GateType.Bridge: case GateType.Dam: case GateType.Geese: case GateType.Mush: r.Add(Season.Autumn); break;
                case GateType.Flower: r.Add(Season.Spring); r.Add(Season.Summer); break;
                case GateType.Bees: r.Add(Season.Spring); r.Add(Season.Autumn); r.Add(Season.Winter); break;
                case GateType.Drop: r.Add(Season.Autumn); r.Add(Season.Winter); break;
                case GateType.Pit: case GateType.Icefall: r.Add(Season.Winter); break;
                case GateType.Tree: r.Add(Season.Summer); break;
                case GateType.Dande: r.Add(Season.Spring); break;
                case GateType.Turtle: r.Add(Season.Spring); r.Add(Season.Summer); break;
                case GateType.Mole: r.Add(Season.Spring); r.Add(Season.Summer); r.Add(Season.Autumn); break;
                case GateType.Lily: case GateType.Swing: r.Add(Season.Summer); break;
            }
            return r.Distinct().ToArray();
        }

        public class Hint { public string Nudge, Text, Short; public string[] Chips; }

        /// <summary>一句很短的提示（配季节 / 手势小图标用，尽量少字）。</summary>
        public static string ShortFor(Gate g)
        {
            switch (g.Type)
            {
                case GateType.River: return Loc.T(g.Stones ? "冬天结冰，秋天露石" : g.Log ? "冬天结冰，夏秋推木头" : "冬天河面结冰");
                case GateType.Vine: return Loc.T(g.Tall ? "夏天藤最长" : "春天、夏天有藤");
                case GateType.Apples: return g.N > 1 ? Loc.F("秋天摇树，要 {0} 堆", g.N) : Loc.T("秋天摇树落果");
                case GateType.Bridge: return Loc.T("秋风转风车，或捏一下风车");
                case GateType.Flower: return Loc.T("春天拉开花苞，栗子站上去再换夏天");
                case GateType.Bees: return Loc.T("夏天蜂忙，换个季节");
                case GateType.Drop: return Loc.T("秋叶、冬雪当软垫");
                case GateType.Pit: return Loc.T("冬天推雪球填坑");
                case GateType.Tree: return Loc.T(g.Sapling ? "春天长高，夏天雷劈" : "夏天雷劈枯树");
                case GateType.Dam: return Loc.T("秋天河狸筑坝");
                case GateType.Pond: return Loc.T("春汛退水，冬天结冰");
                case GateType.Geese: return Loc.T("先站上栖木，再换到秋天");
                case GateType.Icefall: return Loc.T("冬天冻成冰阶");
                case GateType.Mush: return Loc.T("秋天长蘑菇，按一下");
                case GateType.Dande: return Loc.T("春天捏一下蒲公英（张手扇风也行）");
                case GateType.Turtle: return Loc.T("春夏点乌龟");
                case GateType.Mole: return Loc.T("春夏秋点鼹鼠丘，冬天土冻");
                case GateType.Lily: return Loc.T("夏天荷叶最大");
                case GateType.Swing: return Loc.T("夏天点藤荡过去");
                default: return "";
            }
        }

        /// <summary>每种谜题点的提示（玩家用浆果换）。Chips："s:winter" 季节 / "hand:" 手势。</summary>
        public static Hint HintFor(Gate g)
        {
            var h = new Hint();
            switch (g.Type)
            {
                case GateType.River:
                    var chips = new List<string> { "s:winter" };
                    if (g.Stones) chips.Add("s:autumn");
                    if (g.Log) chips.AddRange(new[] { "hand:", "s:summer", "s:autumn" });
                    h.Chips = chips.ToArray();
                    h.Text = Loc.T("冬天河面会结冰。") + (g.Stones ? Loc.T("秋天水浅，会露出踏脚石。") : "") + (g.Log ? Loc.T("夏天、秋天可以把木头推过去搭桥；春汛会把木头冲走。") : ""); h.Text = h.Text.Trim();
                    h.Nudge = Loc.T("河挡住了路。换几个季节，看看河会变成什么样？"); break;
                case GateType.Vine:
                    if (g.Tall) { h.Chips = new[] { "s:summer" }; h.Text = Loc.T("这道坎很高，只有夏天长长的藤才够得着，秋天藤会枯。"); h.Nudge = Loc.T("坎很高。坎上的藤在哪个季节最长？"); }
                    else { h.Chips = new[] { "s:spring", "s:summer" }; h.Text = Loc.T("春天、夏天的藤能爬，秋天藤会枯。"); h.Nudge = Loc.T("坎上爬着藤。哪个季节的藤能爬？"); }
                    break;
                case GateType.Apples:
                    h.Chips = new[] { "s:autumn", "hand:" };
                    h.Text = Loc.F("秋天摇树，熟透的红果会掉下来堆成斜坡。一个秋天只结一次果；这道坎要 {0} 堆。春天果子会烂掉。", g.N);
                    h.Nudge = g.N > 1 ? Loc.T("坎很高，一堆果子堆的坡好像不够。") : Loc.T("坎上的果树能帮忙吗？"); break;
                case GateType.Bridge:
                    h.Chips = new[] { "s:autumn", "hand:" }; h.Text = Loc.T("秋风会让风车转起来、放下吊桥。别的季节捏一下风车（或张手扇风）也行，但只能撑一会儿。"); h.Nudge = Loc.T("吊桥收着。风车转起来会怎样？"); break;
                case GateType.Flower:
                    h.Chips = new[] { "s:spring", "hand:", "s:summer" }; h.Text = Loc.T("春天用手拉开花苞，等栗子站上花，再换到夏天，花会长高把它托上去。"); h.Nudge = Loc.T("这里有个花苞。它开了会怎样？再长高呢？"); break;
                case GateType.Bees:
                    h.Chips = new[] { "s:spring", "s:autumn", "s:winter" }; h.Text = Loc.T("夏天蜜蜂最忙，栗子不敢过去。换个季节吧。"); h.Nudge = Loc.T("蜜蜂太忙了，栗子不敢过去。"); break;
                case GateType.Drop:
                    h.Chips = new[] { "s:autumn", "s:winter" }; h.Text = Loc.T("秋天的落叶会一直堆着，到春天才烂；冬天的雪只在冬天有。有软垫栗子才敢跳。"); h.Nudge = Loc.T("崖太高了，直接跳会摔疼。下面要是软软的就好了。"); break;
                case GateType.Pit:
                    h.Chips = new[] { "s:winter", "hand:" }; h.Text = Loc.T("冬天把坡上的雪球推进坑里就能填平。天一暖（春天、夏天）雪球就化了。"); h.Nudge = Loc.T("路上有个坑。坡上那个小土包，冬天会变成什么？"); break;
                case GateType.Tree:
                    if (g.Sapling) { h.Chips = new[] { "s:spring", "s:summer" }; h.Text = Loc.T("树苗过一个春天会长高；夏天打雷会把高树劈倒，正好横在缺口上，以后一直都在。"); h.Nudge = Loc.T("缺口边上有棵小树苗。它要是长高了呢？"); }
                    else { h.Chips = new[] { "s:summer" }; h.Text = Loc.T("夏天打雷会把枯树劈倒，正好横在缺口上，以后一直都在。"); h.Nudge = Loc.T("缺口边上立着一棵枯树。什么会把它弄倒？"); }
                    break;
                case GateType.Dam:
                    h.Chips = new[] { "s:autumn" }; h.Text = Loc.T("这段是急流，冬天也不结冰。秋天河狸会筑坝，河床就干了，一直能走，直到春汛把坝冲垮。"); h.Nudge = Loc.T("水太急了，冬天都冻不住。河边住着河狸，它们什么时候最忙？"); break;
                case GateType.Pond:
                    h.Chips = new[] { "s:spring", "s:winter" }; h.Text = Loc.T("河狸坝拦住的水淹了草地。坝被春汛冲垮水就退了；冬天结冰也能走。"); h.Nudge = Loc.T("草地上怎么全是水？水是从哪儿来的？"); break;
                case GateType.Geese:
                    h.Chips = new[] { "s:autumn" }; h.Text = Loc.T("大雁会在秋天到来的那一刻飞过深谷。让栗子先在栖木上等着，再迎来秋天。"); h.Nudge = Loc.T("深谷太宽了。栖木上是谁落脚的地方？"); break;
                case GateType.Icefall:
                    h.Chips = new[] { "s:winter" }; h.Text = Loc.T("冬天瀑布会冻成一级一级的冰阶。"); h.Nudge = Loc.T("瀑布哗哗地流，湿漉漉的爬不上去。"); break;
                case GateType.Mush:
                    h.Chips = new[] { "s:autumn", "hand:" }; h.Text = Loc.T("秋天会长出大蘑菇。等栗子站上去，伸手按一下蘑菇，就能把它弹上去。"); h.Nudge = Loc.T("坎太高了。坎下的土里好像埋着什么。"); break;
                case GateType.Dande:
                    h.Chips = new[] { "s:spring", "hand:" }; h.Text = Loc.T("春天蒲公英结了绒球。等栗子走到崖边停下，看着路边的蒲公英捏一下手指（或张开手扇一扇），栗子就会抓住一朵绒球飘过去。"); h.Nudge = Loc.T("对面低一些，可是跳不过去。崖边长着一丛毛茸茸的东西。"); break;
                case GateType.Turtle:
                    h.Chips = new[] { "s:spring", "s:summer", "hand:" }; h.Text = Loc.T("这是温泉水，冬天也不结冰。春天、夏天乌龟醒着，等栗子站到岸边，点一下乌龟，它就会游过来把栗子驮过去。"); h.Nudge = Loc.T("水里有只乌龟。它什么时候醒着？"); break;
                case GateType.Mole:
                    h.Chips = new[] { "s:spring", "s:summer", "s:autumn", "hand:" }; h.Text = Loc.T("点一下鼹鼠丘，鼹鼠会在石头底下挖出一条地道，以后一直能走。冬天土冻住了，挖不动。"); h.Nudge = Loc.T("大石头挡住了路。旁边那堆土是谁的家？"); break;
                case GateType.Lily:
                    h.Chips = new[] { "s:summer" }; h.Text = Loc.T("这是泉水塘，冬天也不结冰。只有夏天荷叶长得够大，栗子能一片片跳过去。"); h.Nudge = Loc.T("水塘里的荷叶太小了。它们什么时候长得最大？"); break;
                case GateType.Swing:
                    h.Chips = new[] { "s:summer", "hand:" }; h.Text = Loc.T("夏天树上的藤垂得最长。等栗子站到崖边，点一下藤，它就会荡过来，栗子抓着它荡过缺口。"); h.Nudge = Loc.T("缺口上方伸着一根树枝。上面挂着什么？"); break;
                default: h.Chips = new string[0]; h.Text = ""; h.Nudge = ""; break;
            }
            h.Short = ShortFor(g);
            return h;
        }
    }
}
