// 玩法层：把手势 / 眼动接到关卡逻辑上（规则全在 Sim 里，这里只负责“手做了什么”）。
//   捏住转盘拖动后松开（或直接捏某个扇区）  → 换季（换季波纹从刺猬脚下扩散）
//   捏住树冠晃动 / 捏住木头、雪球往前推 / 捏住花苞往上拉 / 捏住蘑菇往下按 → 对应机关
//   张开手在风车 / 蒲公英旁快速挥动        → 扇风
//   在浮岛边上捏住拖动                    → 浮岛绕着自己转
//   拿着玻璃罩时看着某个谜题点捏一下        → 扣罩子
// 编辑器开发快捷键：1~4 直接切季节、N / P 下一关 / 上一关、R 重来、J 拿起 / 放下玻璃罩。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiPlay : MonoBehaviour
    {
        public LevelView level;
        public SeasonDial dial;
        public SijiInput input;
        public Transform head;

        [Header("手势阈值（米 / 米每秒）")]
        public float shakePath = 0.09f, pushDist = 0.025f, pullUp = 0.02f, pressDown = 0.015f, waveSpeed = 0.45f;

        public bool holdingJar;
        /// <summary>手部操作的结果（界面用来冒提示：nope 时说明为什么不行）。</summary>
        public event System.Action<GateView, string, Vector3> OnAct;

        class Grab { public string kind; public GateView view; public GateView.Handle h; public Vector3 start, last; public float path, moved; public bool done; public float a0, rot0; }
        readonly Dictionary<string, Grab> grabs = new Dictionary<string, Grab>();
        readonly Dictionary<GateView, float> waveCool = new Dictionary<GateView, float>();
        readonly Dictionary<string, Transform> cursors = new Dictionary<string, Transform>();
        MaterialPropertyBlock mpb;
        GateView hoverView; int gazeGate = -1;

        void Start()
        {
            Time.timeScale = 1;   // 正常速度开始（工程设置里的时间倍速曾被测试改成 3，真机上整个游戏都变 3 倍速）
            if (!input) input = SijiInput.Instance ? SijiInput.Instance : FindAnyObjectByType<SijiInput>();
            if (!head && Camera.main) head = Camera.main.transform;
            if (dial && !dial.head) dial.head = head;
            space = GetComponent<SijiSpace>(); if (!space) space = gameObject.AddComponent<SijiSpace>(); space.play = this;   // 大场景 / 小岛 / 自动跟随 / 投影
            thumbWheel = GetComponent<SijiThumbWheel>(); if (!thumbWheel) thumbWheel = gameObject.AddComponent<SijiThumbWheel>(); thumbWheel.play = this;   // 拇指尖上的小季节轮
            var fx = GetComponent<SijiSeasonFx>(); if (!fx) fx = gameObject.AddComponent<SijiSeasonFx>(); fx.play = this;    // 季节溢出到房间
            if (!GetComponent<SijiPerf>()) gameObject.AddComponent<SijiPerf>();   // 真机帧率记录（logcat 里看 [Perf]）
            if (dial) dial.origin = space.Home;   // 空间界面的位置记成“相对大场景岛心”（切换小岛时界面不跟着走）
            if (input) input.DepthHint = DepthHint;
            mpb = new MaterialPropertyBlock();
            if (level) level.OnSimEvent += OnEvent;
        }

        public Sim Sim => level ? level.Sim : null;
        readonly List<GateView> coolKeys = new List<GateView>();

        // ───────── 统一的“当前目标” ─────────
        const int TNone = 0, TButton = 1, TPad = 2, THandle = 3;
        const float TargetDwell = 0.1f;
        struct Target { public int kind; public UIButton btn; public int pad; public GateView view; public GateView.Handle h; public float dist; }
        Target target; float targetT;
        /// <summary>调试：当前目标是什么。</summary>
        public string TargetInfo => target.kind == TButton ? "按钮 " + (target.btn ? target.btn.id : "?") : target.kind == TPad ? "软垫 " + target.pad : target.kind == THandle ? "交互点 " + target.view.G.Type + "/" + target.h.kind : "无";
        bool SameTarget(Target a, Target b) => a.kind == b.kind && a.btn == b.btn && a.pad == b.pad && a.view == b.view && (a.kind != THandle || a.h.kind == b.h.kind);

        /// <summary>沿一条射线找最近的目标：按钮、转盘季节软垫、交互点里谁离得最近就是谁。</summary>
        Target Along(Ray ray)
        {
            var t = new Target { kind = TNone, pad = -1, dist = float.MaxValue };
            var ui = SijiUI.Instance;
            if (ui) { var b = ui.HitButton(ray, out float d); if (b && d < t.dist) t = new Target { kind = TButton, btn = b, pad = -1, dist = d }; }
            if (PadPinchEnabled && dial && dial.isActiveAndEnabled && dial.Raycast(ray, out float dd, out float deg, out float r) && r > SeasonDial.R * 0.22f && dd < t.dist - 0.005f)
                t = new Target { kind = TPad, pad = SeasonDial.QuadAt(deg), dist = dd };
            if (level && level.gameObject.activeInHierarchy)
            {
                float bestScore = float.MaxValue; GateView bv = null; GateView.Handle bh = default; float bd = 0;
                foreach (var (v, hh) in AllHandles())
                {
                    var d = hh.pos - ray.origin; float dist = d.magnitude; if (dist < 0.03f) continue;
                    float a = Vector3.Angle(ray.direction, d);
                    float lim = Mathf.Max(5f, Mathf.Atan2(hh.radius, dist) * Mathf.Rad2Deg * 1.4f);
                    if (a < lim && a / lim < bestScore) { bestScore = a / lim; bv = v; bh = hh; bd = dist; }
                }
                if (bv != null && bd < t.dist) t = new Target { kind = THandle, view = bv, h = bh, pad = -1, dist = bd };
            }
            return t;
        }

        void ResolveTarget()
        {
            var ui = SijiUI.Instance;
            Target t = new Target { kind = TNone, pad = -1 };
            if (!(ui && ui.Modal))
            {
                // ① 手边能直接碰到的交互点（直接接触最明确；避免 new[] 每帧分配）
                for (int hi = 0; hi < 2; hi++)
                {
                    var hs = hi == 0 ? input.Right : input.Left;
                    if (!hs.tracked || grabs.ContainsKey(hs.side)) continue;
                    var (nv, nh) = Nearest(hs.pt, null);
                    if (nv != null) { t = new Target { kind = THandle, view = nv, h = nh, pad = -1 }; break; }
                }
                // ② 眼动视线优先（避免无形肩膀手射线盲抢眼动焦点）
                if (t.kind == TNone) t = Along(input.Gaze);
                // ③ 视线没落到目标时，再用没在捏东西的手指向兜底
                if (t.kind == TNone)
                    for (int hi = 0; hi < 2; hi++)
                    {
                        var hs = hi == 0 ? input.Right : input.Left;
                        if (grabs.ContainsKey(hs.side)) continue;
                        var hr = HandRay(hs); if (!hr.HasValue) continue;
                        var a = Along(hr.Value); if (a.kind != TNone) { t = a; break; }
                    }
            }
            bool anyGrab = grabs.Count > 0;
            if (!anyGrab)   // 正捏着东西时目标不变（不然拖动时目标会跳）
            {
                if (SameTarget(t, target)) targetT += Time.unscaledDeltaTime; else { target = t; targetT = 0; }
            }
            if (ui && !ui.Modal) ui.SetHovered(target.kind == TButton ? target.btn : null);
            if (dial) dial.hoverSeason = target.kind == TPad ? target.pad : -1;
        }

        /// <summary>保留转盘主操作，同时开启点击转盘四季扇区作为换季兜底（防卡 1-1 教程）。</summary>
        public const bool PadPinchEnabled = true;

        // ───────── 换季：竖着大拇指转手腕（唯一的换季方式）─────────
        //   竖起大拇指（其余四指握拳）停稳一下 = 待命，记下这时拇指的方向（不要求正好竖直）。
        //   之后量拇指绕前臂（手腕→中指根）转了多少度：0.7 秒内顺时针（拇指往右倒）转过 40° = 下一季，逆时针 = 上一季。两只手规则相同。
        //   一次竖拇指只换一季、马上生效；换完手腕怎么转回去都不算，要先放下拇指、再竖起来才能换下一次（杜绝“换完手收回来又变了”）。
        class Turn { public float roll, stillT, calmT, rearmT = -9, nearT = -9; public bool has, armed, returning, spent; public Vector3 baseDir, prevDir; }
        readonly Dictionary<string, Turn> turns = new Dictionary<string, Turn>();
        public bool TurnEnabled = true;
        public const float TurnFire = 40f, TurnReturn = 18f, TurnQuick = 0.7f, TurnSettle = 0.5f;
        public SijiThumbWheel thumbWheel;
        /// <summary>拇指从 from 转到 to、绕前臂轴 ax 的角度：从手背后面顺着前臂看，顺时针为正。</summary>
        public static float WristRoll(Vector3 from, Vector3 to, Vector3 ax)
        {
            var a = Vector3.ProjectOnPlane(from, ax); var b = Vector3.ProjectOnPlane(to, ax);
            if (a.sqrMagnitude < 1e-4f || b.sqrMagnitude < 1e-4f) return 0;
            return -Vector3.SignedAngle(a, b, ax);   // Unity 左手系：顺着轴看正角是逆时针 → 取负
        }
        void TurnFrame(HandState h)
        {
            if (!TurnEnabled) return;
            if (!turns.TryGetValue(h.side, out var t)) turns[h.side] = t = new Turn();
            var ui = SijiUI.Instance;
            var ax = h.fwd.sqrMagnitude > 0.5f ? h.fwd.normalized : (head ? head.forward : Vector3.forward);
            bool ok = h.tracked && h.thumbsUp && h.thumbDir.sqrMagnitude > 0.5f && !grabs.ContainsKey(h.side) && HandInView(h)
                      && !(ui && ui.Modal) && Sim != null && !Sim.Won && h.speed < 1.0f
                      && Vector3.ProjectOnPlane(h.thumbDir, ax).magnitude > 0.45f;   // 拇指几乎顺着前臂（指向前方）时量不准，不算
            if (!ok) { t.has = false; t.armed = t.returning = t.spent = false; if (thumbWheel) thumbWheel.Hide(h.side); return; }
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            var cur = h.thumbDir.normalized;
            if (!t.has) { t.has = true; t.prevDir = cur; t.stillT = 0; t.armed = t.returning = false; t.roll = 0; }
            float angSpeed = Vector3.Angle(t.prevDir, cur) / dt; t.prevDir = cur;
            int baseSe = pendingSeason >= 0 ? pendingSeason : (int)Sim.Season;
            // 一次竖拇指只换一季：换过以后手腕怎么转（包括转回来）都不算，要先放下拇指再竖起来才能换下一次
            if (t.spent) { if (thumbWheel) thumbWheel.Show(h.side, h.thumbTip, cur, 0, false, baseSe); return; }
            if (!t.armed && !t.returning)
            {
                // 竖着拇指停稳 0.15 秒：待命，这时拇指的方向就是起点
                t.stillT = angSpeed < 70 ? t.stillT + dt : 0;
                if (t.stillT >= 0.15f) { t.armed = true; t.baseDir = cur; t.roll = 0; t.calmT = 0; t.rearmT = t.nearT = Time.unscaledTime; }
                if (thumbWheel) thumbWheel.Show(h.side, h.thumbTip, cur, 0, false, baseSe);
                return;
            }
            float roll = WristRoll(t.baseDir, cur, ax);
            t.roll = Mathf.Lerp(t.roll, roll, 1 - Mathf.Exp(-dt / 0.04f));
            if (t.returning)
            {
                // 转过一下以后：转回起点附近才重新待命（复位的动作不算）
                if (Mathf.Abs(t.roll) < TurnReturn) { t.returning = false; t.armed = true; t.calmT = 0; t.rearmT = t.nearT = Time.unscaledTime; }
                if (thumbWheel) thumbWheel.Show(h.side, h.thumbTip, cur, 0, false, baseSe);
                return;
            }
            // 待命中手腕没怎么转、停了 1 秒：起点慢慢跟过去（手臂姿势变了也不会越积越偏）
            if (Mathf.Abs(t.roll) < 12 && angSpeed < 40) { t.calmT += dt; if (t.calmT > 1f) { t.baseDir = cur; t.roll = 0; t.calmT = 0; } } else t.calmT = 0;
            // 防误触：要在 0.7 秒内从起点附近转过触发角才算一下；手腕慢慢漂过去不算（起点改到现在的位置）
            if (Mathf.Abs(t.roll) < 15) t.nearT = Time.unscaledTime;
            else if (Time.unscaledTime - t.nearT > TurnQuick) { t.baseDir = cur; t.roll = 0; t.nearT = Time.unscaledTime; }
            if (thumbWheel) thumbWheel.Show(h.side, h.thumbTip, cur, t.roll, true, baseSe);
            int dir = t.roll > TurnFire ? 1 : t.roll < -TurnFire ? -1 : 0;
            if (dir == 0) return;
            t.armed = false; t.returning = false; t.spent = true;   // 这次竖拇指已经用掉了
            pendingSeason = (baseSe + (dir > 0 ? 1 : 3)) % 4; pendingT = 0.05f;   // 马上换（不再等着连转预选）
            if (dial) { dial.SetSeasonPreview(pendingSeason); dial.dragAngle = SeasonDial.QuadDeg[pendingSeason]; }
            Preview(pendingSeason);
            if (thumbWheel) thumbWheel.Fired(h.side, dir, pendingSeason);
            SijiAudio.I?.Play("tick");
            twisted = true;
        }

        // 同一个机关 0.6 秒内只触发一次（戳一下又顺手捏一下、隔空点和松手点叠在一起时不会触发两次）
        readonly Dictionary<GateView, float> actCool = new Dictionary<GateView, float>();

        // ───────── 换季：指着转盘上的季节，捏一下（最好识别：捏合 + 手的指向都很稳）─────────
        /// <summary>转手腕换季（真机上识别不稳，已关闭，留着代码以后再试）。</summary>
        public const bool WristEnabled = false;
        int padHover = -1; float padHoverT;
        /// <summary>手指向（两只手）或视线落在转盘哪一块季节软垫上（中心那一圈不算），没有返回 -1。</summary>
        int PadUnderPointer()
        {
            if (!dial || !dial.isActiveAndEnabled || (SijiUI.Instance && SijiUI.Instance.Modal)) return -1;
            foreach (var hs in new[] { input.Right, input.Left })
            {
                var hr = HandRay(hs);
                if (hr.HasValue && dial.Raycast(hr.Value, out _, out float d1, out float r1) && r1 > SeasonDial.R * 0.22f) return SeasonDial.QuadAt(d1);
            }
            if (dial.Raycast(input.Gaze, out _, out float deg, out float r) && r > SeasonDial.R * 0.22f) return SeasonDial.QuadAt(deg);
            return -1;
        }

        // ───────── 退一步 / 快进 ─────────
        readonly List<Sim> undo = new List<Sim>();
        public bool CanUndo => undo.Count > 0 && Sim != null && !Sim.Won;
        /// <summary>撤回上一次换季：回到换季之前那一刻的整个局面（刺猬位置、机关、换季次数都回去），画面按那时的状态重建。</summary>
        public void Undo()
        {
            if (!CanUndo) return;
            var s = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
            SetHover(null); grabs.Clear(); holdingJar = false; pendingSeason = -1;
            level.Restore(s);
            if (dial) { dial.season = s.Season; dial.SetSeason(s.Season); }
            if (space) space.RebuildShadow();
            if (SeasonDirector.Instance) SeasonDirector.Instance.Transition(s.Season, level.Hog ? level.Hog.transform.position : level.transform.position);
            SijiAudio.I?.Play("panel");
        }
        public bool Fast { get; private set; }
        /// <summary>快进：2 倍速（等刺猬走路时用）。换关 / 暂停 / 过关时自动恢复。</summary>
        public void SetFast(bool f) { Fast = f; if (input && !input.scripted) Time.timeScale = f ? 2f : 1f; }
        public SijiSpace space;

        void OnEvent(SimEvent e)
        {
            if (e.Type == "season" && dial) dial.SetSeason(e.Season);
        }

        // ───────── 换季 ─────────
        public bool SetSeason(Season se)
        {
            var sim = Sim;
            if (sim == null || sim.Won) return false;
            var snap = sim.Clone();
            if (!sim.SetSeason(se)) return false;
            undo.Add(snap); if (undo.Count > 10) undo.RemoveAt(0);   // 退一步：撤回到这次换季之前
            var origin = level.Hog ? level.Hog.transform.position : level.transform.position;
            if (SeasonDirector.Instance && SeasonDirector.Instance.Current != se) SeasonDirector.Instance.Transition(se, origin);   // 预选时画面已经变过去了就不再重播一遍
            if (level) level.previewSeason = -1;
            if (dial) dial.SetSeason(se);
            return true;
        }

        void DoAct(GateView v, string kind, Vector3 where)
        {
            var sim = Sim; if (sim == null || v == null) return;
            if (SijiTutorial.HoldGates) { SijiAudio.I?.Play("nope"); return; }   // 新手引导正在讲按钮：交互点先别动（讲完马上教它）
            if (kind != "fan" && kind != "wave")
            {
                actCool.TryGetValue(v, out float until);
                if (Time.unscaledTime < until) return;
                actCool[v] = Time.unscaledTime + 0.6f;
            }
            string r = sim.Act(v.G.Gi, kind);
            OnAct?.Invoke(v, r, where);
        }

        // ───────── 编辑器：鼠标射线该捏到多深 ─────────
        float? DepthHint(Ray ray)
        {
            float? best = null;
            void Take(float d) { if (d > 0.05f && (best == null || d < best)) best = d; }
            if (dial && dial.Raycast(ray, out float dd, out _, out _)) Take(dd);
            var uh = SijiUI.Instance ? SijiUI.Instance.DepthHint(ray) : null; if (uh.HasValue) Take(uh.Value);
            foreach (var (v, h) in AllHandles())
            {
                float t = Vector3.Dot(h.pos - ray.origin, ray.direction);
                if (t <= 0) continue;
                float perp = Vector3.Distance(ray.GetPoint(t), h.pos);
                if (perp < h.radius * (h.kind == "fan" || h.kind == "wave" ? 0.6f : 1f)) Take(t);
            }
            if (best == null && level)
                for (float t = 0.2f; t < 2.5f; t += 0.02f) if (NearIsland(ray.GetPoint(t))) { Take(t); break; }
            return best;
        }

        readonly List<(GateView, GateView.Handle)> handleCache = new List<(GateView, GateView.Handle)>(); int handleFrame = -1;
        /// <summary>所有交互点（每帧只收集一次，避免每帧多次分配迭代器 → 垃圾回收卡顿）。</summary>
        List<(GateView, GateView.Handle)> AllHandles()
        {
            if (handleFrame == Time.frameCount) return handleCache;
            handleFrame = Time.frameCount; handleCache.Clear();
            if (level) foreach (var v in level.Gates) foreach (var h in v.Handles()) handleCache.Add((v, h));
            return handleCache;
        }

        bool NearIsland(Vector3 p)
        {
            if (!level || level.Path == null) return false;
            var lp = level.transform.InverseTransformPoint(p);
            float r = new Vector2(lp.x, lp.z).magnitude;
            float y0 = level.Path.Y0;
            return Mathf.Abs(r - level.Path.R) < 0.2f && lp.y > y0 - 0.2f && lp.y < y0 + (float)level.Lay.BaseRise + 0.4f;
        }

        float AngleAround(Vector3 p) { var c = level.transform.position; return Mathf.Atan2(p.x - c.x, p.z - c.z) * Mathf.Rad2Deg; }

        int GazeGate()
        {
            if (!level || input == null) return -1;
            var ray = input.Gaze; int best = -1; float bestA = 7;
            foreach (var v in level.Gates)
            {
                var d = v.Center() - ray.origin;
                float a = Vector3.Angle(ray.direction, d);
                if (a < bestA) { bestA = a; best = v.G.Gi; }
            }
            return best;
        }

        // ───────── 每帧 ─────────
        void Update()
        {
            DevKeys();
            if (dial && level) { dial.cardTarget = level.Hog && level.gameObject.activeInHierarchy ? level.Hog.transform : null; dial.cardLift = 0.15f * level.transform.lossyScale.y + 0.1f; }
            if (!input || Sim == null) return;
            if (Fast && (Sim.Won || Sim.Block().HasValue)) SetFast(false);   // 快进只管“刺猬走路”这一段：停下了自动回到正常速度
            float dt = Time.deltaTime;
            gazeGate = holdingJar ? GazeGate() : -1;
            GateView hover = null;
            // 统一的“当前目标”：每帧只认一个（手边能碰到的交互点 → 手的指向 → 视线），只有它亮，捏下去也只作用于它
            ResolveTarget();
            var uiT = SijiUI.Instance;
            foreach (var h in new[] { input.Left, input.Right })
            {
                if (uiT && uiT.Touching(h.side) && !grabs.ContainsKey(h.side)) continue;   // 正用食指点按钮
                hover = HandFrame(h, dt) ?? hover;
            }
            ReleaseOrphans();
            if (WristEnabled) foreach (var h in new[] { input.Left, input.Right }) WristFrame(h, false);
            foreach (var h in new[] { input.Left, input.Right }) { FlipFrame(h); TurnFrame(h); }
            CommitPending();
            if (hover == null && target.kind == THandle) hover = target.view;   // 当前目标是交互点：它亮起来
            SetHover(hover);
            coolKeys.Clear(); coolKeys.AddRange(waveCool.Keys); foreach (var k in coolKeys) waveCool[k] -= dt;
        }

        /// <summary>手追踪丢了时松开正在做的事。PICO 手一放下往往直接报“丢失”、不先报“松开捏合”——以前只删了记录，
        /// 封面摆件 / 面板 / 小岛就一直停在“被拿着”的状态（手早放下了，摆件还亮着）。这里只放下，不触发点击。</summary>
        void ReleaseLost(Grab g)
        {
            if (g == null) return;
            if (g.kind == "spinHold" && space) space.SpinHold = 0;
            if (g.kind == "toy") SijiUI.Instance?.Toys?.End();
            if (g.kind == "uidrag" && dial) dial.EndDrag();
            if (g.kind == "islanddrag" && space) space.EndDrag();
            if (g.kind == "dial" && dial) { dial.dragAngle = null; }
        }

        /// <summary>保险：没有哪只手在捏着，被拿起的摆件 / 面板就自动放下（防止任何漏掉的松手事件让东西一直粘在手上）。</summary>
        public bool Grabbing(string side) => grabs.ContainsKey(side);
        readonly Dictionary<string, float> releasedAt = new Dictionary<string, float>();
        /// <summary>这只手 0.4 秒内刚松开过捏住的东西（松手时食指往外一伸容易戳到旁边的按钮）。</summary>
        public bool RecentlyReleased(string side) => releasedAt.TryGetValue(side, out var t) && Time.unscaledTime - t < 0.4f;

        void ReleaseOrphans()
        {
            bool toyGrab = false, dialGrab = false, spinGrab = false;
            foreach (var g in grabs.Values) { if (g.kind == "toy") toyGrab = true; if (g.kind == "uidrag") dialGrab = true; if (g.kind == "spinHold") spinGrab = true; }
            var toys = SijiUI.Instance ? SijiUI.Instance.Toys : null;
            if (toys && toys.Holding && !toyGrab) toys.End();
            if (dial && dial.Dragging && !dialGrab) dial.EndDrag();
            if (space && !spinGrab && space.SpinHold != 0) space.SpinHold = 0;
        }

        GateView HandFrame(HandState h, float dt)
        {
            Cursor(h);
            if (!h.tracked) { if (grabs.TryGetValue(h.side, out var lost)) ReleaseLost(lost); grabs.Remove(h.side); return null; }   // 手丢了（手放下 / 出了追踪范围）：当成松手，正在拿的东西都放下
            grabs.TryGetValue(h.side, out var g);
            GateView hover = null;

            if (h.pinchStart && TwistingHand(h.side)) { grabs.Remove(h.side); return null; }   // 转手腕时拇指食指常会碰到：不当成捏（免得误点 / 误转岛、打断转手腕）
            if (h.pinchStart)
            {
                g = null;
                var dl = dial ? dial.Local(h.pt) : default;
                var ui = SijiUI.Instance;
                if (ui && ui.Modal)
                {
                    var toys = ui.Toys;
                    if (toys && !ui.Hovering && toys.Begin(h.pt)) g = new Grab { kind = "toy" };   // 封面上的装饰 / 小刺猬
                    else { ui.TryPress(h); g = new Grab { kind = "ui" }; }
                }
                else
                {
                    // ① 手边伸手就能碰到的交互点：直接捏住（可以推 / 拉 / 摇，松手没做手势就算点一下）
                    var (nv, nh) = Nearest(h.pt, null);
                    if (nv != null) { g = new Grab { kind = "it", view = nv, h = nh, start = h.pt, last = h.pt }; SijiAudio.I?.Play("grab", h.pt); }
                    // ② 否则只认“当前目标”（亮着的那一个），而且要稳定指住一小会儿——亮哪个就点哪个，绝不点到别的
                    else if (target.kind != TNone && targetT >= TargetDwell)
                    {
                        switch (target.kind)
                        {
                            case TButton:
                                var id = target.btn ? target.btn.id : null;
                                if (id == "grip" && dial) { g = new Grab { kind = "uidrag", start = h.pt }; dial.BeginDrag(); SijiAudio.I?.Play("grab"); }
                                else if ((id == "spinL" || id == "spinR") && space) { g = new Grab { kind = "spinHold", a0 = id == "spinL" ? -1 : 1, rot0 = Time.unscaledTime }; space.SpinHold = g.a0; SijiAudio.I?.Play("grab"); }   // 捏住浮岛两侧的箭头：岛往那边转
                                else if (id == "islandgrip" && space) { g = new Grab { kind = "islanddrag", start = h.pt }; space.BeginDrag(); SijiAudio.I?.Play("grab"); }
                                else { ui?.PressHovered(); g = new Grab { kind = "ui" }; }
                                break;
                            case TPad:
                                // 指着转盘上的季节捏一下：直接换到那个季节（指的就是现在的季节就只“咔哒”一声）
                                g = new Grab { kind = "ui" };
                                if (Sim != null && target.pad != (int)Sim.Season) SetSeason((Season)target.pad); else SijiAudio.I?.Play("tick");
                                if (dial) dial.SetSeasonPreview(target.pad);
                                break;
                            case THandle:
                                if (holdingJar) { DoAct(target.view, "jar", target.view.Center()); holdingJar = false; g = new Grab { kind = "ui" }; break; }   // 拿着罩子：扣在指着的这个谜题点上
                                // 隔空点：捏下去的那一刻就触发（隔空捏时手难免会晃）
                                g = new Grab { kind = "it", view = target.view, h = target.h, start = h.pt, last = h.pt, done = true };
                                DoAct(target.view, target.h.kind, target.h.pos); SijiAudio.I?.Play("grab", target.h.pos);
                                break;
                        }
                    }
                    else if (holdingJar && gazeGate >= 0)
                    {
                        var v = level.Gates.Find(x => x.G.Gi == gazeGate);
                        DoAct(v, "jar", v.Center()); holdingJar = false; g = new Grab { kind = "ui" };
                    }
                }
                if (g != null) grabs[h.side] = g; else grabs.Remove(h.side);
            }

            if (g != null && h.pinch)
            {
                if (g.kind == "dial")
                {
                    g.moved = Mathf.Max(g.moved, Vector3.Distance(h.pt, g.start));
                    if (g.moved > 0.015f) dial.dragAngle = dial.Local(h.pt).deg;
                }
                else if (g.kind == "toy") SijiUI.Instance?.Toys?.Drag(h.pt);
                else if (g.kind == "islanddrag" && space) space.DragBy((h.pt - g.start) * 1.6f);
                else if (g.kind == "spinGaze" && level && head)
                {
                    // 手往右移 → 手指着的那段浮岛往右走（大岛、小岛一致）；每米手位移转 260°
                    var r = head.right; r.y = 0;
                    float da = Vector3.Dot(h.pt - g.last, r.normalized) * 260f;
                    level.transform.RotateAround(level.transform.position, Vector3.up, da * g.a0);
                    g.last = h.pt; if (space) space.NoteManualSpin();
                }
                else if (g.kind == "uidrag" && dial)
                    dial.DragBy((h.pt - g.start) * 1.6f);   // 拖动空间界面：手移多少、界面跟着移多少（放大 1.6 倍，手不用伸太远），玩家转身就能拖到身后
                else if (g.kind == "it" && !g.done)
                {
                    hover = g.view;
                    g.path += Vector3.Distance(h.pt, g.last); g.last = h.pt;
                    var disp = h.pt - g.start;
                    string k = g.h.kind;
                    bool fire = (k == "shake" && g.path > shakePath)
                             || ((k == "push" || k == "roll") && disp.magnitude > pushDist)
                             || (k == "pull" && disp.magnitude > pullUp * 1.25f)   // 往外拉、往上拉都行（花苞被拉开）
                             || (k == "press" && disp.y < -pressDown);
                    if (fire) { DoAct(g.view, k, g.h.pos); g.done = true; }
                }
                else if (g.kind == "spin")
                {
                    float a = AngleAround(h.pt), da = Mathf.DeltaAngle(AngleAround(g.last), a);
                    level.transform.RotateAround(level.transform.position, Vector3.up, da);
                    g.last = h.pt; if (space) space.NoteManualSpin();
                }
            }

            if (h.pinchEnd && g != null)
            {
                releasedAt[h.side] = Time.unscaledTime;
                // 点一下：捏住又放开、手几乎没动 → 直接触发这个交互点（最自然的操作；原来的摇 / 推 / 拉 / 按 / 挥手势照样有效）
                if (g.kind == "it" && !g.done && g.path < 0.06f) { DoAct(g.view, g.h.kind, g.h.pos); g.done = true; }   // 手直接捏住：没做推 / 拉 / 摇，就当点一下（手晃 6 厘米以内都算）
                if (g.kind == "uidrag" && dial) { dial.EndDrag(); SijiAudio.I?.Play("tick"); }
                if (g.kind == "islanddrag" && space) { space.EndDrag(); SijiAudio.I?.Play("tick"); }
                if (g.kind == "spinHold" && space) { space.SpinHold = 0; space.ArrowTap((int)g.a0, Time.unscaledTime - g.rot0); }
                if (g.kind == "toy") SijiUI.Instance?.Toys?.End();
                if (g.kind == "dial")
                {
                    float a = dial.dragAngle ?? dial.Local(h.pt).deg;
                    var l = dial.Local(h.pt);
                    if (dial.dragAngle.HasValue || l.r > SeasonDial.R * 0.25f) SetSeason((Season)SeasonDial.QuadAt(a));
                    dial.dragAngle = null;
                }
                grabs.Remove(h.side);
            }

            if (SijiUI.Instance && SijiUI.Instance.Modal) return null;
            // 张开手扇风：风车 / 蒲公英旁快速挥动
            if (!h.pinch && h.open)
            {
                foreach (var (v, hd) in AllHandles())
                {
                    if (hd.kind != "fan" && hd.kind != "wave") continue;
                    if (Vector3.Distance(hd.pos, h.palm) > hd.radius) continue;
                    hover = v;
                    if (h.speed < waveSpeed) continue;
                    if (hd.kind == "wave") { waveCool.TryGetValue(v, out float cd); if (cd > 0) continue; waveCool[v] = 0.8f; }
                    DoAct(v, hd.kind, hd.pos);
                }
            }
            else if (!h.pinch && hover == null) Poke(h);   // 亮哪个交互点由统一目标决定（ResolveTarget），这里只处理食指直接戳
            return hover;
        }

        // ───────── 转手腕换季（不用捏手指）─────────
        //   头显的手部追踪会抖：手腕角度先做平滑，再按一段时间来判断，不看瞬时转速。
        //   一次“拧”= 最近 TwistSpan 秒里平滑后的角度转过 TwistTrigger 度，而且在那之前的 TwistSpan 秒里手腕基本没动（波动 < TwistCalm 度）；
        //   手抬在面前、没在捏、手基本不动、视线不在按钮上。顺时针（从眼睛看向手）= 下一季，逆时针 = 上一季。
        //   连着转几下只在转盘上“预选”，手停下 TwistCommit 秒后才一次换到最终季节——中间经过的季节不会真的发生。
        public const float TwistTrigger = 38f, TwistSpan = 0.5f, TwistCalm = 30f, TwistCool = 0.3f, TwistCommit = 0.9f, TwistStill = TwistSpan;
        class Twist { public float rf, cool, neutral, retT; public int lastDir; public bool has; public readonly List<(float t, float r)> hist = new List<(float, float)>(); }
        readonly Dictionary<string, Twist> twists = new Dictionary<string, Twist>();
        int pendingSeason = -1; float pendingT;
        public bool SeasonPending => pendingSeason >= 0;
        /// <summary>这一局里玩家有没有用转手腕换过季（新手引导用）。</summary>
        public bool twisted;

        void WristFrame(HandState h, bool lookingAtButton)
        {
            if (!twists.TryGetValue(h.side, out var tw)) twists[h.side] = tw = new Twist();
            float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime), now = Time.unscaledTime;
            tw.cool -= dt; tw.retT -= dt;
            var ui = SijiUI.Instance;
            bool ok = h.tracked && !grabs.ContainsKey(h.side) && h.speed < 0.6f && HandInView(h) && !lookingAtButton   // 转手腕时手指碰到一起（被认成捏）也照样算
                      && !(ui && ui.Modal) && Sim != null && !Sim.Won;
            if (!ok || !WristEnabled) { tw.has = false; tw.hist.Clear(); ClearPreview(); Ring(h, 0, false); return; }
            if (!tw.has) { tw.rf = h.roll; tw.has = true; }
            tw.rf = Mathf.Lerp(tw.rf, h.roll, 1 - Mathf.Exp(-dt / 0.05f));   // 去抖
            tw.hist.Add((now, tw.rf));
            while (tw.hist.Count > 0 && now - tw.hist[0].t > TwistSpan * 2 + 0.1f) tw.hist.RemoveAt(0);   // 不用 lambda（每帧分配）
            // 0.4 秒前的角度，和再往前 0.4 秒里的波动
            float past = tw.rf, calmLo = float.MaxValue, calmHi = float.MinValue; bool enough = false;
            foreach (var e in tw.hist)
            {
                float age = now - e.t;
                if (age >= TwistSpan) { if (age <= TwistSpan * 2) { calmLo = Mathf.Min(calmLo, e.r); calmHi = Mathf.Max(calmHi, e.r); } enough |= age >= TwistSpan * 1.8f; }
            }
            for (int i = tw.hist.Count - 1; i >= 0; i--) if (now - tw.hist[i].t >= TwistSpan) { past = tw.hist[i].r; break; }
            bool calmBefore = enough && calmHi - calmLo < TwistCalm;
            float prog = tw.rf - past;
            int baseSe = pendingSeason >= 0 ? pendingSeason : (int)Sim.Season;
            // 手腕复位：刚往一个方向拧过，往回转只要没越过拧之前的角度太多，就是把手腕转回来（不算反方向拧一下）
            bool isReturn = tw.retT > 0 && Mathf.Sign(prog) == -tw.lastDir && (tw.rf - tw.neutral) * -tw.lastDir < TwistTrigger * 0.7f;
            if (isReturn) { ClearPreview(); return; }
            if (calmBefore && tw.cool <= 0 && Mathf.Abs(prog) >= TwistTrigger)
            {
                int step = prog > 0 ? 1 : 3;   // +1 = 下一季；+3 ≡ -1 = 上一季
                tw.lastDir = prog > 0 ? 1 : -1; tw.neutral = past; tw.retT = 3f;
                pendingSeason = (baseSe + step) % 4; pendingT = TwistCommit;
                if (dial) dial.SetSeasonPreview(pendingSeason);
                Preview(pendingSeason);
                SijiAudio.I?.Play("tick");
                twisted = true; tw.cool = TwistCool; tw.hist.Clear();
                ClearPreview(); Ring(h, prog > 0 ? 1 : -1, true, true);
                return;
            }
            Ring(h, calmBefore ? Mathf.Clamp(prog / TwistTrigger, -1, 1) : 0, true);
            // 预览：前面是稳的、正在往一边转，指针就跟着手腕往那边偏
            if (dial && !DialGrabbed())
            {
                if (calmBefore && Mathf.Abs(prog) > 15) dial.dragAngle = SeasonDial.QuadDeg[baseSe] - prog / TwistTrigger * 45f;
                else ClearPreview();
            }
        }

        /// <summary>手腕还在转（最近 0.4 秒里平滑角度的波动超过 10°）。</summary>
        bool Twisting()
        {
            float now = Time.unscaledTime;
            foreach (var t in twists.Values)
            {
                if (!t.has) continue;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var e in t.hist) if (now - e.t < TwistSpan) { lo = Mathf.Min(lo, e.r); hi = Mathf.Max(hi, e.r); }
                if (hi - lo > 10) return true;
            }
            return false;
        }

        // 手边的季节环：伸手时在手边浮出一圈细木环 + 四季小珠，转动时指针珠跟着走、下一季那颗慢慢亮起，转到位“咔哒”闪一下
        MaterialPropertyBlock ringMpb;
        /// <summary>这只手正在竖大拇指换季或手腕正在转（屏蔽 pinchStart 误触）。</summary>
        bool TwistingHand(string side)
        {
            if (turns.TryGetValue(side, out var tn) && tn.armed) return true;
            if (!twists.TryGetValue(side, out var t) || !t.has || t.hist.Count == 0) return false;
            float now = Time.unscaledTime, lo = float.MaxValue, hi = float.MinValue;
            foreach (var e in t.hist) if (now - e.t < TwistSpan) { lo = Mathf.Min(lo, e.r); hi = Mathf.Max(hi, e.r); }
            return hi - lo > 15;
        }

        class RingFx { public Transform t, ptr; public Transform[] beads = new Transform[4]; public float vis, flash, ptrA; }
        readonly Dictionary<string, RingFx> rings = new Dictionary<string, RingFx>();
        static readonly string[] SeasonHex = { "#f7a8c4", "#ffd45c", "#ee8336", "#86c9f2" };
        void Ring(HandState h, float prog, bool show, bool fired = false)
        {
            if (!rings.TryGetValue(h.side, out var r) || !r.t)
            {
                r = new RingFx(); rings[h.side] = r;
                r.t = new GameObject("TwistRing_" + h.side).transform; r.t.SetParent(transform, false);
                var mc = new MeshCombiner(); var pts = new List<Vector3>();
                for (int i = 0; i <= 40; i++) { float a = i / 40f * Mathf.PI * 2; pts.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.034f); }
                mc.Tube(pts, 0.0018f, 0.0018f, 6, new Color(0.86f, 0.72f, 0.52f), Vector3.zero);
                var ringT = new GameObject("Ring").transform; ringT.SetParent(r.t, false);
                ringT.gameObject.AddComponent<MeshFilter>().sharedMesh = mc.ToMesh("TwistRing");
                var rr = ringT.gameObject.AddComponent<MeshRenderer>(); rr.sharedMaterial = FeltLibrary.Get("FeltCream"); rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var bm = new MeshCombiner(); bm.Ellipsoid(Vector3.zero, Vector3.one * 0.0062f, Quaternion.identity, Color.white, Vector3.zero, 10, 8); var bead = bm.ToMesh("Bead");
                for (int k = 0; k < 4; k++)
                {
                    var b = new GameObject("Bead" + k).transform; b.SetParent(r.t, false);
                    b.gameObject.AddComponent<MeshFilter>().sharedMesh = bead;
                    var br = b.gameObject.AddComponent<MeshRenderer>(); br.sharedMaterial = FeltLibrary.Get("UIFelt"); br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.beads[k] = b;
                }
                r.ptr = new GameObject("Pointer").transform; r.ptr.SetParent(r.t, false);
                r.ptr.gameObject.AddComponent<MeshFilter>().sharedMesh = bead;
                var pr = r.ptr.gameObject.AddComponent<MeshRenderer>(); pr.sharedMaterial = FeltLibrary.Get("FeltCream"); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SijiUI.SetLayer(r.t);
            }
            float dt = Time.unscaledDeltaTime;
            if (fired) r.flash = 1;
            r.flash = Mathf.Max(0, r.flash - dt * 2.5f);
            r.vis = Mathf.MoveTowards(r.vis, show ? 1 : 0, dt * (show ? 4 : 3));
            r.t.gameObject.SetActive(r.vis > 0.01f && Sim != null && head);
            if (!r.t.gameObject.activeSelf) return;
            // 摆在手掌前方一点、朝着眼睛；当前季节在正上方，顺时针依次是后面的季节
            var toEye = (head.position - h.palm).normalized;
            r.t.SetPositionAndRotation(h.palm + toEye * 0.05f + Vector3.up * 0.02f, Quaternion.LookRotation(-toEye, Vector3.up));
            r.t.localScale = Vector3.one * (0.7f + 0.3f * r.vis) * (1 + 0.15f * r.flash);
            int baseSe = pendingSeason >= 0 ? pendingSeason : (int)Sim.Season;
            int next = (baseSe + (prog >= 0 ? 1 : 3)) % 4;
            var mpb2 = ringMpb ??= new MaterialPropertyBlock();
            for (int k = 0; k < 4; k++)
            {
                int rel = (k - baseSe + 4) % 4;                       // 0 = 当前季节（正上方），1 = 顺时针下一格……
                float a = Mathf.PI * 0.5f - rel * Mathf.PI * 0.5f;    // 顺时针排开（从眼睛看）
                r.beads[k].localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.034f;
                float lit = k == baseSe ? 1 : k == next ? Mathf.Abs(prog) : 0.25f;
                r.beads[k].localScale = Vector3.one * (0.8f + 0.6f * lit + (k == next ? 0.4f * r.flash : 0));
                var c = SeasonDirector.Hex(SeasonHex[k]);
                r.beads[k].GetComponent<Renderer>().GetPropertyBlock(mpb2);
                mpb2.SetColor("_Color", Color.Lerp(Color.Lerp(c, Color.gray, 0.55f), c, lit));
                mpb2.SetColor("_Emission", c * (0.15f * lit + 0.5f * (k == next ? r.flash : 0)));
                mpb2.SetFloat("_CamLight", 1);
                r.beads[k].GetComponent<Renderer>().SetPropertyBlock(mpb2);
            }
            // 指针珠：从当前季节（正上方）跟着手腕往下一季那边走
            r.ptrA = Mathf.Lerp(r.ptrA, -prog * 90, 1 - Mathf.Exp(-dt * 18));
            float pa = Mathf.PI * 0.5f + r.ptrA * Mathf.Deg2Rad;
            r.ptr.localPosition = new Vector3(Mathf.Cos(pa), Mathf.Sin(pa), -0.4f) * 0.022f;
            r.ptr.localScale = Vector3.one * 0.8f;
        }

        /// <summary>边玩边学：预选的季节先在浮岛上变出来（只是画面，局面还没变），手停下后才真正换季。</summary>
        void Preview(int se)
        {
            if (!level || Sim == null) return;
            level.previewSeason = se == (int)Sim.Season ? -1 : se;
            var sd = SeasonDirector.Instance;
            if (sd && sd.Current != (Season)se) sd.Transition((Season)se, level.Hog ? level.Hog.transform.position : level.transform.position);
        }

        // ───────── 翻手换季：张开手、手心从朝下翻到朝上 = 下一季（翻回去不算，免得一翻一复位抵消）─────────
        public const bool FlipEnabled = false;   // 已由“顺 / 逆时针转手腕”取代（TurnFrame）
        class Flip { public float ny, downT = -9, downStart = -9, firedT = -9, cool; public bool has, down; }
        readonly Dictionary<string, Flip> flips = new Dictionary<string, Flip>();
        void FlipFrame(HandState h)
        {
            if (!FlipEnabled) return;
            if (!flips.TryGetValue(h.side, out var f)) flips[h.side] = f = new Flip();
            float now = Time.unscaledTime; f.cool -= Time.unscaledDeltaTime;
            var ui = SijiUI.Instance;
            bool ok = h.tracked && h.palmNormal.sqrMagnitude > 0.5f && !grabs.ContainsKey(h.side) && !h.pinch && HandInView(h)
                      && !(ui && ui.Modal) && Sim != null && !Sim.Won && h.speed < 0.5f;   // 手在快速挥动（给风车扇风）时不算
            if (!ok) { f.has = false; return; }
            float ny = h.palmNormal.y;
            f.ny = f.has ? Mathf.Lerp(f.ny, ny, 1 - Mathf.Exp(-Time.unscaledDeltaTime / 0.04f)) : ny; f.has = true;
            if (f.ny < -0.5f) { if (!f.down) { f.down = true; f.downStart = now; } f.downT = now; }   // 手心朝下（翻之前的样子）
            else if (f.ny > -0.2f) f.down = false;
            bool heldDown = f.downT - f.downStart >= 0.25f;   // 手心朝下要先停稳一会儿（随手一摊不算）
            if (f.ny > 0.55f && h.open && heldDown && f.cool <= 0 && now - f.downT < 0.6f && f.downT > f.firedT)
            {
                // 刚从手心朝下翻上来：预选下一季（连翻几下就往后数几季；手停下一会儿才真正换）
                int baseSe = pendingSeason >= 0 ? pendingSeason : (int)Sim.Season;
                pendingSeason = (baseSe + 1) % 4; pendingT = TwistCommit;
                if (dial) { dial.SetSeasonPreview(pendingSeason); dial.dragAngle = SeasonDial.QuadDeg[pendingSeason]; }
                Preview(pendingSeason);
                SijiAudio.I?.Play("tick");
                f.firedT = now; f.cool = 0.45f;
            }
        }

        bool DialGrabbed() { foreach (var g in grabs.Values) if (g.kind == "dial") return true; return false; }
        void ClearPreview() { if (dial && !DialGrabbed()) dial.dragAngle = pendingSeason >= 0 ? SeasonDial.QuadDeg[pendingSeason] : (float?)null; }

        /// <summary>预选的季节：手停下一会儿就真正换过去。</summary>
        void CommitPending()
        {
            if (pendingSeason < 0) return;
            pendingT -= Time.unscaledDeltaTime;
            if (Twisting()) { pendingT = TwistCommit; return; }   // 手腕还在转（下一下 / 复位）：从停下那一刻才开始计时
            foreach (var f in flips.Values) if (f.has && Time.unscaledTime - f.firedT < 0.3f) { pendingT = Mathf.Max(pendingT, 0.9f); break; }
            if (pendingT > 0) return;
            int se = pendingSeason; pendingSeason = -1;
            if (Sim != null && se != (int)Sim.Season) SetSeason((Season)se);
            else if (level) level.previewSeason = -1;   // 转了一圈又回到原来的季节：不换季
            ClearPreview();
        }

        /// <summary>伸直手臂、手在面前：在头部前方视锥里、离眼睛 0.3~0.9 米、不低于头下 0.75 米，手指大致朝前（垂在身侧 / 收在胸前的手不算）。</summary>
        bool HandInView(HandState h)
        {
            if (!head) return true;
            var d = h.palm - head.position;
            float dist = d.magnitude;
            if (dist < 0.22f || dist > 0.95f || d.y < -0.8f) return false;
            return Vector3.Angle(YawFwd(), d) < 70;
        }
        Vector3 YawFwd() { var f = head.forward; f.y = 0; return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward; }

        /// <summary>手指着 / 视线落在浮岛上的那一点（先看捏的那只手的指向，再看视线）。</summary>
        bool IslandPoint(out Vector3 p)
        {
            p = default;
            if (!level || input == null) return false;
            foreach (var h in new[] { input.Right, input.Left }) if (h.tracked && h.pinch && HandRay(h) is Ray hr && RayIsland(hr, out p)) return true;
            return RayIsland(input.Gaze, out p);
        }
        bool RayIsland(Ray ray, out Vector3 p)
        {
            for (float t = 0.15f; t < 2.6f; t += 0.02f) { p = ray.GetPoint(t); if (NearIsland(p)) return true; }
            p = default; return false;
        }
        /// <summary>箭头转岛的方向：+1 右箭头时绕竖轴怎么转，才能让看着的那段往右走。</summary>
        public float ArrowSpinSign() => level && head ? ViewSpinSign() : 1;

        /// <summary>「转岛」按钮的方向：大场景看面前那段，小岛看朝着玩家的那一侧——“往左拖，那一段就往左走”。</summary>
        float ViewSpinSign()
        {
            var c = level.transform.position; var f = head ? head.forward : Vector3.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            Vector3 p;
            if (space && space.Mini) { var toHead = head.position - c; toHead.y = 0; p = c + (toHead.sqrMagnitude > 1e-4f ? toHead.normalized : -f) * level.Path.R * level.transform.lossyScale.x; }
            else p = c + f * level.Path.R;
            return SpinSign(p);
        }

        /// <summary>转岛方向：绕竖轴正转时，指着的那点在玩家视野里往右走（+1）还是往左走（-1）。</summary>
        float SpinSign(Vector3 p)
        {
            var r = p - level.transform.position; r.y = 0;
            var right = head ? head.right : Vector3.right; right.y = 0;
            float d = Vector3.Dot(Vector3.Cross(Vector3.up, r), right);
            return d >= 0 ? 1 : -1;
        }

        /// <summary>手的指向：从肩膀（大约在头下方、偏向那只手一侧）经过手掌的射线。手没追踪到时返回 null。</summary>
        public Ray? HandRay(HandState h)
        {
            if (h == null || !h.tracked || !head) return null;
            if (h.palm.y < head.position.y - 0.42f) return null;   // 手垂下来 / 放在身前偏下：不是在指东西，不选中任何东西（免得手放下了还选中摆件 / 按钮）
            var right = head.right; right.y = 0; right.Normalize();
            var shoulder = head.position + Vector3.down * 0.17f + right * (h.side == "left" ? -0.16f : 0.16f);
            var d = h.palm - shoulder; if (d.sqrMagnitude < 1e-4f) return null;
            return new Ray(h.palm, d.normalized);
        }

        /// <summary>射线指着的交互点（同 GazeHandle 的判定，射线为空时没有）。</summary>
        (GateView, GateView.Handle) RayHandle(Ray? r)
        {
            GateView bv = null; GateView.Handle bh = default;
            if (!r.HasValue || !level || (SijiUI.Instance && SijiUI.Instance.Modal)) return (null, bh);
            var ray = r.Value; float best = float.MaxValue;
            foreach (var (v, h) in AllHandles())
            {
                var d = h.pos - ray.origin; float dist = d.magnitude; if (dist < 0.03f) continue;
                float a = Vector3.Angle(ray.direction, d);
                float lim = Mathf.Max(5f, Mathf.Atan2(h.radius, dist) * Mathf.Rad2Deg * 1.4f);
                if (a < lim && a / lim < best) { best = a / lim; bv = v; bh = h; }
            }
            return (bv, bh);
        }

        /// <summary>视线指着的交互点：射线到交互点的夹角小于“交互点半径对应的视角 ×1.3”（至少 4°），取最准的那个。</summary>
        (GateView, GateView.Handle) GazeHandle()
        {
            GateView bv = null; GateView.Handle bh = default; float best = float.MaxValue;
            if (!level || input == null || (SijiUI.Instance && SijiUI.Instance.Modal)) return (null, bh);
            var ray = input.Gaze;
            foreach (var (v, h) in AllHandles())
            {
                var d = h.pos - ray.origin; float dist = d.magnitude; if (dist < 0.05f) continue;
                float a = Vector3.Angle(ray.direction, d);
                float lim = Mathf.Max(4f, Mathf.Atan2(h.radius, dist) * Mathf.Rad2Deg * 1.3f);
                if (a < lim && a / lim < best) { best = a / lim; bv = v; bh = h; }
            }
            return (bv, bh);
        }

        // 用食指直接戳交互点（小岛模式下交互点就在手边）：指尖从外面戳进交互点就算点一下，同一个交互点 0.8 秒内不重复
        readonly Dictionary<GateView, float> pokeCool = new Dictionary<GateView, float>();
        readonly Dictionary<string, GateView> pokeIn = new Dictionary<string, GateView>();
        void Poke(HandState h)
        {
            if (!input.OnDevice && !input.scripted) return;   // 编辑器鼠标模拟时指尖跟着鼠标深度，会一直“戳”到
            GateView inside = null; GateView.Handle hd = default;
            foreach (var (v, hh) in AllHandles()) if (Vector3.Distance(h.tip, hh.pos) < hh.radius * 0.7f) { inside = v; hd = hh; break; }
            pokeIn.TryGetValue(h.side, out var was);
            if (inside != null && inside != was)
            {
                pokeCool.TryGetValue(inside, out float cd);
                if (Time.unscaledTime > cd) { pokeCool[inside] = Time.unscaledTime + 0.8f; DoAct(inside, hd.kind, hd.pos); SijiAudio.I?.Play("grab", hd.pos); }
            }
            pokeIn[h.side] = inside;
        }

        (GateView, GateView.Handle) Nearest(Vector3 p, bool? open, float scale = 1)
        {
            GateView bv = null; GateView.Handle bh = default; float bd = float.MaxValue;
            foreach (var (v, h) in AllHandles())
            {
                bool isOpen = h.kind == "fan" || h.kind == "wave";
                if (open.HasValue && isOpen != open.Value) continue;
                float d = Vector3.Distance(p, h.pos);
                if (d < h.radius * scale && d < bd) { bd = d; bv = v; bh = h; }
            }
            return (bv, bh);
        }

        // 悬停：能抓的东西微微发亮（告诉玩家“这个能动”，但不弹文字提示）
        void SetHover(GateView v)
        {
            if (v == hoverView) return;
            Glow(hoverView, 0); Glow(v, 0.07f);
            hoverView = v;
        }

        void Glow(GateView v, float k)
        {
            if (v == null) return;
            foreach (var h in v.Handles())
            {
                if (!h.target) continue;
                foreach (var r in h.target.GetComponentsInChildren<Renderer>())
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_Emission", new Color(k, k * 0.9f, k * 0.7f, 0));
                    mpb.SetFloat("_Hover", k > 0 ? 1 : 0);   // 描边（Siji/Outline）变粗变亮
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        // 指尖光点：捏住时变黄（MR 里真手就在那儿，光点只是提示“捏到了”）
        void Cursor(HandState h)
        {
            // 不再在手上画小圆点：要点哪个按钮 / 交互点，由“被看着的那个变亮放大”来告诉玩家
            if (cursors.TryGetValue(h.side, out var old) && old) old.gameObject.SetActive(false);
            return;
            if (!cursors.TryGetValue(h.side, out var c) || !c)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.name = "Cursor_" + h.side;
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * 0.008f;
                go.GetComponent<Renderer>().sharedMaterial = FeltLibrary.Get("FeltCream");
                go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cursors[h.side] = c = go.transform;
            }
            c.gameObject.SetActive(h.tracked);
            if (!h.tracked) return;
            c.position = h.pt;
            var r = c.GetComponent<Renderer>();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_Emission", h.pinch ? new Color(0.9f, 0.7f, 0.2f, 0) : new Color(0.25f, 0.25f, 0.25f, 0));
            r.SetPropertyBlock(mpb);
        }

        void DevKeys()
        {
#if UNITY_EDITOR
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !level) return;
            if (kb.digit1Key.wasPressedThisFrame) SetSeason(Season.Spring);
            if (kb.digit2Key.wasPressedThisFrame) SetSeason(Season.Summer);
            if (kb.digit3Key.wasPressedThisFrame) SetSeason(Season.Autumn);
            if (kb.digit4Key.wasPressedThisFrame) SetSeason(Season.Winter);
            int n = Levels.All.Length;
            if (kb.nKey.wasPressedThisFrame) LoadLevel((level.levelIndex + 1) % n);
            if (kb.pKey.wasPressedThisFrame) LoadLevel((level.levelIndex - 1 + n) % n);
            if (kb.rKey.wasPressedThisFrame) LoadLevel(level.levelIndex);
            if (kb.jKey.wasPressedThisFrame && Sim != null && Sim.Level.Jars > 0) holdingJar = !holdingJar;
#endif
        }

        public void LoadLevel(int index)
        {
            SetHover(null); grabs.Clear(); holdingJar = false; undo.Clear(); pendingSeason = -1; level.previewSeason = -1;
            if (Fast) SetFast(false);
            if (dial) dial.Replace();   // 每进一关：仪表台按玩家现在的朝向摆回视野里
            level.transform.rotation = Quaternion.identity;
            level.runSim = true;   // 编辑器截图脚本会把它关掉，进关卡时一律打开
            // 浮岛环以玩家为正中心：每次进关卡都把浮岛中心挪到玩家头的正下方（高度不变）
            if (head) { var hp = head.position; level.transform.position = new Vector3(hp.x, level.transform.position.y, hp.z); }
            level.transform.localScale = Vector3.one;
            level.Build(index);
            if (dial && Sim != null) { dial.season = Sim.Season; }
            FaceStart();
            if (space) space.OnLevelLoaded();
        }

        /// <summary>开场视角：把浮岛转到刺猬的起点在玩家正前方略偏左（接下来要走的路在眼前往右展开）。</summary>
        public void FaceStart()
        {
            if (!level || level.Path == null || Sim == null) return;
            var h = head ? head : Camera.main ? Camera.main.transform : null;
            var f = h ? h.forward : Vector3.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
            var lv = level.transform;
            var p = lv.TransformPoint(level.Path.Pos(Sim.Hog.S + 0.25)) - lv.position; p.y = 0;   // 起点往前一点作为画面中心
            if (p.sqrMagnitude < 1e-6f) return;
            float a = Vector3.SignedAngle(p.normalized, f, Vector3.up);
            lv.RotateAround(lv.position, Vector3.up, a);
        }
    }
}
