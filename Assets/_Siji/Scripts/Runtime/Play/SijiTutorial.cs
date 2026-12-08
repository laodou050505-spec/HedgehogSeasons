// 新手引导：第一次玩第一关时，转盘上方挂一张毛毡小卡片，一步步教——
//   0. 认识栗子（它自己会走）  1. 捏住浮岛旁的箭头转一转浮岛（箭头一呼一吸发光）  2. 捏住把手拖一下面板
//   （之后每张换季卡都等栗子走到那个机关跟前才出，玩家能亲眼看到换季带来的变化）
//   3. 被河挡住：竖起大拇指、手腕往右转 = 下一季（秋）  4. 秋天水浅露出踏脚石  5. 手腕往左转 = 上一季（夏）  6. 夏天的藤能爬
//   7. 卡住会冒泡、捏「提示」用浆果换提示  8. 「退一步」撤回上次换季、「重来」捏两次重开  9. 「快进」「小岛」「暂停」
//   10. 看着亮起的鼹鼠丘捏一下：鼹鼠挖地道，栗子钻过去（刺猬一直挡在鼹鼠丘前，讲按钮时不会走掉）
//   封面 / 暂停里的「玩法」→「边玩边学」可以随时再来一遍（不影响存档进度）。
//   每一步都等玩家真的做了才往下走（不能跳过：用户要求交互提醒必须看完、做完）
// 之后在第 1 章里：每次被机关挡住，弹一张小卡片说明这里哪个季节会怎样（Levels.HintFor 的 Text），能伸手点的附上点法；第 2 章起不再弹。
// 主引导只出现一次（PlayerPrefs）。
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiTutorial : MonoBehaviour
    {
        public SijiPlay play;
        const string KeyMain = "siji.tutorial.main.v1", KeyTap = "siji.tutorial.tap.v1", KeySeen = "siji.tutorial.seen.";
        public static bool Pending => PlayerPrefs.GetInt(KeyMain, 0) == 0 || Replay;
        /// <summary>玩法页“边玩边学”：下一次进第一关时强制再走一遍引导（一次性）。</summary>
        public static bool Replay;
        public int Step => step; public float StepTime => stepT;   // 调试 / 截图验收用
        public void DebugGo(int s) => Go(s);   // 截图验收用：直接跳到某一步

        Transform card; TMPro.TextMeshPro text; Transform hand; bool twistHand; int turnDir;
        int step = -1; float stepT, tapT = -1; Sim simSeen; bool hooked; float spin0; int drag0, pouch0; int levelSeen = -1; LevelView levelObj;
        const int LastRemindLevel = 3;   // 交互点提醒只到 1-4
        readonly System.Collections.Generic.HashSet<int> reminded = new System.Collections.Generic.HashSet<int>();

        void Update()
        {
            if (!play || play.level == null) return;
            if (!hooked && play.level) { play.level.OnSimEvent += OnEvent; play.OnAct += (v, r, p) => { if (tapT >= 0) EndTap(); if (step == 10 && r == "dig") Finish(true); }; hooked = true; }
            var ui = SijiUI.Instance;
            bool modal = ui && ui.Modal;
            var sim = play.Sim;
            // 封面 / 选关 / 暂停开着时：引导不开始、不计时，卡片收起
            if (modal) { if (card) card.gameObject.SetActive(false); return; }
            // 进第一关：开始主引导
            if (sim != null && sim != simSeen)
            {
                // 「退一步」会把 Sim 换成快照、「重来」会新建 Sim——这两种都还在同一关：引导接着走（第 8 步本来就在教它们），不从头来、也不中止
                bool sameLevel = levelSeen == play.level.levelIndex && simSeen != null;
                bool restarted = sameLevel && sim.Turns == 0 && sim.Hog.Next == 0 && simSeen.Hog.Next > 0;
                simSeen = sim; levelSeen = play.level.levelIndex;
                if (!sameLevel)
                {
                    reminded.Clear();
                    if (play.level.levelIndex == 0 && Pending) { Replay = false; Go(0); }
                    else if (sim.Level.Jars > 0 && PlayerPrefs.GetInt(KeyJar, 0) == 0) Go(J1);   // 第一次拿到玻璃罩：教怎么用
                    else if (step >= 0) Finish(false);
                }
                else if (restarted && step >= 0 && step < 7) Go(0);   // 讲按钮之前就重来了：从头再教一遍
            }
            if (sim == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // 真实时间（按了「快进」也不压缩讲解）；加载卡顿的长帧不算进引导计时
            bool hintCovering = ui && ui.HintShowing;
            if (!hintCovering) stepT += dt;   // 提示卡挡着引导卡的时候不计时（不然讲解被挡掉一大段）
            switch (step)
            {
                case 0: if (stepT > 4) Go(1); break;                                                                          // 认识栗子
                case 1: if (play.space && play.space.ManualSpinTotal - spin0 > 30) Go(2); break;                              // 等玩家捏箭头转浮岛
                case 2: if (play.dial && play.dial.DragCount > drag0) Wait(WaitRiver); break;                                 // 等玩家拖一下面板
                case WaitRiver:                                                                                               // 栗子快到河边了：这时才教换季
                    if (sim.Hog.Next >= 1 || (sim.Hog.Next == 0 && sim.Hog.Mode == HogMode.Cross)) Go(4);                     // 已经自己换好季过河了：直接讲“秋天露出踏脚石”
                    else if (Near(sim, 0)) Go(3);
                    break;
                case 3: if (sim.Hog.Next >= 1) Wait(WaitVine); break;                                                         // 等竖拇指手腕往右转（OnEvent 里推进）
                case 4: if (sim.Hog.Next >= 1 && stepT > 2.5f) Wait(WaitVine); break;                                         // 换季后等它过河（卡片至少留 2.5 秒）
                case WaitVine:                                                                                                // 快到藤坎了：这时才教往回转
                    if (sim.Hog.Next >= 2 || (sim.Hog.Next == 1 && sim.Hog.Mode == HogMode.Cross)) Go(6);                     // 已经转回夏天在爬了：直接讲“夏天的藤能爬”
                    else if (Near(sim, 1)) Go(5);
                    break;
                case 5: if (sim.Hog.Next >= 2) Wait(WaitMole); break;                                                         // 等竖拇指手腕往左转
                case 6: if (sim.Hog.Next >= 2 && stepT > 2.5f) Wait(WaitMole); break;
                case WaitMole: if (Near(sim, 2)) Go(7); break;                                                                // 到鼹鼠丘前停下了：讲冒泡 / 按钮 / 捏交互点
                case 7: if ((sim.Block().HasValue && stepT > 9) || (ui && ui.Pouch < pouch0 && stepT > 2.5f)) Go(8); break;    // 卡住冒泡、提示（捏了「提示」或看够了）
                case 8: if (stepT > 7) Go(9); break;                                                                          // 退一步 / 重来
                case 9: if (stepT > 7) Go(10); break;                                                                         // 快进 / 小岛 / 暂停
                case 10: if (sim.Won) Finish(true); break;
                case J1: if (play.holdingJar || sim.Jar.HasValue) Go(J2); break;                                               // 捏「罩子」拿起来
                case J2: if (sim.Jar.HasValue) Go(J3); else if (!play.holdingJar && stepT > 1) Go(J1); break;                  // 看着机关捏一下扣上去
                case J3: if (stepT > 9 || sim.Won) FinishJar(); break;                                                         // 换个季节看看：罩子里不变                                                                    // 捏鼹鼠丘（OnAct 里 dig 推进）                                               // 捏鼹鼠丘（OnAct 里 dig 也会推进）                                                                   // 冒泡、浆果
            }
            // 被点名的按钮一呼一吸地发光
            bool arrowsOn = step == 1, gripOn = step == 2;
            if (play.space) { if (play.space.ArrowL) play.space.ArrowL.attention = arrowsOn; if (play.space.ArrowR) play.space.ArrowR.attention = arrowsOn; }
            if (ui)
            {
                void Att(string id, bool on) { var b = ui.Find(id); if (b) b.attention = on; }
                Att("grip", gripOn); Att("hint", step == 7); Att("undo", step == 8); Att("restart", step == 8);
                Att("ff", step == 9); Att("pause", step == 9); Att("jar", step == J1 || step == J3);
            }
            // 交互点提醒：只在前几关（第 1 章）——每次被一个机关挡住时，告诉玩家这里哪个季节会怎样；能伸手点的机关附上点法。之后的关卡不再弹。
            if (step < 0 && tapT < 0 && play.level.levelIndex <= LastRemindLevel)   // 主引导期间（含等待步骤）不弹挡路提醒
            {
                var b = sim.Block();
                if (b.HasValue && !b.Value.Riding && reminded.Add(b.Value.Gi))
                {
                    var gt = b.Value.Type; var hg = Levels.HintFor(sim.GateAt(b.Value.Gi));
                    tapT = 0; twistHand = false; Show(hg.Short, hg.Chips, 0);   // 季节 / 手势小图标 + 一句短话
                }
            }
            if (tapT >= 0) { tapT += dt; if (tapT > 13 || (tapT > 3 && sim.Block() == null)) EndTap(); }   // 读完或者问题已经解决（不挡路了）就收起
            // 卡片挂在平视略低的正前方（浮岛上方）；有面板（暂停 / 封面 / 选关）或提示卡开着时收起
            if (card)
            {
                bool hintOn = SijiUI.Instance && SijiUI.Instance.HintShowing;
                card.gameObject.SetActive(!modal && !hintOn && ((step >= 0 && step < WaitRiver) || step >= J1 || tapT >= 0));
                if (play.dial)
                {
                    bool teach = step == 0 || step == 1 || step == 2 || step == 3 || step == 5 || step == 7 || step == 8 || step == 9 || step >= J1;   // 教操作的步骤：挂在仪表台正上方（一直在视野里）；讲场景变化的步骤跟着刺猬
                    if (teach && play.head)
                    {
                        var dt2 = play.dial.transform; var cp = dt2.position + dt2.up * 0.16f;
                        card.SetPositionAndRotation(cp, Quaternion.LookRotation(cp - play.head.position, Vector3.up));
                    }
                    else { var a = play.dial.CardAnchor; card.SetPositionAndRotation(a.position, a.rotation); }
                }
                if (hand) hand.localRotation = Quaternion.Euler(0, 0, turnDir != 0 ? -turnDir * (0.5f - 0.5f * Mathf.Cos(Time.time * 2.4f)) * 22 : Mathf.Sin(Time.time * 4) * 8);   // 换季步骤：拇指朝箭头那边歪过去再竖回来
            }
        }

        static bool TapGate(GateType t) => t == GateType.Apples || t == GateType.Bridge || t == GateType.Flower || t == GateType.Pit || t == GateType.Mush
            || t == GateType.Dande || t == GateType.Turtle || t == GateType.Mole || t == GateType.Swing;

        void OnEvent(SimEvent e)
        {
            if (e.Type != "season") return;
            if (step == 3 && e.Season == Season.Autumn) Go(4);   // 只有换到秋天（往右转）才讲“踏脚石”；换到别的季节卡片继续提示往右转
            else if (step == 5 && e.Season == Season.Summer) Go(6);   // 只有真回到夏天才说“夏天的藤能爬”（往右转到冬天时不推进，卡片继续提示往左转）
        }

        // 等待步骤：卡片收起，栗子自己往前走，走到下一个机关跟前再出下一张卡
        const int WaitRiver = 20, WaitVine = 21, WaitMole = 22;
        const int J1 = 30, J2 = 31, J3 = 32;   // 玻璃罩教学
        const string KeyJar = "siji.tutorial.jar.v1";
        void FinishJar() { PlayerPrefs.SetInt(KeyJar, 1); PlayerPrefs.Save(); Finish(false); }
        void Wait(int s) { step = s; stepT = 0; if (card) card.gameObject.SetActive(false); if (play.dial) play.dial.pulseMask = 0; }
        /// <summary>栗子已经在第 gi 个机关前停下，或者离它的入口不到 15 厘米。</summary>
        static bool Near(Sim sim, int gi)
        {
            if (sim.Hog.Next > gi) return true;
            if (sim.Hog.Next < gi) return false;
            var b = sim.Block(); if (b.HasValue && b.Value.Gi == gi) return true;
            var g = sim.GateAt(gi); return g != null && sim.Hog.S > g.S0 - 0.15;
        }

        /// <summary>第 7~9 步（讲提示 / 退一步 / 快进这些按钮）时鼹鼠丘先不能挖，栗子一直停在丘前；讲完才放开（SijiPlay 点交互点前问这里）。</summary>
        public static bool HoldGates => Instance && Instance.step >= 7 && Instance.step <= 9;
        public static SijiTutorial Instance { get; private set; }
        void Awake() => Instance = this;

        void Go(int s)
        {
            step = s; stepT = 0; twistHand = false;
            int pulse = 0;
            switch (s)
            {
                case 0: Show(Loc.T("栗子会自己走回家"), null, 0); break;
                case 1: Show(Loc.T("看浮岛下方的小球，它会变成箭头，捏住转动浮岛"), new[] { "arrow:", "hand:" }, 0); spin0 = play.space ? play.space.ManualSpinTotal : 0; break;
                case 2: Show(Loc.T("捏住把手，拖动面板"), new[] { "hand:", "move:" }, 0); drag0 = play.dial ? play.dial.DragCount : 0; break;
                case 3: Show(Loc.T("竖起大拇指，手腕往右转"), new[] { "s:autumn" }, 1); pulse = 1 << (int)Season.Autumn; break;
                case 4: Show(Loc.T("秋天水浅，露出踏脚石"), new[] { "s:autumn" }, 0); break;
                case 5: Show(Loc.T("竖起大拇指，手腕往左转"), new[] { "s:summer" }, -1); pulse = 1 << (int)Season.Summer; break;
                case 6: Show(Loc.T("夏天的藤能爬，栗子要爬上去了"), new[] { "s:summer" }, 0); break;
                case 7: Show(Loc.T("卡住了头上会冒泡。捏亮着的「提示」，用一颗浆果换一条提示"), new[] { "berry:" }, 0); pouch0 = SijiUI.Instance ? SijiUI.Instance.Pouch : 0; break;
                case 8: Show(Loc.T("「退一步」撤回上一次换季；「重来」要连捏两次才重开"), null, 0); break;
                case 9: Show(Loc.T("「快进」让栗子走快点（它停下就自动恢复），「暂停」打开菜单"), null, 0); break;
                case 10: Show(Loc.T("看着鼹鼠丘，等它亮起来，捏一下手指"), new[] { "hand:" }, 0); break;
                case J1: Show(Loc.T("你得到了季节玻璃罩！捏亮着的「罩子」把它拿起来"), new[] { "hand:" }, 0); break;
                case J2: Show(Loc.T("看着一个机关，捏一下手指，把罩子扣上去"), new[] { "hand:" }, 0); break;
                case J3: Show(Loc.T("罩子里的季节停住了。再换季看看：外面变了，罩子里不变。再捏「罩子」可以拿回来"), null, 0); break;
            }
            if (play.dial) play.dial.pulseMask = pulse;
        }

        void Finish(bool save)
        {
            if (save) { PlayerPrefs.SetInt(KeyMain, 1); PlayerPrefs.SetInt(KeySeen + GateType.River, 1); PlayerPrefs.SetInt(KeySeen + GateType.Vine, 1); PlayerPrefs.SetInt(KeySeen + GateType.Mole, 1); PlayerPrefs.Save(); }   // 第一关已经边玩边教过河和藤
            step = -1; if (play.dial) play.dial.pulseMask = 0;
            if (tapT < 0 && card) card.gameObject.SetActive(false);
        }

        void EndTap()
        {
            tapT = -1;
            if (step < 0 && card) card.gameObject.SetActive(false);
        }

        /// <summary>重建卡片：一块小毛毡板 + 文字（可选一只手的图标）。</summary>
        void Show(string msg, bool withHand) => Show(msg, withHand ? new[] { "hand:" } : null, 0);

        /// <summary>小卡片：左边一排图标（季节小章 / 手势 / 转手腕），右边一句短话。图标为主、字尽量少。</summary>
        void Show(string msg, string[] chips, int turn)
        {
            var ui = SijiUI.Instance;
            if (card) Destroy(card.gameObject);
            card = new GameObject("Tutorial").transform; card.SetParent(transform, false);
            int n = (chips?.Length ?? 0) + (turn != 0 ? 1 : 0);
            float d = turn != 0 ? 0.06f : 0.046f, iconW = n > 0 ? n * (d + 0.008f) + 0.01f : 0;
            // 先量文字：一行放得下就一行，太长就在 0.3 米宽里换行；卡片的宽高都按排出来的文字定
            const float TH = 0.0175f, MaxTW = 0.3f;
            var probe = UIKit.Text(card, msg, Vector3.zero, TH, TMPro.TextAlignmentOptions.Center);
            float oneLine = probe.GetPreferredValues(msg).x, tw0 = Mathf.Clamp(oneLine + 0.004f, 0.08f, MaxTW);
            var pv = probe.GetPreferredValues(msg, tw0, 1); Destroy(probe.gameObject);
            float textH = Mathf.Max(TH * 1.3f, pv.y);
            float W = Mathf.Max(0.2f, iconW + tw0 + 0.05f), H = Mathf.Max(d + 0.054f, textH + 0.05f), z = -0.011f;
            UIKit.Board(card, "Board", Vector3.zero, W, H, 0.02f, 0.01f);
            float x = -W / 2 + 0.03f + d / 2;
            hand = null; turnDir = turn;
            if (turn != 0)
            {
                // 手绘毛毡贴纸（竖拇指 + 弧形箭头），整枚轻轻朝箭头方向来回摆；没有贴图时退回程序图标
                var st = UIKit.Sticker(card, turn > 0 ? "turnR" : "turnL", new Vector3(x, 0.006f, z), d * 1.05f);
                hand = st ? st : UIKit.TurnChip(card, new Vector3(x, 0.006f, z), d, turn).Find("Arrow");
                x += d + 0.008f;
            }
            if (chips != null)
                foreach (var c in chips)
                {
                    if (c.StartsWith("s:")) { var se = c.Substring(2) switch { "spring" => Season.Spring, "summer" => Season.Summer, "autumn" => Season.Autumn, _ => Season.Winter }; UIKit.SeasonChip(card, new Vector3(x, 0.006f, z), se, d, play.dial ? play.dial.transform : null); }
                    else if (c == "arrow:") { if (!UIKit.Sticker(card, "spin", new Vector3(x, 0.006f, z), d * 1.05f)) UIKit.ArrowChip(card, new Vector3(x, 0.006f, z), d); }
                    else if (c == "move:") { if (!UIKit.Sticker(card, "move", new Vector3(x, 0.006f, z), d * 1.05f)) UIKit.MoveChip(card, new Vector3(x, 0.006f, z), d); }
                    else if (c == "berry:") UIKit.BerryIcon(card, new Vector3(x, 0.006f, z), d * 0.8f);
                    else { var hc = UIKit.Sticker(card, "pinch", new Vector3(x, 0.006f, z), d * 1.05f) ?? UIKit.HandChip(card, new Vector3(x, 0.006f, z), d); if (hand == null) hand = hc; }
                    x += d + 0.008f;
                }
            float textL = -W / 2 + 0.02f + iconW, textW = W / 2 - 0.025f - textL;
            text = UIKit.Text(card, msg, new Vector3(textL + textW / 2, 0.004f, z), TH, TMPro.TextAlignmentOptions.Center, textW);
            text.rectTransform.sizeDelta = new Vector2(textW, textH + 0.004f);
            card.gameObject.SetActive(true);
            SijiAudio.I?.Play("panel");
        }
    }
}
